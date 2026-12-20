# AroundMe

Discover community recommendations, filter by category, and share a place with an optional photo. Visitors can browse full posts. Members can like, save, and comment, manage their own posts and remove their own comments. Saved lists are private.

## Quick start

Install the .NET 10 SDK. From the repository root, run

```sh
dotnet run --project AroundMe --launch-profile Portable
```

Open http://localhost:5272. In Visual Studio, open AroundMe.slnx and select **Portable** for the same setup. The app creates two local SQLite files in AroundMe/App_Data and seeds six categories. Register an account, then select **Share a Place**. The first launch has no sample posts or shared passwords. Photos are stored in AroundMe/wwwroot/Uploads. Back up the databases and photos together.

## SQL Server and existing installations

The original http and https launch profiles still use SQL Server LocalDB on Windows. Portable data is separate. To use the original database, start with

```sh
dotnet run --project AroundMe --launch-profile http
```

Back up any existing databases before first run. Configure ConnectionStrings__AroundMeDB and ConnectionStrings__IdentityDB as environment variables for other SQL Server instances. Use separate databases. The initial setup account needs permission to create missing databases and tables. Startup initializes Identity, adds City when missing, and applies AroundMe/Database/SetupSqlServer.sql to the places database. It keeps existing rows and expects the D1 columns including Likes.UserId and Likes.PlaceId. Check custom schemas against that script first. Existing D1-only passwords are not migrated. Register a new username and email for a demo.

For IIS, publish with `dotnet publish AroundMe -c Release -o publish`. Use the matching ASP.NET Core Hosting Bundle and a dedicated pool with No Managed Code. Configure SQL Server and HTTPS, and grant write access to the uploads directory. Once the databases are provisioned, set InitializeDatabase=false for a runtime account without schema privileges. Keep the upload directory across deployments. Restrict local demonstration profiles to development. Review the coursework privacy text before public deployment.

## Verification

```sh
dotnet build AroundMe.slnx -c Release
```

For the integration test, start a disposable Portable instance with a fresh data directory. In a second terminal, run

```sh
python3 tests/smoke.py http://localhost:5272
```

The test creates two accounts and a temporary post. It checks login, authorization, validation, file upload and cleanup, filtered results, details, comments, likes, bookmarks, editing, and deletion. The test accounts remain in the test database. For an additional browser check, search and switch categories while watching the network panel for GET requests to Home/SearchResults without page reloads.

The D2 and D3 notes describe earlier submissions. Current MVC code uses Controllers, Views, Repositories, Dapper and ASP.NET Core Identity. The project excludes the earlier Razor Pages and D2 service repository from the build.

## Evaluation and real-time updates

See [EVALUATION.md](EVALUATION.md) for a two-window walkthrough, source files, viva questions, cache logging and the browser test. The SignalR browser client is bundled locally under wwwroot/lib/signalr. Node is only needed for the optional Playwright test. Use an 8–128 character password with a lowercase letter and a number when registering.
