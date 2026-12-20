// Run against a disposable Portable database. See EVALUATION.md.
const assert = require("node:assert/strict");
const { chromium } = require("playwright");
const root = process.argv[2] || "http://localhost:5272";
assert(["127.0.0.1", "localhost"].includes(new URL(root).hostname));
const suffix = Date.now().toString(36);
const name = "Garden Cafe " + suffix;
const button = (page, label) => page.getByRole("button", { name: label, exact: true });
const visible = (page, text) => page.getByText(text, { exact: true }).first().waitFor();
const fit = async page => assert(await page.evaluate(() =>
    document.documentElement.scrollWidth <= innerWidth), "Horizontal overflow");

async function register(page, user) {
    await page.goto(root + "/Account/Register");
    await page.fill("#FullName", "Test Member");
    await page.fill("#Username", user + suffix);
    await page.fill("#Email", user + suffix + "@example.test");
    await page.fill("#Password", "Test1!" + suffix);
    await page.fill("#ConfirmPassword", "Test1!" + suffix);
    await button(page, "Create account").click();
    await visible(page, "Live");
}

async function run(browser) {
    const owner = await browser.newPage({ viewport: { width: 1280, height: 960 } });
    const reader = await browser.newPage({ viewport: { width: 375, height: 820 } });
    const errors = [];
    for (const page of [owner, reader]) {
        page.setDefaultTimeout(12000);
        page.on("pageerror", e => errors.push(e.message));
        page.on("response", r => { if (r.status() >= 500) errors.push(r.url()); });
    }
    try {
        await owner.goto(root + "/Account/Login");
        await owner.fill("#Password", "example");
        await button(owner, "Show").click();
        assert.equal(await owner.locator("#Password").getAttribute("type"), "text");
        await button(owner, "Hide").click();
        await owner.fill("#Password", "");
        if (process.env.CAPTURE) await owner.screenshot({ path: "login.png", fullPage: true });
        await register(owner, "author");
        await register(reader, "guest");
        await fit(reader);
        for (const width of [320, 375, 768]) {
            await reader.setViewportSize({ width, height: 820 });
            await fit(reader);
            assert(await reader.evaluate(() =>
                document.querySelector("#search-form button").getBoundingClientRect().right <=
                document.querySelector(".hero").getBoundingClientRect().right), "Search button clipped");
        }
        await reader.setViewportSize({ width: 375, height: 820 });
        await reader.evaluate(() => window.sameDocument = true);
        await owner.goto(root + "/Places/Create");
        await owner.fill("#PlaceName", name);
        await owner.selectOption("#CategoryId", { label: "Cafe" });
        await owner.fill("#Location", "Lahore");
        await owner.fill("#Description", "A quiet garden with outdoor seating.");
        await button(owner, "Post place").click();
        await visible(owner, "Live");
        await visible(reader, name);
        assert.equal(await reader.locator(".place-card img").count(), 0);
        await fit(reader);
        console.log("PASS live creation and mobile width");
        if (process.env.CAPTURE) await reader.screenshot({ path: "mobile.png", fullPage: true });
        await reader.getByText("Park", { exact: true }).first().click();
        await visible(reader, "No places found");
        await reader.getByText("All places", { exact: true }).click();
        await visible(reader, name);
        await reader.fill("[name=Search]", "nohits" + suffix);
        await visible(reader, "No places found");
        await reader.fill("[name=Search]", suffix);
        await visible(reader, name);
        assert(await reader.evaluate(() => window.sameDocument));
        console.log("PASS AJAX chips and debounced search without navigation");
        await reader.locator(".btn-view").first().click();
        await visible(reader, "Live");
        await reader.evaluate(() => window.sameDocument = true);
        await owner.fill("#body", "Unsent draft");
        await button(reader, "Like").click();
        await button(reader, "Unlike").waitFor();
        await owner.getByText(/· 1 like$/).waitFor();
        await button(reader, "Save place").click();
        await button(reader, "Remove from saved").waitFor();
        await button(owner, "Save place").waitFor();
        await reader.fill("#body", "Try the terrace");
        await button(reader, "Post comment").click();
        await visible(owner, "Try the terrace");
        assert.equal(await owner.inputValue("#body"), "Unsent draft");
        assert(await reader.evaluate(() => window.sameDocument));
        await fit(reader);
        console.log("PASS live likes, private saves, comments and draft retention");
        await button(reader, "Delete comment").click();
        await visible(owner, "Comments (0)");
        await owner.goto(root + "/");
        await visible(owner, name);
        if (process.env.CAPTURE) await owner.screenshot({ path: "desktop.png", fullPage: true });
        await owner.locator(".btn-view").first().click();
        await owner.locator("summary").click();
        await button(owner, "Confirm deletion").click();
        await visible(reader, "This place has been removed.");
        assert.deepEqual(errors, []);
        console.log("PASS live delete and no script or server errors");
    } catch (e) {
        for (const page of [owner, reader]) console.log(page.url(), await page.locator("body").innerText());
        console.log(errors);
        throw e;
    }
}

(async () => {
    const browser = await chromium.launch();
    try { await run(browser); }
    finally { await browser.close(); }
})().catch(e => { console.error(e); process.exitCode = 1; });
