"""Browser-based interface (Flask). Runs identically on macOS, Windows and Linux; open it in any browser.
Binds to 127.0.0.1 by default. Login required, CSRF-protected, parameterised SQL, validated uploads."""
import base64
import datetime as dt
import hmac
import os
import re
import secrets
import threading
import time
from decimal import Decimal
from pathlib import Path

from flask import Flask, abort, g, jsonify, redirect, render_template, request, send_from_directory, session, url_for

import charts
import config
import db as dbmod
from face_service import EngineUnavailable, FaceService
from security import verify_password

GENDERS = ("Male", "Female", "Other")
STATUSES = ("Wanted", "In Custody", "Released", "Under Investigation")
RISKS = ("Low", "Medium", "High")
CHART_ORDER = [("crime_types", "Crime type distribution"), ("type_share", "Share of crime types"),
               ("top_districts", "Top districts"), ("regional_heatmap", "Regional heat-map"),
               ("geo_spread", "Geographic spread"), ("records_overview", "Criminal records overview"),
               ("record_offences", "Offences in records"), ("monthly_trend", "Monthly trend")]
MAX_IMAGE_BYTES = 12 * 1024 * 1024
NAME_RE = re.compile(r"^[A-Za-z0-9_.-]{1,120}$")


def _now():
    return dt.datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def ser(row):
    """Make a DB row JSON friendly."""
    out = {}
    for k, v in row.items():
        if isinstance(v, (dt.datetime, dt.date)):
            v = v.isoformat(sep=" ") if isinstance(v, dt.datetime) else v.isoformat()
        elif isinstance(v, Decimal):
            v = float(v)
        elif isinstance(v, (bytes, bytearray)):
            continue
        out[k] = v
    return out


def photo_url(path):
    if not path:
        return None
    parts = Path(path).as_posix().split("/")
    if len(parts) == 4 and parts[0] == "data" and parts[1] == "faces":
        return f"/faces/{parts[2]}/{parts[3]}"
    return None


def _secret_key(cfg):
    if cfg["web"].get("secret_key"):
        return cfg["web"]["secret_key"]
    p = config.DATA_DIR / ".secret_key"
    if not p.exists():
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(secrets.token_hex(32))
        try:
            os.chmod(p, 0o600)
        except OSError:
            pass
    return p.read_text().strip()


