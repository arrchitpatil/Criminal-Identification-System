#!/usr/bin/env python
"""Command line interface used by the C# application (and usable on its own).
Machine-readable results are printed to stdout as JSON (one object per line); diagnostics go to stderr.

  python face_cli.py health
  python face_cli.py init-db [--seed]
  python face_cli.py create-user --username admin --role admin
  python face_cli.py enroll --id 3 --image a.jpg --image b.jpg
  python face_cli.py enroll-camera --id 3 --count 5
  python face_cli.py identify --image suspect.jpg --annotate out.jpg
  python face_cli.py live --source 0
  python face_cli.py charts --theme dark
  python face_cli.py import-stats
"""
import argparse, datetime as dt, getpass, json, shutil, sys, time

import config
import db as dbmod
from security import hash_password


def out(obj):
    sys.stdout.write(json.dumps(obj, default=str, ensure_ascii=False) + "\n")
    sys.stdout.flush()


def fail(msg, code=1):
    out({"ok": False, "error": str(msg)})
    sys.exit(code)


def _engine(cfg):
    from face_engine import FaceEngine
    f = cfg["face"]
    return FaceEngine(upsample=int(f["upsample"]), min_face_px=int(f["min_face_px"]))


def _index(db, cfg):
    from face_engine import FaceIndex
    enc, ids = db.load_encodings()
    return FaceIndex(enc, ids, float(cfg["face"]["threshold"]))


def _person(db, cid, cache):
    if cid not in cache:
        cache[cid] = db.get_criminal(cid)
    return cache[cid]


# ------------------------------------------------------------------------------------ commands
def cmd_health(a, cfg):
    res = {"ok": True, "python": sys.version.split()[0], "checks": {}}
    try:
        db = dbmod.Database(cfg)
        res["checks"]["database"] = {"ok": True, "backend": db.backend,
                                     "criminals": db.query("SELECT COUNT(*) AS n FROM criminals")[0]["n"],
                                     "face_encodings": db.query("SELECT COUNT(*) AS n FROM face_encodings")[0]["n"]}
        db.close()
    except Exception as e:
        res["checks"]["database"] = {"ok": False, "error": str(e)}
    try:
        import dlib  # noqa
        res["checks"]["dlib"] = {"ok": True, "version": dlib.__version__}
    except Exception as e:
        res["checks"]["dlib"] = {"ok": False, "error": "dlib not installed"}
    import face_engine
    miss = [m for m in (face_engine.SHAPE_MODEL, face_engine.REC_MODEL) if not (config.MODELS_DIR / m).exists()]
    res["checks"]["models"] = {"ok": not miss, "missing": miss}
    try:
        import cv2
        res["checks"]["opencv"] = {"ok": True, "version": cv2.__version__}
    except Exception:
        res["checks"]["opencv"] = {"ok": False}
    res["ok"] = all(c["ok"] for c in res["checks"].values())
    out(res)


def cmd_init_db(a, cfg):
    db = dbmod.Database(cfg)
    db.init_schema()
    n_stats = db.import_district_stats(config.DATA_DIR / "crime_stats_maharashtra.csv")
    added = 0
    if a.seed:
        from seed import seed
        added = seed(db)
    out({"ok": True, "district_stats_rows": n_stats, "demo_records_added": added})


def cmd_create_user(a, cfg):
    pw = a.password or getpass.getpass(f"Password for '{a.username}': ")
    if len(pw) < 8:
        fail("Password must be at least 8 characters")
    db = dbmod.Database(cfg)
    if db.query("SELECT id FROM users WHERE username=%s", (a.username,)):
        db.execute("UPDATE users SET password_hash=%s, role=%s WHERE username=%s", (hash_password(pw), a.role, a.username))
        out({"ok": True, "updated": a.username})
    else:
        db.execute("INSERT INTO users(username,password_hash,role) VALUES (%s,%s,%s)", (a.username, hash_password(pw), a.role))
        out({"ok": True, "created": a.username})


def _store_enrollment(db, cid, img, vec, n_existing):
    from face_engine import write_image
    d = config.FACES_DIR / str(cid)
    d.mkdir(parents=True, exist_ok=True)
    path = d / f"{int(time.time())}_{n_existing}.jpg"
    write_image(path, img)
    rel = path.relative_to(config.ROOT).as_posix()
    db.add_encoding(cid, vec, rel)
    return rel


