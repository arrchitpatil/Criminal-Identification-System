"""Database access layer. MySQL for production, SQLite for demo/tests (same SQL, '%s' placeholders)."""
import csv, datetime as dt, sqlite3
from pathlib import Path

import numpy as np

import config

SQLITE_DDL = """
CREATE TABLE IF NOT EXISTS users(id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT UNIQUE NOT NULL,
  password_hash TEXT NOT NULL, role TEXT NOT NULL DEFAULT 'officer', is_active INTEGER NOT NULL DEFAULT 1,
  created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, last_login TEXT);
CREATE TABLE IF NOT EXISTS criminals(id INTEGER PRIMARY KEY AUTOINCREMENT, case_no TEXT UNIQUE NOT NULL,
  full_name TEXT NOT NULL, alias TEXT, gender TEXT NOT NULL DEFAULT 'Male', dob TEXT, height_cm INTEGER,
  address TEXT, city TEXT, state TEXT, status TEXT NOT NULL DEFAULT 'Under Investigation',
  risk_level TEXT NOT NULL DEFAULT 'Low', notes TEXT, photo_path TEXT,
  created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, updated_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS crimes(id INTEGER PRIMARY KEY AUTOINCREMENT,
  criminal_id INTEGER NOT NULL REFERENCES criminals(id) ON DELETE CASCADE, fir_no TEXT, crime_type TEXT NOT NULL,
  description TEXT, city TEXT, state TEXT, occurred_on TEXT);
CREATE TABLE IF NOT EXISTS face_encodings(id INTEGER PRIMARY KEY AUTOINCREMENT,
  criminal_id INTEGER NOT NULL REFERENCES criminals(id) ON DELETE CASCADE, encoding BLOB NOT NULL,
  source_image TEXT, created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS sightings(id INTEGER PRIMARY KEY AUTOINCREMENT,
  criminal_id INTEGER REFERENCES criminals(id) ON DELETE SET NULL, source TEXT NOT NULL, distance REAL NOT NULL,
  similarity REAL NOT NULL, snapshot_path TEXT, seen_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS district_crime_stats(id INTEGER PRIMARY KEY AUTOINCREMENT, state TEXT NOT NULL,
  district TEXT NOT NULL, crime_type TEXT NOT NULL, cases INTEGER NOT NULL, lat REAL, lng REAL,
  UNIQUE(state, district, crime_type));
CREATE TABLE IF NOT EXISTS audit_log(id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT NOT NULL,
  action TEXT NOT NULL, detail TEXT, created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
"""


