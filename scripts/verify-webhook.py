"""Verify the Release build against disposable PostgreSQL, RabbitMQ and HTTPS."""

import base64
from contextlib import ExitStack
from datetime import datetime
import hashlib
import hmac
import json
import os
from pathlib import Path
import re
import secrets
import socket
import ssl
import subprocess
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from tempfile import TemporaryDirectory
from threading import Thread
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen


ROOT = Path(__file__).resolve().parents[1]
API = ROOT / "src/EventFlow.Api/bin/Release/net10.0/EventFlow.Api.dll"
WORKER = ROOT / "src/EventFlow.Worker/bin/Release/net10.0/EventFlow.Worker.dll"


def command(*args, env=None, check=True):
    return subprocess.run(args, cwd=ROOT, env=env, capture_output=True, text=True,
                          timeout=60, check=check)


def eventually(probe, description, timeout=40):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        if result := probe():
            return result
        time.sleep(0.25)
    raise AssertionError(f"Timed out: {description}")


def container(stack, image, port, variables):
    flags = [arg for name in variables for arg in ("-e", name)]
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        host_port = listener.getsockname()[1]
    instance = command("docker", "run", "-d", *flags, "-p", f"127.0.0.1:{host_port}:{port}", image,
                       env={**os.environ, **variables}).stdout.strip()
    stack.callback(command, "docker", "rm", "-fv", instance, check=False)
    return instance, host_port


def start_host(stack, assembly, env, log_path):
    with log_path.open("w") as log:
        process = subprocess.Popen(["dotnet", assembly], cwd=ROOT, env=env,
                                   stdout=log, stderr=subprocess.STDOUT)

    def stop():
        if process.poll() is None:
            process.terminate()
        try:
            process.wait(timeout=10)
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait(timeout=5)

    stack.callback(stop)
    return process


def provision(env, *args):
    settings = {}
    key = None
    for line in command("dotnet", API, *args, env=env).stdout.splitlines():
        if line.startswith("ApiKeys__"):
            name, value = line.split("=", 1)
            settings[name] = value
        if line.startswith("Client key (shown once): "):
            key = line.split(": ", 1)[1]
    assert key and len(settings) == 3, f"{args[0]} did not return a key"
    tenant = next(value for name, value in settings.items() if name.endswith("__TenantId"))
    env.update(settings)
    return tenant, key


def start_receiver(stack, certificate, private_key, signing_key):
    received = []

    class Receiver(BaseHTTPRequestHandler):
        def log_message(self, *_):
            pass

        def do_POST(self):
            body = self.rfile.read(int(self.headers["Content-Length"]))
            scenario = json.loads(body)["scenario"]
            delivery = self.headers["X-EventFlow-Delivery-Id"]
            attempt = self.headers["X-EventFlow-Attempt-Id"]
            timestamp = self.headers["X-EventFlow-Timestamp"]
            signed = f"{timestamp}.{delivery}.{attempt}.".encode("ascii") + body
            expected = "v1=" + hmac.new(signing_key, signed, hashlib.sha256).hexdigest()
            valid = hmac.compare_digest(self.headers.get("X-EventFlow-Signature", ""), expected)
            previous = sum(entry[0] == scenario for entry in received)
            received.append((scenario, self.path, delivery, attempt, valid))
            code = 400 if not valid else 302 if scenario == "redirect" else 503 if previous == 0 else 204
            self.send_response(code)
            if code == 302:
                self.send_header("Location", "/not-approved")
            if code == 503:
                self.send_header("Retry-After", "3")
            self.send_header("Content-Length", "0")
            self.end_headers()

    server = ThreadingHTTPServer(("127.0.0.1", 0), Receiver)
    stack.callback(server.server_close)
    tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    tls.load_cert_chain(certificate, private_key)
    server.socket = tls.wrap_socket(server.socket, server_side=True)
    Thread(target=server.serve_forever, daemon=True).start()
    stack.callback(server.shutdown)
    return f"https://localhost:{server.server_port}/webhook", received