def cmd_enroll(a, cfg):
    from face_engine import read_image
    db = dbmod.Database(cfg)
    person = db.get_criminal(a.id)
    if not person:
        fail(f"No criminal record with id {a.id}")
    eng = _engine(cfg)
    results, ok_n = [], 0
    for p in a.image:
        try:
            img = read_image(p)
            faces = eng.detect_and_encode(img)
            if len(faces) != 1:
                results.append({"image": p, "ok": False, "error": f"expected exactly 1 face, found {len(faces)}"})
                continue
            rel = _store_enrollment(db, a.id, img, faces[0].vec, ok_n)
            if not person.get("photo_path"):
                db.execute("UPDATE criminals SET photo_path=%s WHERE id=%s", (rel, a.id))
                person["photo_path"] = rel
            ok_n += 1
            results.append({"image": p, "ok": True, "stored": rel})
        except Exception as e:
            results.append({"image": p, "ok": False, "error": str(e)})
    out({"ok": ok_n > 0, "enrolled": ok_n, "results": results})


def cmd_enroll_camera(a, cfg):
    import cv2
    db = dbmod.Database(cfg)
    person = db.get_criminal(a.id)
    if not person:
        fail(f"No criminal record with id {a.id}")
    eng = _engine(cfg)
    cap = cv2.VideoCapture(int(a.source) if str(a.source).isdigit() else a.source)
    if not cap.isOpened():
        fail("Cannot open camera")
    taken, last = 0, 0.0
    while taken < a.count:
        ok, frame = cap.read()
        if not ok:
            break
        view = frame.copy()
        faces = eng.detect_and_encode(frame)
        for f in faces:
            cv2.rectangle(view, f.box[:2], f.box[2:], (60, 200, 120) if len(faces) == 1 else (60, 60, 230), 2)
        cv2.putText(view, f"Captured {taken}/{a.count}  -  look at the camera (ESC to stop)", (12, 28),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2, cv2.LINE_AA)
        cv2.imshow("Enroll face", view)
        if len(faces) == 1 and time.time() - last > 1.0:      # auto-capture one good frame per second
            rel = _store_enrollment(db, a.id, frame, faces[0].vec, taken)
            if not person.get("photo_path"):
                db.execute("UPDATE criminals SET photo_path=%s WHERE id=%s", (rel, a.id))
                person["photo_path"] = rel
            taken += 1
            last = time.time()
        if cv2.waitKey(1) & 0xFF == 27:
            break
    cap.release()
    cv2.destroyAllWindows()
    out({"ok": taken > 0, "enrolled": taken})


def cmd_identify(a, cfg):
    from face_engine import read_image, write_image, annotate
    db = dbmod.Database(cfg)
    img = read_image(a.image)
    eng, idx, cache = _engine(cfg), _index(db, cfg), {}
    if len(idx) == 0:
        fail("No enrolled faces yet - enroll at least one photo first")
    faces, res = eng.detect_and_encode(img), []
    for f in faces:
        cid, dist, sim = idx.match(f.vec)
        p = _person(db, cid, cache) if cid else None
        res.append({"box": list(map(int, f.box)), "distance": round(dist, 4), "similarity": round(sim, 1),
                    "match": None if not p else {"id": p["id"], "case_no": p["case_no"], "name": p["full_name"],
                                                 "status": p["status"], "risk": p["risk_level"], "city": p["city"]}})
        color = (60, 60, 230) if p else (150, 150, 150)
        annotate(img, f.box, f"{p['full_name']}  {sim:.0f}%" if p else "Unknown", color)
        if p and a.log:
            db.log_sighting(cid, f"image:{a.image}", dist, sim)
    ann = None
    if a.annotate:
        write_image(a.annotate, img)
        ann = a.annotate
    out({"ok": True, "faces_found": len(faces), "results": res, "annotated": ann})


