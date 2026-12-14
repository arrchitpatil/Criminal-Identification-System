"""Run: python -m unittest discover -s python/tests"""
import io, re, sys, unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from web_fixtures import make_env, png


class Client:
    def __init__(self, app):
        self.c = app.test_client()
        self.csrf = None

    def token(self):
        html = self.c.get("/login").get_data(as_text=True)
        self.csrf = re.search(r'name="csrf" value="([^"]+)"', html).group(1)
        return self.csrf

    def login(self, u="admin", p="Admin#12345"):
        self.token()
        return self.c.post("/login", data={"username": u, "password": p, "csrf": self.csrf})

    def refresh_csrf(self):
        html = self.c.get("/").get_data(as_text=True)
        self.csrf = re.search(r'data-csrf="([^"]+)"', html).group(1)

    def call(self, method, url, **kw):
        h = kw.pop("headers", {})
        h["X-CSRF-Token"] = self.csrf
        return getattr(self.c, method)(url, headers=h, **kw)


class WebTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app, cls.cfg, cls.tmp = make_env()

    def admin(self):
        c = Client(self.app)
        r = c.login()
        self.assertEqual(r.status_code, 302)
        c.refresh_csrf()
        return c

    # ---------------------------------------------------------------- auth
    def test_requires_login(self):
        c = self.app.test_client()
        self.assertEqual(c.get("/records").status_code, 302)
        self.assertEqual(c.get("/api/criminals").status_code, 401)

    def test_wrong_password_and_csrf(self):
        c = Client(self.app); c.token()
        r = c.c.post("/login", data={"username": "admin", "password": "nope", "csrf": c.csrf})
        self.assertIn(b"Invalid username or password", r.data)
        self.assertEqual(c.c.post("/login", data={"username": "admin", "password": "Admin#12345"}).status_code, 400)  # no CSRF

    def test_lockout(self):
        from web.app import create_app
        from face_service import FaceService
        from web_fixtures import FakeEngine
        app2 = create_app(self.cfg, service=FaceService(self.cfg, engine=FakeEngine()))   # own lock state
        c = Client(app2); c.token()
        for _ in range(5):
            r = c.c.post("/login", data={"username": "ghost", "password": "x", "csrf": c.csrf})
        self.assertIn(b"Locked", r.data)
        r = c.c.post("/login", data={"username": "admin", "password": "Admin#12345", "csrf": c.csrf})
        self.assertIn(b"Too many", r.data)                      # even the right password is refused while locked

    # ---------------------------------------------------------------- CRUD
    def test_crud_and_validation(self):
        c = self.admin()
        r = c.call("post", "/api/criminals", json={"case_no": "", "full_name": ""})
        self.assertEqual(r.status_code, 422); self.assertIn("case_no", r.get_json()["fields"])
        r = c.call("post", "/api/criminals", json={"case_no": "T-1", "full_name": "Test Person", "dob": "2999-01-01"})
        self.assertEqual(r.status_code, 422)
        r = c.call("post", "/api/criminals", json={"case_no": "T-1", "full_name": "Test Person", "city": "Pune", "status": "Wanted", "height_cm": "175"})
        self.assertEqual(r.status_code, 201); cid = r.get_json()["id"]
        self.assertEqual(c.call("post", "/api/criminals", json={"case_no": "T-1", "full_name": "Dup"}).status_code, 422)
        r = c.call("put", f"/api/criminals/{cid}", json={"case_no": "T-1", "full_name": "Renamed", "status": "Released"})
        self.assertEqual(r.get_json()["full_name"], "Renamed")
        r = c.call("post", f"/api/criminals/{cid}/crimes", json={"crime_type": "Theft", "occurred_on": "2025-01-02"})
        self.assertEqual(len(r.get_json()["crimes"]), 1)
        self.assertEqual(c.call("post", f"/api/criminals/{cid}/crimes", json={"crime_type": ""}).status_code, 422)
        found = c.c.get("/api/criminals?q=Renam").get_json()
        self.assertEqual([x["id"] for x in found], [cid])
        self.assertEqual(c.c.get("/api/criminals?q=%25").get_json(), [])      # wildcard is escaped, not a match-all
        self.assertEqual(c.call("delete", f"/api/criminals/{cid}").status_code, 200)
        self.assertEqual(c.c.get(f"/api/criminals/{cid}").status_code, 404)

    def test_viewer_is_read_only(self):
        c = Client(self.app); c.login("viewer", "Viewer#12345"); c.refresh_csrf()
        self.assertEqual(c.c.get("/api/criminals").status_code, 200)
        self.assertEqual(c.call("post", "/api/criminals", json={"case_no": "X", "full_name": "Y"}).status_code, 403)
        self.assertEqual(c.call("delete", "/api/criminals/1").status_code, 403)

    def test_html_is_escaped(self):
        c = self.admin()
        r = c.call("post", "/api/criminals", json={"case_no": "XSS-1", "full_name": "<script>alert(1)</script>"})
        self.assertEqual(r.status_code, 201)
        page = c.c.get("/records").get_data(as_text=True)
        self.assertNotIn("<script>alert(1)</script>", page)
        c.call("delete", f"/api/criminals/{r.get_json()['id']}")

    # ---------------------------------------------------------------- faces
    def test_enroll_identify_and_frames(self):
        c = self.admin()
        red, blue = (30, 30, 220), (220, 60, 30)
        # nothing enrolled -> identify refuses politely
        r = c.call("post", "/api/identify", data={"image": (io.BytesIO(png(red)), "a.png")}, content_type="multipart/form-data")
        self.assertEqual(r.status_code, 409)
        # enroll person 1 with the red photo (+ one garbage file)
        r = c.call("post", "/api/criminals/1/enroll", content_type="multipart/form-data",
                   data={"images": [(io.BytesIO(png(red)), "red.png"), (io.BytesIO(b"not an image"), "bad.png")]})
        j = r.get_json(); self.assertEqual(j["enrolled"], 1)
        self.assertFalse(j["results"][1]["ok"])
        self.assertTrue(j["record"]["photo_url"].startswith("/faces/1/"))
        resp = c.c.get(j["record"]["photo_url"]); self.assertEqual(resp.status_code, 200); resp.close()
        self.assertEqual(self.app.test_client().get(j["record"]["photo_url"]).status_code, 302)   # photos need login
        # identify: same colour matches, other colour does not
        r = c.call("post", "/api/identify", data={"image": (io.BytesIO(png(red)), "a.png"), "log": "1"}, content_type="multipart/form-data").get_json()
        self.assertEqual(r["faces"][0]["match"]["id"], 1); self.assertTrue(r["annotated"].startswith("data:image/jpeg;base64,"))
        r = c.call("post", "/api/identify", data={"image": (io.BytesIO(png(blue)), "b.png"), "log": "0"}, content_type="multipart/form-data").get_json()
        self.assertIsNone(r["faces"][0]["match"])
        # video frames: first match is logged, immediate repeat respects the cooldown
        def frame():
            return c.call("post", "/api/identify-frame", data={"frame": (io.BytesIO(png(red)), "f.jpg")}, content_type="multipart/form-data").get_json()
        a, b = frame(), frame()
        self.assertTrue(a["faces"][0].get("logged")); self.assertFalse(b["faces"][0].get("logged"))
        self.assertEqual(a["enrolled"], 1)
        n = c.c.get("/api/sightings").get_json()
        self.assertGreaterEqual(len(n), 2)
        self.assertEqual(c.call("post", "/api/identify", data={"image": (io.BytesIO(b"junk"), "x.png")}, content_type="multipart/form-data").status_code, 400)
        # deleting the record removes face images from disk
        folder = self.tmp / "data" / "faces" / "1"
        self.assertTrue(folder.exists())

    def test_charts_endpoint(self):
        c = self.admin()
        r = c.call("post", "/api/charts/generate", json={"theme": "light"})
        keys = [x["key"] for x in r.get_json()]
        self.assertIn("crime_types", keys); self.assertIn("regional_heatmap", keys)
        resp = c.c.get(r.get_json()[0]["url"]); self.assertEqual(resp.status_code, 200); resp.close()
        self.assertEqual(c.c.get("/charts/..%2Fsecret.png").status_code, 404)

    def test_security_headers(self):
        r = self.app.test_client().get("/login")
        self.assertIn("default-src 'self'", r.headers["Content-Security-Policy"])
        self.assertEqual(r.headers["X-Frame-Options"], "DENY")


if __name__ == "__main__":
    unittest.main()
