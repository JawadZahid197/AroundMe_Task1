"""Run against a disposable local AroundMe instance with a fresh database."""
import base64
import http.cookiejar
import re
import sys
import uuid
from urllib.error import HTTPError
from urllib.parse import urlencode, urlsplit
from urllib.request import build_opener, HTTPCookieProcessor

base = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5401"
assert urlsplit(base).hostname in {"localhost", "127.0.0.1"}
suffix = uuid.uuid4().hex[:10]
password = "Test!1" + uuid.uuid4().hex
png = base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=")


class Browser:
    def __init__(self):
        self.client = build_opener(HTTPCookieProcessor(http.cookiejar.CookieJar()))

    def get(self, path):
        with self.client.open(base + path) as response:
            self.path = urlsplit(response.url).path
            return response.read().decode()

    def post(self, path, form, fields=None, photo=None):
        page = self.get(form)
        token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', page)
        assert token, form
        values = dict(fields or {}, __RequestVerificationToken=token[1])
        if photo is None:
            response = self.client.open(base + path, urlencode(values).encode())
        else:
            from urllib.request import Request
            boundary = uuid.uuid4().hex
            data = b""
            for key, value in values.items():
                data += f'--{boundary}\r\nContent-Disposition: form-data; name="{key}"\r\n\r\n{value}\r\n'.encode()
            data += f'--{boundary}\r\nContent-Disposition: form-data; name="Photo"; filename="sample.png"\r\nContent-Type: image/png\r\n\r\n'.encode()
            data += photo + f'\r\n--{boundary}--\r\n'.encode()
            response = self.client.open(Request(base + path, data, {"Content-Type": "multipart/form-data; boundary=" + boundary}))
        with response:
            self.path = urlsplit(response.url).path
            return response.read().decode()

    def register(self, name):
        self.name = name + suffix
        self.email = self.name + "@example.test"
        page = self.post("/Account/Register", "/Account/Register", dict(
            Username=self.name, Email=self.email, FullName="Test Member", City="Lahore",
            Password=password, ConfirmPassword=password))
        assert "Logout" in page, page[:1500]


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
owner.register("owner")
assert "already registered" in guest.post("/Account/Register", "/Account/Register", dict(
    Username="again"+suffix, Email=owner.email, FullName="Duplicate",
    Password=password, ConfirmPassword=password))
assert "Login" in guest.get("/Places/Saved") and guest.path == "/Account/Login"
fields = dict(PlaceName="Corner " + suffix, CategoryId=1, Description="Quiet spot", Location="Lahore")
assert "Choose a JPG" in owner.post(create, create, fields, b"incorrect image data")
assert "Select a valid category" in owner.post(create, create, dict(fields, CategoryId=99999))
page = owner.post(create, create, fields, png)
details = owner.path
assert details.startswith("/Places/Details/"), page[:1000]
place = details.split("/")[-1]
image = re.search(r'src="(/Uploads/[^"]+)"', page)[1]
assert owner.client.open(base + image).read() == png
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