def cmd_live(a, cfg):
    import cv2
    from face_engine import annotate, write_image
    db = dbmod.Database(cfg)
    eng, idx, cache = _engine(cfg), _index(db, cfg), {}
    f = cfg["face"]
    skip, scale, cool = int(f["frame_skip"]), float(f["scale"]), float(f["log_cooldown_seconds"])
    src = int(a.source) if str(a.source).isdigit() else a.source
    cap = cv2.VideoCapture(src)
    if not cap.isOpened():
        fail("Cannot open video source")
    config.SNAP_DIR.mkdir(parents=True, exist_ok=True)
    out({"event": "started", "source": str(src), "enrolled_faces": len(idx)})
    last_log, results, i = {}, [], 0
    while True:
        ok, frame = cap.read()
        if not ok:
            break
        if i % max(skip, 1) == 0:
            small = cv2.resize(frame, (0, 0), fx=scale, fy=scale) if scale != 1 else frame
            results = []
            for fc in eng.detect_and_encode(small):
                cid, dist, sim = idx.match(fc.vec)
                box = [v / scale for v in fc.box]
                p = _person(db, cid, cache) if cid else None
                results.append((box, p, sim))
                if p and time.time() - last_log.get(cid, 0) > cool:
                    last_log[cid] = time.time()
                    snap = config.SNAP_DIR / f"{dt.datetime.now():%Y%m%d_%H%M%S}_{cid}.jpg"
                    write_image(snap, frame)
                    db.log_sighting(cid, f"camera:{src}", dist, sim, snap.relative_to(config.ROOT).as_posix())
                    out({"event": "match", "criminal_id": cid, "name": p["full_name"], "case_no": p["case_no"],
                         "status": p["status"], "risk": p["risk_level"], "similarity": round(sim, 1),
                         "distance": round(dist, 4), "time": dt.datetime.now().isoformat(timespec="seconds"),
                         "snapshot": str(snap)})
        if not a.no_window:
            view = frame.copy()
            for box, p, sim in results:
                annotate(view, box, f"{p['full_name']}  {sim:.0f}%" if p else "Unknown", (60, 60, 230) if p else (150, 150, 150))
            cv2.imshow("Live identification  (ESC / Q to quit)", view)
            k = cv2.waitKey(1) & 0xFF
            if k in (27, ord("q")):
                break
        i += 1
        if a.max_frames and i >= a.max_frames:
            break
    cap.release()
    cv2.destroyAllWindows()
    out({"event": "stopped"})


def cmd_charts(a, cfg):
    import charts
    try:
        db = dbmod.Database(cfg)
        files = charts.generate_all(db, a.out, a.theme, a.interactive)
        src = "database"
    except Exception as e:
        sys.stderr.write(f"[charts] database unavailable ({e}); using bundled CSV for district charts\n")
        files = charts.generate_all(None, a.out, a.theme, a.interactive)
        src = "csv-fallback"
    out({"ok": True, "source": src, "files": files})


def cmd_import_stats(a, cfg):
    db = dbmod.Database(cfg)
    out({"ok": True, "rows": db.import_district_stats(a.csv or config.DATA_DIR / "crime_stats_maharashtra.csv")})


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--config", help="path to config.ini")
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("health").set_defaults(fn=cmd_health)
    p = sub.add_parser("init-db"); p.add_argument("--seed", action="store_true"); p.set_defaults(fn=cmd_init_db)
    p = sub.add_parser("create-user"); p.add_argument("--username", required=True)
    p.add_argument("--role", default="officer", choices=["admin", "officer", "viewer"]); p.add_argument("--password")
    p.set_defaults(fn=cmd_create_user)
    p = sub.add_parser("enroll"); p.add_argument("--id", type=int, required=True)
    p.add_argument("--image", action="append", required=True); p.set_defaults(fn=cmd_enroll)
    p = sub.add_parser("enroll-camera"); p.add_argument("--id", type=int, required=True)
    p.add_argument("--count", type=int, default=5); p.add_argument("--source", default="0"); p.set_defaults(fn=cmd_enroll_camera)
    p = sub.add_parser("identify"); p.add_argument("--image", required=True); p.add_argument("--annotate")
    p.add_argument("--log", action="store_true", help="store matches in the sightings table"); p.set_defaults(fn=cmd_identify)
    p = sub.add_parser("live"); p.add_argument("--source", default="0", help="camera index, video file or RTSP url")
    p.add_argument("--no-window", action="store_true"); p.add_argument("--max-frames", type=int, default=0)
    p.set_defaults(fn=cmd_live)
    p = sub.add_parser("charts"); p.add_argument("--out", default=str(config.CHARTS_DIR)); p.add_argument("--interactive", action="store_true")
    p.add_argument("--theme", default="dark", choices=["dark", "light"]); p.set_defaults(fn=cmd_charts)
    p = sub.add_parser("import-stats"); p.add_argument("--csv"); p.set_defaults(fn=cmd_import_stats)
    a = ap.parse_args(argv)
    cfg = config.load(a.config)
    try:
        a.fn(a, cfg)
    except SystemExit:
        raise
    except Exception as e:
        fail(e)


if __name__ == "__main__":
    main()
