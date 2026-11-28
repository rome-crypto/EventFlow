param(
    [Parameter(Mandatory = $true, ValueFromRemainingArguments = $true)]
    [string[]]$EfArguments
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $repoRoot ".env"

if (-not (Test-Path $envFile)) {
    throw ".env not found. Copy .env.example to .env and configure it."
}

$settings = @{}

foreach ($line in Get-Content $envFile) {
    $trimmed = $line.Trim()

    if (-not $trimmed -or $trimmed.StartsWith("#")) {
        continue
    }

    if ($trimmed -match '^\s*(POSTGRES_[A-Z_]+)\s*=\s*(.*?)\s*$') {
        $value = $Matches[2].Trim()

        if (
            ($value.StartsWith('"') -and $value.EndsWith('"')) -or
            ($value.StartsWith("'") -and $value.EndsWith("'"))
        ) {
            $value = $value.Substring(1, $value.Length - 2)
        }

        $settings[$Matches[1]] = $value
    }
}

$required = @(
    "POSTGRES_DB",
    "POSTGRES_USER",
    "POSTGRES_PASSWORD"
)

foreach ($key in $required) {
    if (-not $settings.ContainsKey($key) -or
        [string]::IsNullOrWhiteSpace($settings[$key])) {
        throw "Missing $key in .env"
    }
}

$builder = [System.Data.Common.DbConnectionStringBuilder]::new()
$builder["Host"] = "localhost"
$builder["Port"] = 5433
$builder["Database"] = $settings["POSTGRES_DB"]
$builder["Username"] = $settings["POSTGRES_USER"]
$builder["Password"] = $settings["POSTGRES_PASSWORD"]

$previousValue = [Environment]::GetEnvironmentVariable(
    "ConnectionStrings__EventFlow",
    "Process"
)

try {
    $env:ConnectionStrings__EventFlow = $builder.ConnectionString

    Push-Location $repoRoot
    try {
        & dotnet ef @EfArguments

        if ($LASTEXITCODE -ne 0) {
            throw "dotnet ef failed with exit code $LASTEXITCODE"
        }
    }
    finally {
        Pop-Location
    }
}
finally {
    if ($null -eq $previousValue) {
        Remove-Item Env:ConnectionStrings__EventFlow -ErrorAction SilentlyContinue
    }
    else {
        $env:ConnectionStrings__EventFlow = $previousValue
    }
}