def verify(stack):
    assert API.is_file() and WORKER.is_file(), "Build EventFlow.sln in Release first"
    temp = Path(stack.enter_context(TemporaryDirectory(prefix="eventflow-smoke-")))
    pg_password = secrets.token_hex(18)
    rabbit_password = secrets.token_hex(18)
    pg, pg_port = container(stack, "postgres:17-alpine", 5432, {
        "POSTGRES_USER": "smoke", "POSTGRES_DB": "smoke", "POSTGRES_PASSWORD": pg_password,
    })
    eventually(lambda: command("docker", "exec", pg, "pg_isready", "-h", "127.0.0.1",
                               "-U", "smoke", "-d", "smoke", check=False).returncode == 0,
               "PostgreSQL readiness")
    env = {**os.environ, "DOTNET_ENVIRONMENT": "Production", "ASPNETCORE_ENVIRONMENT": "Production"}
    env["ConnectionStrings__EventFlow"] = (
        f"Host=127.0.0.1;Port={pg_port};Database=smoke;Username=smoke;Password={pg_password};"
        "Timeout=2;Command Timeout=2"
    )
    ef = [os.environ["EVENTFLOW_DOTNET_EF"]] if "EVENTFLOW_DOTNET_EF" in os.environ else ["dotnet", "ef"]
    command(*ef, "database", "update", "--project", "src/EventFlow.Infrastructure",
            "--startup-project", "src/EventFlow.Api", "--configuration", "Release", "--no-build", env=env)

    certificate, private_key = temp / "tls.pem", temp / "tls.key"
    command("openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "1",
            "-subj", "/CN=localhost", "-addext", "subjectAltName=DNS:localhost",
            "-out", certificate, "-keyout", private_key)
    signing_key = secrets.token_bytes(32)
    receiver, received = start_receiver(stack, certificate, private_key, signing_key)

    api_env = {**env}
    tenant, publish_key = provision(api_env, "provision-publisher", "HTTPS integration test")
    _, read_key = provision(api_env, "provision-delivery-reader", tenant)
    registered = command("dotnet", API, "register-receiver", tenant, receiver, env=env).stdout
    endpoint = next(line.split("=", 1)[1] for line in registered.splitlines() if line.startswith("EndpointId="))
    api_log = temp / "api.log"
    api = start_host(stack, API, {
        **api_env, "ASPNETCORE_URLS": "https://127.0.0.1:0",
        "Kestrel__Certificates__Default__Path": str(certificate),
        "Kestrel__Certificates__Default__KeyPath": str(private_key),
    }, api_log)

    def listening_port():
        assert api.poll() is None, "API exited before listening"
        match = re.search(r"Now listening on: https://127\.0\.0\.1:(\d+)", api_log.read_text())
        return match[1] if match else None

    root = f"https://localhost:{eventually(listening_port, 'HTTPS listener')}"
    tls = ssl.create_default_context(cafile=certificate)

    def request(path, key, status, data=None):
        headers = {"Authorization": f"Bearer {key}", "Content-Type": "application/json"}
        outgoing = Request(root + path, headers=headers,
                           data=json.dumps(data).encode() if data is not None else None)
        with urlopen(outgoing, timeout=20, context=tls) as response:
            assert response.status == status, f"{path}: expected HTTP {status}, received {response.status}"
            return json.load(response) if response.headers.get_content_type() == "application/json" else None

    def publish(scenario):
        return request("/api/v1/events", publish_key, 202, {
            "eventType": "smoke.created", "payload": {"scenario": scenario},
        })["id"]

    request("/health/ready", publish_key, 200)
    pending_event = publish("retry")
    _, rabbit_port = container(stack, "rabbitmq:4.2-alpine", 5672, {
        "RABBITMQ_DEFAULT_USER": "smoke", "RABBITMQ_DEFAULT_PASS": rabbit_password,
    })
    command("docker", "stop", pg)
    worker_log = temp / "worker.log"
    try:
        worker = start_host(stack, WORKER, {
            **env, "RabbitMq__Uri": f"amqp://smoke:{rabbit_password}@127.0.0.1:{rabbit_port}",
            "SSL_CERT_FILE": str(certificate), "Webhook__InitialRetrySeconds": "1", "Webhook__MaxAttempts": "2",
            "Webhook__Receivers__Smoke__TenantId": tenant, "Webhook__Receivers__Smoke__EndpointId": endpoint,
            "Webhook__Receivers__Smoke__Url": receiver,
            "Webhook__Receivers__Smoke__SigningKey": base64.b64encode(signing_key).decode("ascii"),
        }, worker_log)

        def waiting_for_postgres():
            assert worker.poll() is None, "Worker exited during PostgreSQL outage"
            return "Delivery recovery loop will retry" in worker_log.read_text()

        eventually(waiting_for_postgres, "Worker retries while PostgreSQL is stopped")
        try:
            with urlopen(root + "/health/ready", timeout=15, context=tls) as response:
                raise AssertionError(f"Expected HTTP 503 while PostgreSQL was unavailable, got {response.status}")
        except HTTPError as error:
            assert error.code == 503
            error.close()
    finally:
        command("docker", "start", pg)

    def assert_delivery(scenario, event_id, terminal, codes):

        def terminal_delivery():
            assert worker.poll() is None, "Worker exited during delivery"
            deliveries = request(f"/api/v1/deliveries?eventId={event_id}", read_key, 200)
            assert len(deliveries) == 1
            return deliveries[0] if deliveries[0]["status"] == terminal else None

        delivery = eventually(terminal_delivery, f"{scenario} reaches {terminal}")
        attempts = request(f"/api/v1/deliveries/{delivery['id']}/attempts", read_key, 200)
        assert [attempt["httpStatusCode"] for attempt in attempts] == codes, f"{scenario}: wrong attempt history"
        actual = [entry for entry in received if entry[0] == scenario]
        assert actual == [(scenario, "/webhook", delivery["id"], attempt["id"], True)
                          for attempt in attempts], f"{scenario}: wrong destination, identity, or signature"
        assert len({attempt["id"] for attempt in attempts}) == len(codes)
        print(f"Verified signed HTTPS: {codes} -> {terminal}")
        return attempts

    first, second = assert_delivery("retry", pending_event, "Succeeded", [503, 204])
    delay = datetime.fromisoformat(second["startedAt"]) - datetime.fromisoformat(first["completedAt"])
    assert delay.total_seconds() >= 2.99, f"Retry-After was ignored: {delay}"
    print("Verified ingress before RabbitMQ started and Worker recovery after PostgreSQL restarted")
    assert_delivery("redirect", publish("redirect"), "DeadLetter", [302, 302])


if __name__ == "__main__":
    with ExitStack() as stack:
        try:
            verify(stack)
        except URLError as error:
            raise SystemExit(f"HTTPS verification failed: {error}") from error