def create_app(cfg=None, service=None):
    cfg = cfg or config.load()
    here = Path(__file__).resolve().parent
    app = Flask(__name__, template_folder=str(here / "templates"), static_folder=str(here / "static"))
    app.config.update(
        SECRET_KEY=_secret_key(cfg),
        SESSION_COOKIE_HTTPONLY=True, SESSION_COOKIE_SAMESITE="Lax",
        PERMANENT_SESSION_LIFETIME=dt.timedelta(hours=8),
        MAX_CONTENT_LENGTH=int(cfg["web"].get("max_upload_mb", "40")) * 1024 * 1024,
        JSON_SORT_KEYS=False,
    )
    face = service or FaceService(cfg)
    app.extensions["face_service"] = face
    chart_lock = threading.Lock()
    fails = {}          # ip -> (count, locked_until)

    # ------------------------------------------------------------------ db per request
    def get_db():
        if "db" not in g:
            g.db = dbmod.Database(cfg)
        return g.db

    @app.teardown_appcontext
    def close_db(_exc):
        d = g.pop("db", None)
        if d is not None:
            d.close()

    # ------------------------------------------------------------------ security plumbing
    @app.before_request
    def _csrf():
        if "csrf" not in session:
            session["csrf"] = secrets.token_hex(16)
        if request.method in ("POST", "PUT", "PATCH", "DELETE"):
            sent = request.headers.get("X-CSRF-Token") or request.form.get("csrf") or ""
            if not hmac.compare_digest(sent, session["csrf"]):
                return jsonify(error="Invalid or missing CSRF token. Reload the page."), 400

    @app.after_request
    def _headers(resp):
        resp.headers["X-Content-Type-Options"] = "nosniff"
        resp.headers["X-Frame-Options"] = "DENY"
        resp.headers["Referrer-Policy"] = "no-referrer"
        resp.headers["Permissions-Policy"] = "camera=(self), microphone=()"
        resp.headers["Content-Security-Policy"] = ("default-src 'self'; img-src 'self' data: blob:; media-src 'self' blob:; "
                                                   "style-src 'self' 'unsafe-inline'; script-src 'self'; frame-ancestors 'none'")
        if request.path.startswith("/api/"):
            resp.headers["Cache-Control"] = "no-store"
        return resp

    def user():
        return session.get("user")

    def login_required(f):
        from functools import wraps

        @wraps(f)
        def wrapper(*a, **kw):
            if not user():
                if request.path.startswith("/api/"):
                    return jsonify(error="Not signed in"), 401
                return redirect(url_for("login", next=request.path))
            return f(*a, **kw)
        return wrapper

    def editor_required(f):
        from functools import wraps

        @wraps(f)
        @login_required
        def wrapper(*a, **kw):
            if user()["role"] not in ("admin", "officer"):
                return jsonify(error="Your role is read-only"), 403
            return f(*a, **kw)
        return wrapper

    @app.errorhandler(EngineUnavailable)
    def _engine_missing(e):
        return jsonify(error=str(e), code="engine_unavailable"), 503

    @app.errorhandler(413)
    def _too_big(_e):
        return jsonify(error="Upload too large"), 413

    # ------------------------------------------------------------------ auth + pages
    @app.route("/login", methods=["GET", "POST"])
    def login():
        err = None
        if request.method == "POST":
            ip = request.remote_addr or "?"
            count, until = fails.get(ip, (0, 0))
            username, password = request.form.get("username", "").strip(), request.form.get("password", "")
            if time.time() < until:
                err = f"Too many attempts. Try again in {int(until - time.time()) + 1} s."
            else:
                row = (get_db().query("SELECT id, username, password_hash, role, is_active FROM users WHERE username=%s",
                                      (username,)) or [None])[0]
                ok = bool(row) and int(row["is_active"]) == 1 and verify_password(password, row["password_hash"])
                if not row:
                    verify_password("x", "pbkdf2$200000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")
                if ok:
                    fails.pop(ip, None)
                    csrf = secrets.token_hex(16)
                    session.clear()
                    session.update(user={"id": row["id"], "username": row["username"], "role": row["role"]}, csrf=csrf)
                    session.permanent = True
                    get_db().execute("UPDATE users SET last_login=%s WHERE id=%s", (_now(), row["id"]))
                    get_db().audit(row["username"], "login", "web")
                    nxt = request.args.get("next", "")
                    return redirect(nxt if nxt.startswith("/") and not nxt.startswith("//") else url_for("dashboard"))
                count += 1
                fails[ip] = (0, time.time() + 30) if count >= 5 else (count, 0)
                get_db().audit(username[:50] or "?", "login_failed", "web")
                err = "Too many failed attempts. Locked for 30 seconds." if count >= 5 else "Invalid username or password."
        return render_template("login.html", error=err, csrf=session["csrf"])

    @app.post("/logout")
    def logout():
        if user():
            get_db().audit(user()["username"], "logout", "web")
        session.clear()
        return redirect(url_for("login"))

    def page(name, title, subtitle):
        return render_template(f"{name}.html", page=name, title=title, subtitle=subtitle, csrf=session["csrf"],
                               me=user(), can_edit=user()["role"] in ("admin", "officer"),
                               statuses=STATUSES, genders=GENDERS, risks=RISKS)

    @app.get("/")
    @login_required
    def dashboard():
        return page("dashboard", "Dashboard", f"Welcome, {user()['username']}. Here is the current picture.")

    @app.get("/records")
    @login_required
    def records():
        return page("records", "Criminal records", "Search, create and maintain records. Enroll face photos to enable identification.")

    @app.get("/identify")
    @login_required
    def identify():
        return page("identify", "Identify face", "Match a photo or your live camera against enrolled faces.")

    @app.get("/analytics")
    @login_required
    def analytics():
        return page("analytics", "Crime analytics", "Matplotlib charts: crime types, regional patterns and records overview.")

    # ------------------------------------------------------------------ files
    @app.get("/assets/<path:p>")
    def assets(p):
        return send_from_directory(config.ROOT / "assets", p)

    @app.get("/faces/<int:cid>/<name>")
    @login_required
    def faces(cid, name):
        if not NAME_RE.match(name):
            abort(404)
        return send_from_directory(config.FACES_DIR / str(cid), name)

    @app.get("/charts/<name>")
    @login_required
    def chart_file(name):
        if not re.match(r"^[a-z_]+\.png$", name):
            abort(404)
        return send_from_directory(config.CHARTS_DIR, name)

    # ------------------------------------------------------------------ dashboard / lists
    @app.get("/api/dashboard")
    @login_required
    def api_dashboard():
        d = get_db()
        cnt = lambda sql, p=(): int(d.query(sql, p)[0]["n"])
        week = (dt.datetime.now() - dt.timedelta(days=7)).strftime("%Y-%m-%d %H:%M:%S")
        recent = d.query("SELECT s.seen_at, s.similarity, s.source, c.full_name, c.case_no FROM sightings s "
                         "LEFT JOIN criminals c ON c.id = s.criminal_id ORDER BY s.id DESC LIMIT 8")
        latest = d.query("SELECT id, case_no, full_name, city, status FROM criminals ORDER BY id DESC LIMIT 8")
        return jsonify(
            total=cnt("SELECT COUNT(*) AS n FROM criminals"),
            wanted=cnt("SELECT COUNT(*) AS n FROM criminals WHERE status='Wanted'"),
            custody=cnt("SELECT COUNT(*) AS n FROM criminals WHERE status='In Custody'"),
            faces=cnt("SELECT COUNT(DISTINCT criminal_id) AS n FROM face_encodings"),
            sightings7=cnt("SELECT COUNT(*) AS n FROM sightings WHERE seen_at >= %s", (week,)),
            recent=[ser(r) for r in recent], latest=[ser(r) for r in latest])

    @app.get("/api/criminals")
    @login_required
    def api_list():
        q = request.args.get("q", "").strip()[:100]
        status = request.args.get("status", "")
        if status and status not in STATUSES:
            status = ""
        like = "%" + q.replace("!", "!!").replace("%", "!%").replace("_", "!_") + "%"
        rows = get_db().query(
            "SELECT c.*, (SELECT COUNT(*) FROM face_encodings f WHERE f.criminal_id=c.id) AS enc_count FROM criminals c "
            "WHERE (%s='' OR c.full_name LIKE %s ESCAPE '!' OR c.case_no LIKE %s ESCAPE '!' OR c.alias LIKE %s ESCAPE '!' "
            "OR c.city LIKE %s ESCAPE '!') AND (%s='' OR c.status=%s) ORDER BY c.updated_at DESC, c.id DESC LIMIT 500",
            (q, like, like, like, like, status, status))
        out = []
        for r in rows:
            r = ser(r)
            r["photo_url"] = photo_url(r.get("photo_path"))
            out.append(r)
        return jsonify(out)

    def get_one(cid):
        d = get_db()
        rows = d.query("SELECT c.*, (SELECT COUNT(*) FROM face_encodings f WHERE f.criminal_id=c.id) AS enc_count "
                       "FROM criminals c WHERE c.id=%s", (cid,))
        if not rows:
            return None
        r = ser(rows[0])
        r["photo_url"] = photo_url(r.get("photo_path"))
        r["crimes"] = [ser(x) for x in d.query(
            "SELECT id, fir_no, crime_type, description, city, state, occurred_on FROM crimes "
            "WHERE criminal_id=%s ORDER BY occurred_on DESC, id DESC", (cid,))]
        return r

    @app.get("/api/criminals/<int:cid>")
    @login_required
    def api_get(cid):
        r = get_one(cid)
        return (jsonify(r), 200) if r else (jsonify(error="Not found"), 404)

    def clean(p):
        errs, out = {}, {}

        def text(key, maxlen, required=False):
            v = p.get(key)
            v = None if v is None else str(v).strip()
            if required and not v:
                errs[key] = "required"
            elif v and len(v) > maxlen:
                errs[key] = f"max {maxlen} characters"
            out[key] = v or None

        text("case_no", 30, True); text("full_name", 120, True); text("alias", 120)
        text("address", 255); text("city", 80); text("state", 80); text("notes", 5000)
        for key, allowed, default in (("gender", GENDERS, "Male"), ("status", STATUSES, "Under Investigation"), ("risk_level", RISKS, "Low")):
            v = p.get(key) or default
            if v not in allowed:
                errs[key] = "invalid"
            out[key] = v
        dob = p.get("dob") or None
        if dob:
            try:
                if dt.date.fromisoformat(str(dob)) > dt.date.today():
                    errs["dob"] = "in the future"
            except ValueError:
                errs["dob"] = "use YYYY-MM-DD"
        out["dob"] = dob
        h = p.get("height_cm")
        try:
            h = int(h) if h not in (None, "", 0, "0") else None
            if h is not None and not 30 <= h <= 260:
                errs["height_cm"] = "30-260"
        except (TypeError, ValueError):
            errs["height_cm"] = "number"
        out["height_cm"] = h
        return out, errs

    @app.post("/api/criminals")
    @editor_required
    def api_create():
        data, errs = clean(request.get_json(silent=True) or {})
        d = get_db()
        if not errs and d.query("SELECT id FROM criminals WHERE case_no=%s", (data["case_no"],)):
            errs["case_no"] = "already exists"
        if errs:
            return jsonify(error="Please fix the highlighted fields", fields=errs), 422
        cid = d.execute(
            "INSERT INTO criminals(case_no,full_name,alias,gender,dob,height_cm,address,city,state,status,risk_level,notes,created_at,updated_at)"
            " VALUES (%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s)",
            (data["case_no"], data["full_name"], data["alias"], data["gender"], data["dob"], data["height_cm"], data["address"],
             data["city"], data["state"], data["status"], data["risk_level"], data["notes"], _now(), _now()))
        d.audit(user()["username"], "create_record", data["case_no"])
        return jsonify(get_one(cid)), 201

    @app.put("/api/criminals/<int:cid>")
    @editor_required
    def api_update(cid):
        d = get_db()
        if not d.get_criminal(cid):
            return jsonify(error="Not found"), 404
        data, errs = clean(request.get_json(silent=True) or {})
        if not errs and d.query("SELECT id FROM criminals WHERE case_no=%s AND id<>%s", (data["case_no"], cid)):
            errs["case_no"] = "already exists"
        if errs:
            return jsonify(error="Please fix the highlighted fields", fields=errs), 422
        d.execute("UPDATE criminals SET case_no=%s, full_name=%s, alias=%s, gender=%s, dob=%s, height_cm=%s, address=%s, city=%s, "
                  "state=%s, status=%s, risk_level=%s, notes=%s, updated_at=%s WHERE id=%s",
                  (data["case_no"], data["full_name"], data["alias"], data["gender"], data["dob"], data["height_cm"], data["address"],
                   data["city"], data["state"], data["status"], data["risk_level"], data["notes"], _now(), cid))
        d.audit(user()["username"], "update_record", data["case_no"])
        return jsonify(get_one(cid))

    @app.delete("/api/criminals/<int:cid>")
    @editor_required
    def api_delete(cid):
        d = get_db()
        p = d.get_criminal(cid)
        if not p:
            return jsonify(error="Not found"), 404
        d.execute("DELETE FROM face_encodings WHERE criminal_id=%s", (cid,))
        d.execute("DELETE FROM crimes WHERE criminal_id=%s", (cid,))
        d.execute("UPDATE sightings SET criminal_id=NULL WHERE criminal_id=%s", (cid,))
        d.execute("DELETE FROM criminals WHERE id=%s", (cid,))
        import shutil
        shutil.rmtree(config.FACES_DIR / str(cid), ignore_errors=True)         # remove stored biometric images too
        d.audit(user()["username"], "delete_record", p["case_no"])
        return jsonify(ok=True)

    # ------------------------------------------------------------------ offences
    @app.post("/api/criminals/<int:cid>/crimes")
    @editor_required
    def api_add_crime(cid):
        d = get_db()
        p = d.get_criminal(cid)
        if not p:
            return jsonify(error="Not found"), 404
        j = request.get_json(silent=True) or {}
        ctype = str(j.get("crime_type") or "").strip()
        if not ctype or len(ctype) > 80:
            return jsonify(error="Crime type is required (max 80 characters)", fields={"crime_type": "required"}), 422
        when = j.get("occurred_on") or None
        if when:
            try:
                dt.date.fromisoformat(str(when))
            except ValueError:
                return jsonify(error="Date must be YYYY-MM-DD", fields={"occurred_on": "invalid"}), 422

        def t(k, n):
            v = str(j.get(k) or "").strip()
            return v[:n] or None
        d.execute("INSERT INTO crimes(criminal_id,fir_no,crime_type,description,city,state,occurred_on) VALUES (%s,%s,%s,%s,%s,%s,%s)",
                  (cid, t("fir_no", 40), ctype, t("description", 2000), t("city", 80), t("state", 80), when))
        d.audit(user()["username"], "add_offence", p["case_no"])
        return jsonify(get_one(cid)), 201

    @app.delete("/api/crimes/<int:crime_id>")
    @editor_required
    def api_del_crime(crime_id):
        get_db().execute("DELETE FROM crimes WHERE id=%s", (crime_id,))
        get_db().audit(user()["username"], "remove_offence", str(crime_id))
        return jsonify(ok=True)

    @app.get("/api/crime-types")
    @login_required
    def api_types():
        rows = get_db().query("SELECT crime_type FROM (SELECT crime_type FROM district_crime_stats UNION SELECT crime_type FROM crimes) t ORDER BY crime_type")
        return jsonify([r["crime_type"] for r in rows])

    # ------------------------------------------------------------------ face operations
    def read_uploads(field, limit):
        files = request.files.getlist(field)
        if not files:
            raise ValueError("No image uploaded")
        if len(files) > limit:
            raise ValueError(f"At most {limit} images at a time")
        out = []
        for f in files:
            data = f.read(MAX_IMAGE_BYTES + 1)
            if len(data) > MAX_IMAGE_BYTES:
                raise ValueError(f"{f.filename or 'image'} is larger than 12 MB")
            out.append((os.path.basename(f.filename or "image"), data))
        return out

    @app.post("/api/criminals/<int:cid>/enroll")
    @editor_required
    def api_enroll(cid):
        d = get_db()
        p = d.get_criminal(cid)
        if not p:
            return jsonify(error="Not found"), 404
        try:
            uploads = read_uploads("images", 10)
        except ValueError as e:
            return jsonify(error=str(e)), 400
        res = face.enroll(d, cid, uploads)
        d.audit(user()["username"], "enroll_face", f"{p['case_no']} x{res['enrolled']}")
        res["record"] = get_one(cid)
        return jsonify(res), (200 if res["enrolled"] else 422)

    @app.post("/api/identify")
    @login_required
    def api_identify():
        from face_engine import decode_image
        try:
            (name, data), = read_uploads("image", 1)
            img = decode_image(data)
        except ValueError as e:
            return jsonify(error=str(e)), 400
        d = get_db()
        if face.enrolled_count(d) == 0:
            return jsonify(error="No enrolled faces yet - enroll at least one photo first.", code="no_faces"), 409
        log = request.form.get("log", "1") == "1"
        res = face.analyse(d, img, source=f"image:{name}" if log else None, snapshot_dir=None)
        res["annotated"] = "data:image/jpeg;base64," + base64.b64encode(face.annotated_jpeg(img, res)).decode()
        res["faces_found"] = len(res["faces"])
        if log and any(f["match"] for f in res["faces"]):
            d.audit(user()["username"], "identify_image", name[:100])
        return jsonify(res)

    @app.post("/api/identify-frame")
    @login_required
    def api_identify_frame():
        from face_engine import decode_image
        try:
            (_, data), = read_uploads("frame", 1)
            img = decode_image(data, max_side=960)
        except ValueError as e:
            return jsonify(error=str(e)), 400
        d = get_db()
        res = face.analyse(d, img, source=f"browser:{user()['username']}", use_cooldown=True, snapshot_dir=config.SNAP_DIR)
        res["enrolled"] = face.enrolled_count(d)
        return jsonify(res)

    @app.get("/api/sightings")
    @login_required
    def api_sightings():
        n = max(1, min(int(request.args.get("limit", 20) or 20), 100))
        rows = get_db().query("SELECT s.id, s.seen_at, s.similarity, s.source, c.full_name, c.case_no, c.status FROM sightings s "
                              "LEFT JOIN criminals c ON c.id=s.criminal_id ORDER BY s.id DESC LIMIT %s", (n,))
        return jsonify([ser(r) for r in rows])

    # ------------------------------------------------------------------ charts
    def chart_list():
        out = []
        for key, title in CHART_ORDER:
            p = config.CHARTS_DIR / f"{key}.png"
            if p.exists():
                out.append({"key": key, "title": title, "url": f"/charts/{key}.png?v={int(p.stat().st_mtime)}"})
        return out

    @app.get("/api/charts")
    @login_required
    def api_charts():
        return jsonify(chart_list())

    @app.post("/api/charts/generate")
    @login_required
    def api_charts_generate():
        theme = (request.get_json(silent=True) or {}).get("theme", "dark")
        theme = theme if theme in ("dark", "light") else "dark"
        with chart_lock:
            charts.generate_all(get_db(), config.CHARTS_DIR, theme)
        return jsonify(chart_list())

    return app
