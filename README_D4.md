# AroundMe D4 — 50% milestone

Based on D3. Generic Dapper repository supports read operations for CategoryItem and PlaceCard; existing specialized repositories retain writes. PopularPlaces and RecentPlaces are view components. Details records the last five viewed IDs in session; logout clears session. Categories and popular places use IMemoryCache; adding a place invalidates popular places. SignalR broadcasts a new place name after insertion. Client library loads from jsDelivr (internet required).

## Local
Open AroundMe.slnx, build and run. Existing D3 LocalDB databases required; run D3 City migration if not already applied. Open two browsers, register/login in one, add a place, observe notification in the other. Open Details and return home to see recent places. Test AJAX and registration as before.

## Docker / Azure
From solution root: `docker build -t aroundme:d4 .`.
LocalDB cannot run in Linux containers. Use two Azure SQL databases: one for places (run Database/D4_CreatePlaces.sql on an empty database), one empty for Identity (EnsureCreated creates tables). For existing data, migrate both databases and uploads together instead; the fresh schema is inferred from D3 queries, not an export of your local database.
Set environment variables `ConnectionStrings__AroundMeDB` and `ConnectionStrings__IdentityDB` using Azure secrets, with encrypted SQL connections. Never commit credentials. For local Docker use environment variables with a reachable SQL Server, not LocalDB.
Push image to an approved registry and create Azure Container App with external HTTPS ingress, target port 8080, min/max replicas 1. Set `BehindHttpsProxy=true` only when HTTPS is enforced at ingress; do not enable insecure ingress. Configure persistent Azure Files mounts at /app/wwwroot/Uploads and /keys, set DataProtectionPath=/keys. Check SQL firewall/network access, storage permissions, logs and live URL. In-memory sessions/cache and SignalR connections are lost on restart; single replica is required for this demonstration. Review package vulnerability warnings and upload security before public use.

Azure account approval, resource creation, database setup, image build, runtime testing and live deployment are not performed by this ZIP. Check Azure costs and quotas before creating resources.

## Current submission scope
Azure live deployment is deferred; Docker and Azure setup files are retained for a later milestone. Frontend refreshed across MVC views.
