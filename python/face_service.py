"""Face operations shared by the web UI: identify an image / video frame, enroll photos, log sightings.
The recognition engine is created lazily so the rest of the app works even before dlib is installed."""
import datetime as dt
import threading
import time

import numpy as np

import config
from face_engine import FaceIndex, annotate, decode_image, encode_jpeg, fit_max_side

try:
    import cv2
except ImportError:  # pragma: no cover
    cv2 = None


class EngineUnavailable(RuntimeError):
    pass


class FaceService:
    def __init__(self, cfg, engine=None):
        self.cfg = cfg
        self._engine = engine
        self._lock = threading.Lock()          # dlib objects are not thread-safe
        self._index = None
        self._stamp = None
        self._last_log = {}
        self.threshold = float(cfg["face"]["threshold"])
        self.cooldown = float(cfg["face"]["log_cooldown_seconds"])

    # -------------------------------------------------------------------- engine / index
    @property
    def engine(self):
        if self._engine is None:
            from face_engine import FaceEngine
            try:
                self._engine = FaceEngine(upsample=int(self.cfg["face"]["upsample"]),
                                          min_face_px=int(self.cfg["face"]["min_face_px"]))
            except RuntimeError as e:
                raise EngineUnavailable(str(e)) from e
        return self._engine

    def _get_index(self, db):
        row = db.query("SELECT COUNT(*) AS c, COALESCE(MAX(id), 0) AS m FROM face_encodings")[0]
        stamp = (int(row["c"]), int(row["m"]))
        if self._index is None or stamp != self._stamp:
            enc, ids = db.load_encodings()
            self._index = FaceIndex(enc, ids, self.threshold)
            self._stamp = stamp
        return self._index

    def enrolled_count(self, db):
        return len(self._get_index(db))

    # -------------------------------------------------------------------- identify
    def analyse(self, db, img, source=None, use_cooldown=False, snapshot_dir=None):
        """Detects + matches every face. Logs matches as sightings when `source` is given.
        Returns {"width","height","faces":[{box,similarity,distance,match}]} (boxes in image pixels)."""
        h, w = img.shape[:2]
        with self._lock:
            faces = self.engine.detect_and_encode(img)
            idx = self._get_index(db)
        people, out = {}, []
        for f in faces:
            cid, dist, sim = idx.match(f.vec) if len(idx) else (None, float("inf"), 0.0)
            match = None
            if cid is not None:
                if cid not in people:
                    people[cid] = db.get_criminal(cid)
                p = people[cid]
                if p:
                    match = {"id": p["id"], "case_no": p["case_no"], "name": p["full_name"], "status": p["status"],
                             "risk": p["risk_level"], "city": p["city"]}
            out.append({"box": [int(v) for v in f.box], "similarity": round(sim, 1),
                        "distance": None if dist == float("inf") else round(dist, 4), "match": match})
            if match and source and self._may_log(cid, use_cooldown):
                snap = None
                if snapshot_dir is not None:
                    snap = self._save_snapshot(snapshot_dir, img, f.box, cid)
                db.log_sighting(cid, source, dist, sim, snap)
                out[-1]["logged"] = True
        return {"width": w, "height": h, "faces": out}

    def _may_log(self, cid, use_cooldown):
        if not use_cooldown:
            return True
        now = time.monotonic()
        if now - self._last_log.get(cid, -1e9) < self.cooldown:
            return False
        self._last_log[cid] = now
        return True

    @staticmethod
    def _save_snapshot(folder, img, box, cid):
        folder.mkdir(parents=True, exist_ok=True)
        view = img.copy()
        annotate(view, box, "match", (60, 60, 230))
        path = folder / f"{dt.datetime.now():%Y%m%d_%H%M%S}_{cid}.jpg"
        path.write_bytes(encode_jpeg(view))
        return path.relative_to(config.ROOT).as_posix()

    def annotated_jpeg(self, img, result):
        view = img.copy()
        for f in result["faces"]:
            m = f["match"]
            label = f"{m['name']}  {f['similarity']:.0f}%" if m else "Unknown"
            annotate(view, f["box"], label, (60, 60, 230) if m else (150, 150, 150))
        return encode_jpeg(view)

    # -------------------------------------------------------------------- enroll
    def enroll(self, db, cid, images):
        """images: list of (filename, bytes). Each must contain exactly one face. Returns per-file results."""
        person = db.get_criminal(cid)
        out, stored = [], 0
        for name, data in images:
            try:
                img = decode_image(data)
                with self._lock:
                    faces = self.engine.detect_and_encode(img)
                if len(faces) != 1:
                    out.append({"image": name, "ok": False, "error": f"expected exactly 1 face, found {len(faces)}"})
                    continue
                folder = config.FACES_DIR / str(cid)
                folder.mkdir(parents=True, exist_ok=True)
                path = folder / f"{int(time.time() * 1000)}_{stored}.jpg"
                path.write_bytes(encode_jpeg(img))            # re-encoded: strips metadata / odd formats
                rel = path.relative_to(config.ROOT).as_posix()
                db.add_encoding(cid, faces[0].vec, rel)
                if not person.get("photo_path"):
                    db.execute("UPDATE criminals SET photo_path=%s WHERE id=%s", (rel, cid))
                    person["photo_path"] = rel
                stored += 1
                out.append({"image": name, "ok": True})
            except EngineUnavailable:
                raise
            except ValueError as e:
                out.append({"image": name, "ok": False, "error": str(e)})
        return {"enrolled": stored, "results": out}
