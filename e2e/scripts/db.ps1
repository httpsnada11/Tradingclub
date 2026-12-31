param(
  [Parameter(Position = 0)]
  [ValidateSet('up', 'down', 'reset')]
  [string]$Action = 'up'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$envFile = Join-Path $repoRoot 'e2e\.env'
if (Test-Path $envFile) {
  foreach ($rawLine in Get-Content $envFile) {
    $line = $rawLine.Trim()
    if (-not $line -or $line.StartsWith('#')) { continue }
    $separator = $line.IndexOf('=')
    if ($separator -le 0) { continue }
    $key = $line.Substring(0, $separator).Trim()
    $value = $line.Substring($separator + 1).Trim().Trim('"').Trim("'")
    if (-not [Environment]::GetEnvironmentVariable($key, 'Process')) {
      [Environment]::SetEnvironmentVariable($key, $value, 'Process')
    }
  }
}

$dbName = if ($env:E2E_DB_NAME) { $env:E2E_DB_NAME } else { 'tradingclub_e2e' }
$dbHost = if ($env:E2E_DB_HOST) { $env:E2E_DB_HOST } else { 'localhost' }
$dbPort = if ($env:E2E_DB_PORT) { $env:E2E_DB_PORT } else { '55432' }
$dbUser = if ($env:E2E_DB_USER) { $env:E2E_DB_USER } else { 'postgres' }
$dbPassword = if ($env:E2E_DB_PASSWORD) { $env:E2E_DB_PASSWORD } else { 'e2e' }
$container = 'tradingclub-e2e-pg'

if (-not $dbName.ToLowerInvariant().EndsWith('_e2e')) {
  throw "Refusing to touch database '$dbName': E2E database names must end with '_e2e'."
}

function Test-DockerAvailable {
  try {
    docker info *> $null
    return $LASTEXITCODE -eq 0
  } catch {
    return $false
  }
}

function Start-DockerDatabase {
  $existing = docker ps -a --filter "name=^/$container$" --format '{{.Names}}'
  if ($existing -eq $container) {
    $running = docker ps --filter "name=^/$container$" --format '{{.Names}}'
    if ($running -eq $container) {
      Write-Host "Docker Postgres '$container' is already running on port $dbPort."
      return
    }
    docker rm $container *> $null
  }

  docker run --rm -d --name $container `
    -e POSTGRES_PASSWORD=$dbPassword `
    -e POSTGRES_DB=$dbName `
    -p "${dbPort}:5432" `
    postgres:16 *> $null

  for ($i = 0; $i -lt 40; $i++) {
    docker exec $container pg_isready -U $dbUser -d $dbName *> $null
    if ($LASTEXITCODE -eq 0) {
      Write-Host "Docker Postgres ready: $dbName on ${dbHost}:${dbPort}."
      return
    }
    Start-Sleep -Seconds 1
  }
  throw "Postgres container '$container' did not become ready."
}

function Stop-DockerDatabase {
  $existing = docker ps -a --filter "name=^/$container$" --format '{{.Names}}'
  if ($existing -eq $container) {
    docker rm -f $container *> $null
    Write-Host "Removed Docker Postgres '$container'."
  } else {
    Write-Host "Docker Postgres '$container' is not present."
  }
}

function Invoke-Psql([string]$database, [string]$sql) {
  $previous = $env:PGPASSWORD
  $env:PGPASSWORD = $dbPassword
  try {
    & psql -h $dbHost -p $dbPort -U $dbUser -d $database -v ON_ERROR_STOP=1 -c $sql
    if ($LASTEXITCODE -ne 0) { throw "psql failed against $database" }
  } finally {
    $env:PGPASSWORD = $previous
  }
}

function Start-LocalDatabase {
  if (-not (Get-Command psql -ErrorAction SilentlyContinue)) {
    throw "Docker is unavailable and psql was not found. Start a local PostgreSQL server or install Docker."
  }
  $previous = $env:PGPASSWORD
  $env:PGPASSWORD = $dbPassword
  try {
    $exists = & psql -h $dbHost -p $dbPort -U $dbUser -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$dbName'"
    if ($LASTEXITCODE -ne 0) { throw "Cannot connect to local PostgreSQL at ${dbHost}:${dbPort}." }
    if ($exists -ne '1') { Invoke-Psql 'postgres' "CREATE DATABASE `"$dbName`";" }
    Write-Host "Local Postgres database ready: $dbName on ${dbHost}:${dbPort}."
  } finally {
    $env:PGPASSWORD = $previous
  }
}

function Stop-LocalDatabase {
  Write-Host "Local PostgreSQL is managed by you; this script does not stop it."
}

function Reset-LocalDatabase {
  Invoke-Psql 'postgres' "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname='$dbName' AND pid <> pg_backend_pid();" *> $null
  Invoke-Psql 'postgres' "DROP DATABASE IF EXISTS `"$dbName`";"
  Invoke-Psql 'postgres' "CREATE DATABASE `"$dbName`";"
  Write-Host "Reset local Postgres database: $dbName."
}

$docker = ($env:E2E_USE_LOCAL_DB -ne '1') -and (Test-DockerAvailable)
switch ($Action) {
  'up' {
    if ($docker) { Start-DockerDatabase } else { Start-LocalDatabase }
  }
  'down' {
    if ($docker) { Stop-DockerDatabase } else { Stop-LocalDatabase }
  }
  'reset' {
    if ($docker) { Stop-DockerDatabase; Start-DockerDatabase }
    else { Reset-LocalDatabase }
  }
}
