"""Use a disposable local instance only."""
import re
from urllib.error import HTTPError
from localclient import Browser, base, suffix, password, png

def missing(action):
    try:
        action()
    except HTTPError as error:
        assert error.code == 404, error.code
    else:
        raise AssertionError("Expected 404")


owner, guest = Browser(), Browser()
try:
    guest.client.open(base + "/Account/Register", b"Username=invalid")
except HTTPError as error:
    assert error.code == 400
else:
    raise AssertionError("Registration must require an antiforgery token")
create = "/Places/Create"
assert "Login" in owner.get(create) and owner.path == "/Account/Login"
assert "Privacy Policy" in owner.get("/Home/Privacy")
for bad in ("aA1!abc", "lowercase!1", "UPPERCASE!1", "NoDigits!", "NoSymbols1", "Space123 "):
    invalid = guest.post("/Account/Register", "/Account/Register", dict(
        Username="bad"+suffix, Email="bad"+suffix+"@example.test", FullName="Invalid",
        Password=bad, ConfirmPassword=bad))
    assert "Logout" not in invalid and "field-validation-error" in invalid
owner.register("owner")
assert "already registered" in guest.post("/Account/Register", "/Account/Register", dict(
    Username="again"+suffix, Email=owner.email, FullName="Duplicate",
    Password=password, ConfirmPassword=password))
assert "Login" in guest.get("/Places/Saved") and guest.path == "/Account/Login"
fields = dict(PlaceName="Corner " + suffix, CategoryId=1, Description="Quiet spot", Location="Lahore")
assert "Choose a JPG" in owner.post(create, create, fields, b"incorrect image data")
assert "Select a valid category" in owner.post(create, create, dict(fields, CategoryId=99999))
assert "Choose a JPG" in owner.post(create, create, fields, png[:18])
page = owner.post(create, create, fields, png)
details = owner.path
assert details.startswith("/Places/Details/"), page[:1000]
place = details.split("/")[-1]
image = re.search(r'src="(/Uploads/[^"]+)"', page)[1]
with owner.client.open(base + image) as photo:
    assert photo.headers["Content-Type"] == "image/webp"
    assert photo.read()[8:12] == b"WEBP"
assert image in guest.get("/")
assert details in guest.get("/Home/SearchResults?search=" + suffix + "&categoryId=1")
assert details not in guest.get("/Home/SearchResults?search=" + suffix + "&categoryId=2")
assert "Log in to like" in guest.get(details)
guest.register("reader")
edit = "/Places/Edit/" + place
delete = "/Places/Delete/" + place
missing(lambda: guest.post(edit, details, fields))
missing(lambda: guest.post(delete, details))
react = "/Places/React/" + place
for _ in range(2):
    assert "1 like" in guest.post(react, details, dict(enabled=True))
assert "0 likes" in guest.post(react, details, dict(enabled=False))
guest.post(react, details, dict(enabled=True, bookmark=True))
guest.post(react, details, dict(enabled=False, bookmark=True))
assert details not in guest.get("/Places/Saved")
guest.post(react, details, dict(enabled=True, bookmark=True))
assert details in guest.get("/Places/Saved") and details not in owner.get("/Places/Saved")
page = guest.post("/Places/Comment/" + place, details, dict(body="<b>Helpful</b>"))
assert "&lt;b&gt;Helpful" in page
comment = re.search(r'name="commentId" value="(\d+)"', page)[1]
remove = "/Places/RemoveComment/" + place
assert "Helpful" in owner.post(remove, details, dict(commentId=comment))
assert "Helpful" not in guest.post(remove, details, dict(commentId=comment))
assert "Updated" in owner.post(edit, edit, dict(fields, Description="Updated"))
assert image in guest.get(details)
owner.post("/Account/Logout", "/")
assert "Invalid login" in owner.post("/Account/Login", "/Account/Login", dict(Email=owner.email, Password="BadPass1"))
assert "Logout" in owner.post("/Account/Login", "/Account/Login", dict(
    Email=owner.email, Password=password, ReturnUrl="https://example.invalid/"))
assert owner.path == "/"
owner.post(delete, details)
missing(lambda: guest.get(details))
missing(lambda: guest.get(image))
assert details not in guest.get("/Places/Saved")
guest.post("/Account/Logout", "/")
login = "/Account/Login"
for _ in range(5):
    assert "Invalid login" in guest.post(login, login, dict(Email=guest.email, Password="BadPass1"))
assert "Invalid login" in guest.post(login, login, dict(Email=guest.email, Password=password))
print("PASS: CSRF, anonymous restrictions, duplicate email, login errors, safe redirect and lockout")
print("PASS: accounts, uploads, search, privacy, ownership, likes, bookmarks, comments, edit and deletion")
