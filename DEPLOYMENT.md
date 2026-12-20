# Launching AroundMe

## Start with an empty site

Use a fresh checkout of the complete-aroundme branch. Run these commands from the folder containing AroundMe.slnx with the .NET 10 SDK installed.

```sh
dotnet restore AroundMe.slnx
dotnet publish AroundMe -c Release -o publish
```

Deploy only the new publish directory. Use a new output folder for every release. The build excludes local App_Data and wwwroot/Uploads. No accounts, photos or recommendations are seeded. The setup scripts create categories. Point a new site at **two new, empty databases**. Connecting to existing databases displays their records, including any earlier test posts.

If keeping real posts from another installation, back up both databases and photos together. Restore the databases as a pair. Copy the contents of App_Data/Uploads and any earlier wwwroot/Uploads into the persistent UploadRoot, retaining the original filenames. Review older files before serving them. Files with GUID names and supported extensions work with the current route. Review custom filenames and schemas before migration. Remove unwanted records through the original author's Delete action. Do not clear a shared database just to remove test content.

## Configure the host

Use one app instance with HTTPS. On Windows IIS install the matching .NET 10 Hosting Bundle and enable WebSockets. Set the app pool to No Managed Code. The app needs a persistent writable folder for uploads outside the website, persistent ASP.NET Core Data Protection keys protected by the hosting account, and access to both databases. Configure the following through hosting settings or a secret manager. Keep real credentials out of Git.

| Setting | Value |
| --- | --- |
| ASPNETCORE_ENVIRONMENT | Production |
| PublicUrl | Exact HTTPS origin, including any application path, used for email links |
| AllowedHosts | Your actual host name, without scheme or path |
| SupportEmail | Monitored address for account and content requests |
| UploadRoot | Absolute persistent path outside the publish folder, e.g. D:\AroundMeData\Photos |
| UseSqlite | false for SQL Server |
| ConnectionStrings__AroundMeDB | SQL Server connection string for posts and legacy keys |
| ConnectionStrings__IdentityDB | Separate SQL Server connection string for Identity |
| InitializeDatabase | true for first provisioning, then false after confirming schema and reducing DB privileges |
| Mail__Host | SMTP server supporting authenticated STARTTLS |
| Mail__Port | 587 unless the provider specifies another STARTTLS port |
| Mail__Username | SMTP account |
| Mail__Password | Provider SMTP secret |
| Mail__From | Sender address verified at your mail provider |

Replace both LocalDB defaults on the host. Use encrypted database connections with certificate validation. For a restricted SQL account, provision using a separate deployment identity first. First startup can create missing databases and tables and add the Identity City column. Review Database/SetupSqlServer.sql against any existing D1 schema. Keep recovery backups. Do not copy your development users or test files into production.

Use direct HTTPS or IIS HTTPS integration. For another reverse proxy, configure trusted forwarding for the HTTPS scheme and client IP before using this deployment. Plain HTTP requests are redirected or rejected outside Development. Keep tokens and query strings out of request logs, including proxy logs. Protect the mail service and monitor delivery failures. Email confirmation and recovery require the configured SMTP provider in production. Links expire after one hour. Production never uses local mail pickup.

## Checks before opening registration

1. On a staging site, verify HTTPS and a clean empty directory. The first public page should contain zero places and zero members.
2. Create a new account using a mailbox you control. Verify that login requires confirmation, confirm the address and test sign-in. For older accounts use Resend confirmation email. Passwords from the old policy may need an emailed reset.
3. Request a reset, check delivery and verify the old password and reused link fail. Check the spam folder and provider logs if mail does not arrive.
4. Post a photo you own and inspect the card and full image in a private browser. Restart the app and verify persistence. Edit and delete the post, then verify the old image URL is unavailable. Test a text-only post too.
5. Test another user's access, bookmarks, comments and SignalR using EVALUATION.md. Only run automated checks against a disposable local instance. Check the privacy page, contact details, content removal process, log retention, backup restoration and storage limits before inviting public users.

## Local confirmation test without delivering email

Use a disposable copy. From the repository root, in PowerShell run

```powershell
$env:Mail__Enabled = "true"
$env:Mail__Pickup = "true"
$env:PublicUrl = "http://localhost:5272"
dotnet run --project AroundMe --launch-profile Portable
```

In another terminal, from the AroundMe project subfolder, run `python ../tests/mail.py http://localhost:5272`. Development pickup writes private .eml files into App_Data/Mail. Treat these as credentials. Do not publish them. Close the PowerShell session to discard the temporary settings. The ordinary Portable profile lets you test accounts locally without SMTP.
