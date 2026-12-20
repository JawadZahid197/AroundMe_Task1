# AroundMe evaluation guide

## Start the demonstration

Use the .NET 10 SDK and run the following from the repository root.

```sh
dotnet run --project AroundMe --launch-profile Portable
```

Open http://localhost:5272 in a regular window and a private window. Use two separate accounts with different emails. Each new password needs 8–128 characters with uppercase, lowercase, a digit and a punctuation symbol. Wait for the green Live indicator on Explore and Details. Keep the terminal and the browser Network panel visible.

Portable runs SQLite. If the evaluator requires SQL Server, use the http profile on Windows with LocalDB or configure both SQL Server connection strings. The two profiles use separate data. Check the SQL Server setup and IIS instructions in README.md before the demo.

## Five-minute walkthrough

| Time | What to demonstrate | Evidence |
| --- | --- | --- |
| 0–1 min | Open /Places/Create while signed out. Register A with a city, then register B in the private window. | Anonymous users reach Login. Registration creates an Identity profile and an integer user link. |
| 1–2 min | Leave B on Explore. A posts a Cafe with a photo. | B sees the card and count update automatically. Inspect /hubs/places/negotiate and the active transport in Network. |
| 2–3 min | In B, choose Park, then All places. Type a keyword in the search box. | Network shows a GET to /Home/SearchResults with search and categoryId. The response contains the cards partial. No new document loads. |
| 3–4 min | Open the same place in both windows. Type a draft in A. Like, save and comment from B. | A sees the like count and comment, keeps its draft and still has its own Save button. Only B sees the bookmark in Saved. |
| 4–5 min | Repeat an unfiltered search, then edit the place as A. Show the terminal. Try the edit URL as B. | Discovery cache HIT on repeats and MISS after a change. B receives 404 on another member's edit route. Delete the test post as A. |

## Viva questions and short answers

**AJAX aur SignalR mein farq kya hai?** AJAX mein browser request bhejta hai. SignalR mein server connected browsers ko event bhej sakta hai. AroundMe mein event milne par browser AJAX se latest HTML leta hai. Search input uses a 350 ms debounce and cancels older requests. See AroundMe/wwwroot/js/places-ajax.js, Controllers/HomeController.cs and Views/Home/_PlaceResults.cshtml.

**Real-time update ka flow kya hai?** MVC controller database write complete karta hai. PlaceUpdates public cache invalidate karta hai aur PlaceChanged event bhejta hai. live.js relevant page ko refresh karta hai. The hub sends only a place ID and change type. The browser fetches the partial with its own cookie. A bookmark is private and triggers no public broadcast. See Hubs/PlacesHub.cs, Services/PlaceUpdates.cs, Controllers/PlacesController.cs and wwwroot/js/live.js.

**Cache kab expire hota hai?** IMemoryCache mein public cards, categories aur counts 60 seconds tak rehte hain. Create, edit, delete, like aur registration ke baad cache foran invalidate hota hai. Search terms do not create new cache keys. Filtered results query Dapper. Comments are read on the details page and do not affect the public snapshot. A semaphore serializes cache fills and invalidation. See Services/DiscoveryCache.cs and Services/HomeService.cs. Debug logging is enabled for this cache in Development.

**Authentication aur authorization mein farq kya hai?** Authentication user ki identity verify karti hai. Authorization decide karti hai ke user kis resource ko change kar sakta hai. Identity uses UserManager, SignInManager, password hashes and an HTTP-only login cookie. Five failed sign-ins lock the account for five minutes. Valid local return URLs are allowed. The controller gets the user ID from the signed-in account. Edit and delete also check ownership in SQL. See Program.cs and both AccountController.cs and PlacesController.cs.

**CSRF aur SQL injection kaise handle hote hain?** MVC forms mein antiforgery token hota hai. AJAX FormData mein wohi token bhejta hai. Dapper queries values ko parameters se bind karti hain. Reaction table names are selected from two hardcoded names. Razor encodes user comments and descriptions.

**Repository pattern aur DI kahan hain?** Program.cs registers scoped repository interfaces and implementations. HomeService and PlacesController receive them through constructors. SQL lives in Repositories. Identity uses EF Core. Place queries use Dapper. The singleton cache stores public data and never retains a scoped database connection.

**Layouts aur sections kahan hain?** Views/Shared/_Layout.cshtml renders Styles, PageBanner and Scripts. Home supplies Scripts. Privacy supplies Styles and PageBanner. Views/Places/_Details.cshtml serves both initial rendering and AJAX updates.

## Repeatable checks

Use a disposable database. These tests create accounts, exercise writes and remove their own test places. Run them separately with the app already running. Start with no Park posts for the browser category test.

```sh
python3 tests/smoke.py http://localhost:5272
npm install --no-save --package-lock=false playwright
npx playwright install chromium
node tests/browser.cjs http://localhost:5272
```

The browser test uses two independent contexts. The Python test also checks invalid uploads, invalid categories, missing antiforgery tokens, login lockout, duplicate email, private saves, comment ownership and file cleanup. Run lockout checks with test accounts only.

## Deployment boundaries

The cache and SignalR connections run in one application instance. A multi-server deployment needs coordinated invalidation and SignalR scale-out. If the hub disconnects, normal navigation and form submissions still work. Live updates resume after reconnection. The demo is not evidence of a Windows IIS deployment. On IIS verify SQL permissions, upload access, HTTPS, the SignalR connection and the same two-window flow.
