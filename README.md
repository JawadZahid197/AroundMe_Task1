# AroundMe • Deliverable 5

AroundMe lets visitors discover local recommendations and lets members share, discuss and save places. The IIS demo runs at [localhost on port 8080](http://localhost:8080/) on the configured Windows computer. Visual Studio uses a separate LocalDB data set. Accounts created in one instance do not automatically appear in the other.

## Evaluation walkthrough

1. Open [the static prototype](D1/index.html) for the standalone Bootstrap home, login and signup pages. The following steps use the live MVC application.
2. Open the IIS site in two browser profiles. Choose a category. The result cards change through AJAX. Open a place and return home to see Recently viewed.
3. Request an email code first (see Email signup below). Enter the six digits, then choose a unique username, full name and optional city. Use 12–128 characters including an uppercase letter, a lowercase letter, a digit and a symbol. Guests can browse. Signed-in members have My places and Share a Place. The project has one member type. Ownership determines edit and delete access.
4. Post a place with a category, description and location. Optionally upload a JPEG, PNG or WebP up to 5 MB. Watch the other homepage for a SignalR notification and an automatic feed update. Select All places to see posts in every category. Edit the post, replace or remove the photo, then return to My places.
5. Register a different member in the second profile. Like and save the place, find it under My places, and add, edit and delete a comment. Only the author can change a comment. Only the place owner can edit or delete the place.
6. Sign out to clear recent history. Sign back in to see saved places. Delete the test place as its owner. Its comments, likes and bookmarks are removed in the same SQL transaction.

## Run from source on Windows

Install the .NET 10 SDK, SQL Server Express LocalDB and sqlcmd. Open PowerShell in the solution directory. For a **new installation only**, create the empty application database and populate it with tables and categories. Existing installations should retain both databases and their uploads.

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -C -b -Q "CREATE DATABASE AroundMeDB"
# Continue only if the new database was created successfully.
sqlcmd -S "(localdb)\MSSQLLocalDB" -C -b -d AroundMeDB -i AroundMe/Database/D4_CreatePlaces.sql
```

The updated schema includes Comments and Bookmarks. For an older minimal D4 schema missing those tables, run only the final two conditional CREATE TABLE blocks. Identity creates AroundMeIdentityDB on first start. For an existing D2 identity database missing City, back it up and apply AroundMe/Database/D3_Identity_AddCity.sql.

```powershell
dotnet restore AroundMe.slnx
dotnet build AroundMe.slnx -c Release
dotnet run --project AroundMe --launch-profile http
```

Open [the development server](http://localhost:5272/). A fresh installation starts with an empty directory. Register and share a place to populate it. User accounts, uploaded photos and database files are excluded from the submission.

## IIS

Publish with `dotnet publish AroundMe/AroundMe.csproj -c Release -o artifacts/site`. The configured IIS site uses the .NET 10 Hosting Bundle, an AroundMe pool and Windows authentication to SQL Express on .\SQLEXPRESS for both database connections. Use anonymous HTTP access to the site so ASP.NET Core Identity handles member login. Provide the pool database access and write permission to wwwroot/Uploads. Back up the deployment, take the app offline using app_offline.htm, copy release files while preserving site-specific configuration and uploads, then remove app_offline.htm. The checked-in settings target LocalDB. Do not replace IIS connection strings with those defaults.

This single-instance HTTP deployment is for local coursework. Use HTTPS before exposing it publicly. Session history expires after 30 minutes of inactivity. Session and memory cache reset when the process restarts. SignalR uses a bundled client. Category images can use external photos with local SVG fallbacks.

## Implementation and verification

- MVC controllers and Razor views use ASP.NET Core Identity with EF Core, FullName, City and LegacyUserId. State-changing forms use anti-forgery tokens.
- Program.cs registers interfaces and repositories through dependency injection. Dapper handles place queries, owner-scoped changes and community interactions. Popular places use a two-minute memory cache with invalidation on updates.
- The integration test requires Node.js 22+, sqlcmd and permission to clean up its own temporary records in the two demo databases. Run `node tests/evaluation.mjs --iis` on the configured IIS computer. For LocalDB use Development preview mode. From the solution root start the app with `$env:ASPNETCORE_ENVIRONMENT="Development"; dotnet run --project AroundMe --no-launch-profile --urls http://127.0.0.1:5187` and run `node tests/evaluation.mjs` in another terminal. Use only the matching local demo databases.
- The test registers two temporary accounts, checks authorization, validates input and photos, verifies real-time delivery through SignalR long polling, exercises place and comment CRUD, saves and likes, and checks logout and session clearing. It removes the temporary records in a finally block.
- Earlier milestone notes are historical. Azure deployment is outside the final requirements.

## Email signup

New password accounts require a six-digit code before profile creation. Only the latest code works. It expires after ten minutes or five incorrect guesses. Wait 60 seconds between sends. Up to ten send requests per IP are allowed every ten minutes. After verification, finish registration within 15 minutes. Codes and verification sessions are held in memory on one server and expire on restart. Existing accounts keep their sign-in access.

**Local preview** is for demonstration only. It does not prove control of a real inbox. On this IIS host open the newest matching text file under `C:\AroundMePublished\App_Data\MailPreview` locally. Visual Studio Development uses `AroundMe/App_Data/MailPreview`. Enter the six-digit code in the browser. Preview files contain email addresses and codes. Keep them private and delete them after the demonstration. The automated tests require preview mode and remove their own preview files. Do not enable preview on a public server.

**Real email** requires a sending mailbox. On the configured IIS machine open PowerShell in the extracted solution folder and run `.\Configure-Mail.ps1` for Gmail, or `.\Configure-Mail.ps1 -HostName smtp.example.com -Port 587` for a different STARTTLS provider. Enter the sender address, SMTP username and app password locally. For Gmail, enable two-step verification and use an [app password](https://support.google.com/accounts/answer/185833) if available. The script creates or updates a private appsettings.Mail.json in the IIS deployment and checks that preview mode is off. Request a code at /Account/Register and confirm receipt to verify delivery. Protect the settings file and backups. Never commit credentials.

On another host supply Mail__Host, Mail__Port, Mail__From, Mail__User and Mail__Password via secret configuration. Without a provider or explicit preview mode, email signup remains disabled. Use HTTPS for any non-local deployment.

## Google sign-in

Create a **Web application** OAuth client in [Google Cloud](https://console.cloud.google.com/auth/clients). Configure the consent screen and add your evaluation accounts as test users if the app is in testing. Register the exact redirect URI `http://localhost:8080/signin-google` for IIS. Use localhost for this local demo. For other hosts use HTTPS.

From the extracted project root on the IIS computer run `.\Configure-Google.ps1` in PowerShell. It prompts for the client ID and secret, creates a restricted production settings file outside the source tree and restarts the site. Keep that file and backups containing it private. For Visual Studio, register `https://localhost:7243/signin-google` and use Manage User Secrets with keys `Authentication:Google:ClientId` and `Authentication:Google:ClientSecret`. Run the HTTPS launch profile. See [Microsoft's setup guide](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/social/google-logins?view=aspnetcore-10.0).

The Google button appears when both settings exist. First-time Google members receive a generated public username. Existing members must sign in with their password and connect the matching Google account from My places. A matching email alone does not authorize account access.
