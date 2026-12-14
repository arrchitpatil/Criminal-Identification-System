"""Shared helpers: a fake face engine (no dlib needed) and a ready-to-use app on a temp SQLite database."""
import sys, tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import cv2
import numpy as np

import config
import db as dbmod
import seed
from face_engine import Face
from face_service import FaceService
from security import hash_password
from web.app import create_app


class FakeEngine:
    """One 'face' per image; its descriptor is the mean colour. Same colour = same person."""
    def detect_and_encode(self, bgr):
        if float(bgr.mean()) < 3:
            return []
        h, w = bgr.shape[:2]
        vec = np.tile(bgr.reshape(-1, 3).mean(axis=0) / 255.0, 43)[:128].astype(np.float32)
        return [Face((10, 10, w - 10, h - 10), vec)]


def png(color, size=200):
    img = np.full((size, size, 3), color, np.uint8)
    ok, buf = cv2.imencode(".png", img)
    return buf.tobytes()


def make_env():
    tmp = Path(tempfile.mkdtemp(prefix="cis_test_"))
    config.ROOT, config.FACES_DIR = tmp, tmp / "data" / "faces"
    config.SNAP_DIR, config.CHARTS_DIR = tmp / "snaps", tmp / "charts"
    cfg = config.load()
    cfg["database"].update({"backend": "sqlite", "sqlite_path": str(tmp / "t.sqlite")})
    cfg["web"]["secret_key"] = "test-secret"
    db = dbmod.Database(cfg)
    seed.seed(db)
    db.import_district_stats(Path(__file__).resolve().parents[2] / "data" / "crime_stats_maharashtra.csv")
    db.execute("INSERT INTO users(username,password_hash,role) VALUES (%s,%s,%s)", ("admin", hash_password("Admin#12345"), "admin"))
    db.execute("INSERT INTO users(username,password_hash,role) VALUES (%s,%s,%s)", ("viewer", hash_password("Viewer#12345"), "viewer"))
    db.close()
    app = create_app(cfg, service=FaceService(cfg, engine=FakeEngine()))
    app.testing = True
    return app, cfg, tmp
