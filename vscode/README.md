# Criminal Identification System

Face-recognition based criminal identification with record management and crime analytics.

| Layer | Technology |
|---|---|
| Face detection + recognition (photos **and** live video) | **Python, OpenCV, dlib** (HOG detector, landmarks, ResNet 128-d descriptors) |
| Application interface | **Web app** (Flask, runs on macOS / Windows / Linux, opens in your browser) - plus an optional **C# / .NET WinForms** desktop client for Windows (`app/`) |
| Storage (records, offences, face encodings, sightings, users, audit log) | **MySQL 8** or **SQLite** (zero-setup, for development) |
| Crime visualisations | **Matplotlib** (PNG charts, interactive zoom/pan window from the CLI) |

## Quick start in VS Code (macOS, Windows, Linux)
1. Open this folder in VS Code (`File > Open Folder`). Accept the recommended extensions (Python, Pylance).
2. **macOS first-time tools:** `brew install python cmake` (cmake is needed to build dlib). Windows: install Python 3.10+ (tick *Add to PATH*).
3. Open the terminal (``Ctrl+` ``) and run:
   - macOS / Linux: `./setup.sh`
   - Windows: `setup.bat`

   It creates `.venv`, installs packages, downloads the dlib models (~100 MB, internet needed once), creates a SQLite database with
   14 fictional demo records, and asks you for an admin username and password.
4. Start the app: **Terminal > Run Task > "2. Run web app"** (or `./run.sh`, `run_web.bat`, or press **F5** with *Web app (debug)*).
   It opens **http://127.0.0.1:5050** in your browser. Use that address (not your network IP) so the browser allows camera access.
5. Sign in, then: **Criminal records > select a person > Enroll photos / Enroll by camera**, and try **Identify face > Photo** or **Live camera**.

Setup variants: `./setup.sh --mysql` keeps MySQL settings; `./setup.sh --no-dlib` skips the face engine (records, charts and the rest still work).
On macOS the browser asks for camera permission the first time; if you clicked "Don't allow", re-enable it in the browser's site settings.

### VS Code tasks (Terminal > Run Task)
Setup, Run web app, Run tests, Health check, Live camera (OpenCV window), Generate charts, Create user, Build C# desktop app.
Debug configurations (Run and Debug panel): *Web app (debug)*, *Live camera (OpenCV window)*, *Unit tests*.

## Pages
- **Dashboard** - counts, recent sightings, latest records.
- **Criminal records** - search/filter, add/edit/delete, offences, face enrollment by file upload or browser camera.
- **Identify face** - *Photo*: upload and match (annotated result). *Live camera*: browser webcam (built-in, USB, or iPhone via Continuity Camera);
  frames are sent only to your own computer, boxes + names + similarity are drawn live, matches are logged with a snapshot.
- **Crime analytics** - eight Matplotlib charts (crime types, shares, top districts, district x crime heat-map, geographic spread,
  records by status/city, offences, monthly trend); dark/light theme; save any chart as PNG.
- Roles: `admin` / `officer` can edit, `viewer` is read-only. Logins, record changes and enrollments are written to `audit_log`.

## Command line (same engine, also usable without the browser)
```
python python/face_cli.py health
python python/face_cli.py identify --image suspect.jpg --annotate out.jpg
python python/face_cli.py live --source 0          # OpenCV window, ESC/Q to quit; also video files and RTSP URLs
python python/face_cli.py charts --interactive     # Matplotlib zoom/pan windows
python python/face_cli.py create-user --username alice --role officer
python -m unittest discover -s python/tests
```

## Using MySQL instead of SQLite
1. Run `database/schema.sql` and `database/create_user.sql` (change the password first) in MySQL Workbench or the `mysql` client.
2. In `config.ini` set `backend = mysql` and the host/user/password. 3. `python python/face_cli.py init-db --seed`, then create a user.
(Windows helper: `setup_database.bat`.)

## Optional: C# desktop client (Windows only)
`app/` contains a .NET 8 WinForms client using the same MySQL database and the same Python engine. It cannot run on macOS.
Build with `run_desktop_windows.bat` or the VS Code task *Build C# desktop app*. It requires MySQL (`backend = mysql`).

## Layout
```
python/        face_cli.py, face_engine.py, face_service.py, charts.py, db.py, run_web.py
python/web/    Flask app (app.py, templates/, static/css, static/js)
python/tests/  unit tests (SQLite + a fake face engine, no dlib needed)
app/           optional C# WinForms client      database/  schema.sql, create_user.sql
data/          crime_stats_maharashtra.csv; enrolled photos are stored in data/faces/ at runtime
assets/        generated backgrounds, logo, icon (python/generate_assets.py recreates them)
.vscode/       tasks, launch configs, settings        models/  dlib model files (downloaded by setup)
```

## Matching
Euclidean distance between descriptors; a match needs distance <= `threshold` in `config.ini` (default 0.55; dlib's standard is 0.6,
lower = fewer false matches). Displayed similarity: 100% at distance 0, 50% at the threshold, 0% at twice the threshold.
Several photos per person (angles, lighting) improve accuracy.

## Security notes
Web app binds to `127.0.0.1` only; sessions are HttpOnly cookies; every state-changing request needs a CSRF token; passwords are PBKDF2-SHA256;
all SQL is parameterised; uploads are size-limited, decoded and re-encoded (metadata stripped); a strict Content-Security-Policy is set;
5 failed logins lock sign-in for 30 s. Do not expose it to a network without HTTPS and a production server (e.g. waitress/gunicorn behind a proxy).

## Data notes
- `data/crime_stats_maharashtra.csv`: district-level data from your original project (35 districts x 15 crime types, Maharashtra). Year/source
  were not recorded - cite your real source. Add rows with another `state` for multi-state charts.
- Demo records (`DEMO-xxxx`) are fictional. **No face photos are included**: enroll consenting volunteers, or a licensed research dataset
  (e.g. Labeled Faces in the Wild) for testing. Backgrounds/logo are original generated artwork.

## Responsible use
Face recognition is error-prone (lighting, pose, image quality, uneven accuracy across groups). Treat a match as a *lead* that a human verifies,
never as proof. Only store images you may legally hold, restrict access, and delete biometrics when no longer needed
(deleting a record also deletes its stored face images).

## What was tested
Automated tests (14) cover the database layer, passwords, matching logic, charts, and the whole web API (login, CSRF, lockout, roles,
validation, SQL-wildcard escaping, XSS escaping, enroll/identify/live-frame flows with logging and cooldown, file access control).
The web UI was also driven in headless Chromium (create record, enroll, photo match, live camera loop with a fake camera, charts): no JS errors.
**Not testable in the build environment:** real dlib recognition accuracy, a real webcam, MySQL, and the C# desktop client (never compiled).
