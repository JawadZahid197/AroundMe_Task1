# Run locally on the AroundMe IIS host. Never paste credentials in chat.
[CmdletBinding()]
param([string]$HostName='smtp.gmail.com',[int]$Port=587)
$ErrorActionPreference='Stop'
$site='C:\AroundMePublished'
$file=Join-Path $site 'appsettings.Mail.json'
if (!(Test-Path -LiteralPath "$site\AroundMe.dll")) { throw 'AroundMe IIS deployment not found.' }
if ((Test-Path -LiteralPath $file) -and (Get-Content $file -Raw | ConvertFrom-Json).Mail.Host) {
    throw 'Mail is already configured. Update the protected settings file directly to rotate credentials.'
}
$sender=(Read-Host 'Sender email address').Trim()
if ([System.Net.Mail.MailAddress]::new($sender).Address -ne $sender) { throw 'Invalid email address.' }
$username=(Read-Host 'SMTP username (press Enter for the sender email)').Trim()
if (!$username) { $username=$sender }
$secret=Read-Host 'SMTP app password' -AsSecureString
if (!$secret.Length) { throw 'SMTP app password required.' }
if (!(Test-Path -LiteralPath $file)) { New-Item -ItemType File -Path $file | Out-Null }
$me=[Security.Principal.WindowsIdentity]::GetCurrent().Name
icacls $file /inheritance:r /grant:r "$($me):(F)" 'IIS AppPool\AroundMe:(R)' '*S-1-5-18:(F)' '*S-1-5-32-544:(F)' | Out-Null
if ($LASTEXITCODE) { throw 'Could not restrict access. Credentials were not written.' }
try {
    $password=[System.Net.NetworkCredential]::new('',$secret).Password
    if ($HostName -eq 'smtp.gmail.com') { $password=$password.Replace(' ','') }
    $config=@{Mail=@{Mode='Smtp';Host=$HostName;Port=$Port;User=$username;From=$sender;Password=$password}}
    $config | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $file -Encoding UTF8
} finally {
    $config=$null
    $password=$null
    $secret.Dispose()
}
Start-Sleep -Seconds 2
$page=Invoke-WebRequest 'http://localhost:8080/Account/Register' -UseBasicParsing
if ($page.Content -match 'Local demo' -or $page.Content -notmatch 'Send verification code') {
    throw 'Check the mail configuration and restart the AroundMe app pool.'
}
Write-Host 'SMTP settings loaded. Request a code at http://localhost:8080/Account/Register to verify delivery.'