class Database:
    def __init__(self, cfg=None):
        self.cfg = (cfg or config.load())["database"]
        self.backend = self.cfg["backend"].lower()
        self.conn = self._connect()

    # ---- connection -------------------------------------------------------------------
    def _connect(self):
        if self.backend == "sqlite":
            p = Path(self.cfg["sqlite_path"])
            if not p.is_absolute() and str(p) != ":memory:":
                p = config.ROOT / p
            if str(p) != ":memory:":
                p.parent.mkdir(parents=True, exist_ok=True)
            conn = sqlite3.connect(str(p))
            conn.row_factory = sqlite3.Row
            conn.execute("PRAGMA foreign_keys=ON")
            conn.executescript(SQLITE_DDL)
            return conn
        try:
            import mysql.connector as mc
        except ImportError as e:
            raise RuntimeError("mysql-connector-python is not installed (pip install -r python/requirements.txt)") from e
        return mc.connect(host=self.cfg["host"], port=int(self.cfg["port"]), user=self.cfg["user"],
                          password=self.cfg["password"], database=self.cfg["name"], charset="utf8mb4")

    def _sql(self, sql):
        return sql.replace("%s", "?") if self.backend == "sqlite" else sql

    # ---- primitives -------------------------------------------------------------------
    def query(self, sql, params=()):
        if self.backend == "sqlite":
            return [dict(r) for r in self.conn.execute(self._sql(sql), params).fetchall()]
        cur = self.conn.cursor(dictionary=True)
        cur.execute(sql, params)
        rows = cur.fetchall()
        cur.close()
        return rows

    def execute(self, sql, params=()):
        """Runs a write statement, commits, returns lastrowid."""
        if self.backend == "sqlite":
            cur = self.conn.execute(self._sql(sql), params)
            self.conn.commit()
            return cur.lastrowid
        cur = self.conn.cursor()
        cur.execute(sql, params)
        self.conn.commit()
        rid = cur.lastrowid
        cur.close()
        return rid

    def close(self):
        try:
            self.conn.close()
        except Exception:
            pass

    # ---- domain helpers ---------------------------------------------------------------
    def init_schema(self):
        if self.backend == "mysql":
            sql = (config.ROOT / "database" / "schema.sql").read_text(encoding="utf-8")
            body = sql.split("USE criminal_id;", 1)[1]          # database is created by the DBA / setup script
            cur = self.conn.cursor()
            for stmt in [s.strip() for s in body.split(";") if s.strip()]:
                cur.execute(stmt)
            self.conn.commit()
            cur.close()

    def get_criminal(self, cid):
        rows = self.query("SELECT * FROM criminals WHERE id=%s", (cid,))
        return rows[0] if rows else None

    def add_encoding(self, cid, vec, source_image=None):
        blob = np.asarray(vec, dtype=np.float32).tobytes()
        return self.execute("INSERT INTO face_encodings(criminal_id, encoding, source_image) VALUES (%s,%s,%s)",
                            (cid, blob, source_image))

    def load_encodings(self):
        rows = self.query("SELECT criminal_id, encoding FROM face_encodings")
        if not rows:
            return np.zeros((0, 128), np.float32), np.zeros((0,), np.int64)
        mat = np.vstack([np.frombuffer(bytes(r["encoding"]), dtype=np.float32) for r in rows])
        return mat, np.array([r["criminal_id"] for r in rows], dtype=np.int64)

    def log_sighting(self, cid, source, distance, similarity, snapshot=None):
        return self.execute("INSERT INTO sightings(criminal_id, source, distance, similarity, snapshot_path, seen_at)"
                            " VALUES (%s,%s,%s,%s,%s,%s)",
                            (cid, source, float(distance), float(similarity), snapshot,
                             dt.datetime.now().strftime("%Y-%m-%d %H:%M:%S")))

    def audit(self, username, action, detail=None):
        self.execute("INSERT INTO audit_log(username, action, detail, created_at) VALUES (%s,%s,%s,%s)",
                     (username, action, detail, dt.datetime.now().strftime("%Y-%m-%d %H:%M:%S")))

    def import_district_stats(self, csv_path):
        n = 0
        with open(csv_path, newline="", encoding="utf-8") as f:
            for r in csv.DictReader(f):
                if self.backend == "sqlite":
                    sql = ("INSERT OR REPLACE INTO district_crime_stats(state,district,crime_type,cases,lat,lng)"
                           " VALUES (%s,%s,%s,%s,%s,%s)")
                else:
                    sql = ("INSERT INTO district_crime_stats(state,district,crime_type,cases,lat,lng) VALUES (%s,%s,%s,%s,%s,%s)"
                           " ON DUPLICATE KEY UPDATE cases=VALUES(cases), lat=VALUES(lat), lng=VALUES(lng)")
                self.execute(sql, (r["state"], r["district"], r["crime_type"], int(r["cases"]),
                                   float(r["lat"]), float(r["lng"])))
                n += 1
        return n

    # analytics queries -------------------------------------------------------------
    def district_stats(self):
        return self.query("SELECT state, district, crime_type, cases, lat, lng FROM district_crime_stats")

    def records_by(self, column):
        assert column in ("status", "city", "state", "risk_level")
        return self.query(f"SELECT {column} AS label, COUNT(*) AS n FROM criminals GROUP BY {column} ORDER BY n DESC")

    def crimes_by_type(self):
        return self.query("SELECT crime_type AS label, COUNT(*) AS n FROM crimes GROUP BY crime_type ORDER BY n DESC")

    def crimes_by_month(self):
        return self.query("SELECT SUBSTR(occurred_on,1,7) AS label, COUNT(*) AS n FROM crimes "
                          "WHERE occurred_on IS NOT NULL GROUP BY SUBSTR(occurred_on,1,7) ORDER BY label")
