"""Run: python -m unittest discover -s python/tests   (no dlib / MySQL needed - uses SQLite + synthetic embeddings)"""
import os, sys, tempfile, unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import numpy as np

import config, db as dbmod, charts, seed
from face_engine import FaceIndex
from security import hash_password, verify_password


def mem_db():
    cfg = config.load()
    cfg["database"].update({"backend": "sqlite", "sqlite_path": ":memory:"})
    return dbmod.Database(cfg)


class CoreTests(unittest.TestCase):
    def test_password_roundtrip(self):
        h = hash_password("S3cret!pass")
        self.assertTrue(verify_password("S3cret!pass", h))
        self.assertFalse(verify_password("wrong", h))
        self.assertFalse(verify_password("x", "garbage"))

    def test_seed_and_stats(self):
        db = mem_db()
        n = seed.seed(db)
        self.assertEqual(n, len(seed.RECORDS))
        self.assertEqual(seed.seed(db), 0)                      # idempotent
        self.assertGreater(db.import_district_stats(config.DATA_DIR / "crime_stats_maharashtra.csv"), 500)
        self.assertEqual(len(db.records_by("status")), 4)
        self.assertTrue(db.crimes_by_month())

    def test_encoding_storage_and_match(self):
        db = mem_db(); seed.seed(db)
        rng = np.random.default_rng(0)
        a, b = rng.normal(size=128).astype(np.float32), rng.normal(size=128).astype(np.float32)
        db.add_encoding(1, a); db.add_encoding(2, b)
        enc, ids = db.load_encodings()
        self.assertEqual(enc.shape, (2, 128))
        idx = FaceIndex(enc, ids, 0.55)
        cid, dist, sim = idx.match(a + 0.001)
        self.assertEqual(cid, 1); self.assertGreater(sim, 98)
        cid, dist, sim = idx.match(rng.normal(size=128).astype(np.float32))   # unrelated face
        self.assertIsNone(cid)
        self.assertIsNone(FaceIndex(np.zeros((0, 128)), [], 0.55).match(a)[0])

    def test_charts(self):
        db = mem_db(); seed.seed(db)
        with tempfile.TemporaryDirectory() as d:
            for theme in ("dark", "light"):
                files = charts.generate_all(db, d, theme)
                self.assertGreaterEqual(len(files), 7)
                for f in files:
                    self.assertGreater(os.path.getsize(f["path"]), 5000)
            self.assertGreaterEqual(len(charts.generate_all(None, d)), 5)       # CSV fallback

    def test_sightings(self):
        db = mem_db(); seed.seed(db)
        db.log_sighting(1, "image:x.jpg", 0.31, 72.0)
        self.assertEqual(db.query("SELECT COUNT(*) AS n FROM sightings")[0]["n"], 1)


if __name__ == "__main__":
    unittest.main()
