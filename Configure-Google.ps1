# Run locally on the Windows IIS host. No credentials are written into the repository.
$ErrorActionPreference = 'Stop'
$site = 'C:\AroundMePublished'
$file = Join-Path $site 'appsettings.Production.json'
if (!(Test-Path -LiteralPath "$site\AroundMe.dll")) { throw 'AroundMe IIS deployment missing.' }
if (Test-Path -LiteralPath $file) { throw 'Production settings already exist. Merge Authentication.Google in that file manually to preserve other settings.' }
Write-Host 'Register this exact Web application redirect URI in Google Cloud first'
Write-Host 'http://localhost:8080/signin-google'
$id = (Read-Host 'Google web client ID').Trim()
if ($id -notmatch '^[a-zA-Z0-9-]+\.apps\.googleusercontent\.com$') { throw 'Expected a Google web client ID.' }
$secret = Read-Host 'Google web client secret' -AsSecureString
if (!$secret.Length) { throw 'Client secret is required.' }
# Restrict the empty file before writing credentials.
New-Item -ItemType File -Path $file | Out-Null
$me = [Security.Principal.WindowsIdentity]::GetCurrent().Name
icacls $file /inheritance:r /grant:r "$($me):(F)" 'IIS AppPool\AroundMe:(R)' '*S-1-5-18:(F)' '*S-1-5-32-544:(F)' | Out-Null
if ($LASTEXITCODE) { throw 'Permissions could not be set. The settings file was left empty.' }
try {
    $settings = @{ Authentication = @{ Google = @{
        ClientId = $id
        ClientSecret = [System.Net.NetworkCredential]::new('', $secret).Password
    }}}
    $settings | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $file -Encoding UTF8
} finally {
    $settings = $null
    $secret.Dispose()
}
(Get-Item -LiteralPath "$site\web.config").LastWriteTime = Get-Date
Start-Sleep -Seconds 4
$page = Invoke-WebRequest 'http://localhost:8080/Account/Login' -UseBasicParsing
if ($page.Content -notmatch 'Continue with Google') { throw 'Restart the AroundMe application pool and check the login page.' }
Write-Host 'Google sign-in is configured. Test with an allowed Google account at http://localhost:8080/Account/Login.'
