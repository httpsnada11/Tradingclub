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

function Get-E2eValue([string]$name, [string]$fallback) {
  $current = [Environment]::GetEnvironmentVariable($name, 'Process')
  if ([string]::IsNullOrWhiteSpace($current)) { return $fallback }
  return $current
}

$dbName = Get-E2eValue 'E2E_DB_NAME' 'tradingclub_e2e'
$dbHost = Get-E2eValue 'E2E_DB_HOST' 'localhost'
$dbPort = Get-E2eValue 'E2E_DB_PORT' '55432'
$dbUser = Get-E2eValue 'E2E_DB_USER' 'postgres'
$dbPassword = Get-E2eValue 'E2E_DB_PASSWORD' 'e2e'
$connection = Get-E2eValue 'E2E_DATABASE_CONNECTION' "Host=$dbHost;Port=$dbPort;Database=$dbName;Username=$dbUser;Password=$dbPassword"
$match = [regex]::Match($connection, '(?:^|;)\s*(?:Database|Initial Catalog)\s*=\s*([^;]+)', 'IgnoreCase')
$connectionDb = if ($match.Success) { $match.Groups[1].Value.Trim() } else { '' }
if (-not $connectionDb.ToLowerInvariant().EndsWith('_e2e')) {
  throw "Refusing to start backend: database '$connectionDb' must end with '_e2e'. Check e2e/.env."
}

$backendUrl = (Get-E2eValue 'E2E_BACKEND_URL' 'http://localhost:5280').TrimEnd('/')
$customerUrl = (Get-E2eValue 'E2E_CUSTOMER_URL' 'http://localhost:4200').TrimEnd('/')
$adminUrl = (Get-E2eValue 'E2E_ADMIN_URL' 'http://localhost:4300').TrimEnd('/')
$localRoot = Join-Path $repoRoot 'e2e\.artifacts\academy-media'
New-Item -ItemType Directory -Force -Path $localRoot | Out-Null

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = $backendUrl
$env:ConnectionStrings__DefaultConnection = $connection
$env:Jwt__Issuer = 'TradingClub'
$env:Jwt__Audience = 'TradingClubWeb'
$env:Jwt__Key = Get-E2eValue 'E2E_JWT_KEY' 'E2E_ONLY_JWT_SECRET_KEY_32_CHARS_MINIMUM_123'
$env:SeedAdmin__Email = Get-E2eValue 'E2E_ADMIN_EMAIL' 'admin@tradingclub.local'
$env:SeedAdmin__Password = Get-E2eValue 'E2E_ADMIN_PASSWORD' 'Admin12345!'
$env:SeedAdmin__FullName = Get-E2eValue 'E2E_ADMIN_FULL_NAME' 'Test Admin'
$env:Academy__SeedDevelopmentData = 'false'
$env:Academy__VideoStorage__Provider = 'LocalDisk'
$env:Academy__VideoStorage__LocalRoot = $localRoot
$env:Academy__VideoStorage__PlaybackTokenKey = Get-E2eValue 'E2E_ACADEMY_PLAYBACK_KEY' 'E2E_ONLY_ACADEMY_PLAYBACK_TOKEN_KEY_32'
$env:Academy__VideoStorage__PublicBaseUrl = $backendUrl
$env:Academy__PublicWebBaseUrl = $customerUrl
$env:Academy__CertificateRateLimitPerMinute = '1000'
$env:Calendar__Provider = 'Mock'
$env:News__Provider = 'Mock'
$env:AiService__BaseUrl = 'http://127.0.0.1:9'
$env:AiService__RequestTimeoutSeconds = '2'
$env:News__Rss__Enabled = 'false'
# A single space overrides any user-secret value and trims to empty, so Zoom stays offline.
$env:Zoom__AccountId = ' '
$env:Zoom__ClientId = ' '
$env:Zoom__ClientSecret = ' '
$env:Cors__AllowedOrigins__0 = $customerUrl
$env:Cors__AllowedOrigins__1 = $adminUrl

Write-Host "Starting E2E backend against database '$connectionDb' at $backendUrl"
Push-Location $repoRoot
try {
  dotnet run --project backend/MyBackend.csproj --no-launch-profile
} finally {
  Pop-Location
}
