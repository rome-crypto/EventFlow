# Security

Keep development Compose services on loopback. Use TLS for API and webhook traffic. Keep database and broker credentials, publisher keys and webhook signing keys outside source control. Rotate credentials across all running replicas.

Scope API keys to their required operation and tenant. Approve only controlled HTTPS webhook receivers. Review the actual destination and enforce outbound network policy at deployment. Receivers should verify the signature and timestamp and deduplicate by delivery ID before applying side effects.

Report a suspected vulnerability privately to a repository maintainer. Include the affected commit or release, the component and the observed behavior. Keep keys, webhook payloads and private endpoint details out of public issues.
