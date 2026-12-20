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


