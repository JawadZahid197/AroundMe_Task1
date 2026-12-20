"""Run only on a disposable Development instance with Mail__Pickup enabled."""
from email import policy
from email.parser import BytesParser
from pathlib import Path
from urllib.parse import parse_qs

# Shared local HTTP helper. The normal smoke suite is run separately.
from localclient import Browser, base, suffix

mailbox = Path("App_Data/Mail")
assert mailbox.is_dir() or Path("App_Data").is_dir()
browser = Browser()
account = "mail" + suffix + "@example.test"
password = "Start1!x"
login = "/Account/Login"
register = "/Account/Register"
credentials = dict(Email=account, Password=password)

def link(action):
    latest = max(mailbox.glob("*.eml"), key=lambda p: p.stat().st_mtime_ns)
    message = BytesParser(policy=policy.default).parsebytes(latest.read_bytes())
    assert message["To"] == account
    return next(line[len(base):] for line in message.get_content().splitlines()
                if line.startswith(base + "/Account/" + action))

page = browser.post(register, register, dict(**credentials, FullName="Test User",
    Username="mail"+suffix, ConfirmPassword=password))
assert "Check your email" in page
assert "Invalid login" in browser.post(login, login, credentials)
assert "Email confirmed" in browser.get(link("Confirm"))
assert "Logout" in browser.post(login, login, credentials)
browser.post("/Account/Logout", "/")
recover = "/Account/Recover"
browser.post(recover, recover, dict(Email=account))
reset = link("Reset")
args = parse_qs(reset.split("?")[1])
data = dict(Id=args["id"][0], Code=args["code"][0], Password="Reset1!x", ConfirmPassword="Reset1!x")
assert "Password updated" in browser.post("/Account/Reset", reset, data)
assert "Invalid or expired" in browser.post("/Account/Reset", reset, data)
assert "Invalid login" in browser.post(login, login, credentials)
assert "Logout" in browser.post(login, login, dict(Email=account, Password=data["Password"]))
print("PASS: confirmation required, mailbox link, reset, single use, old and new passwords")
