"""Configuration loader: config.ini in the project root, overridable with CIS_* environment variables."""
import configparser, os
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DATA_DIR = ROOT / "data"
FACES_DIR = DATA_DIR / "faces"
MODELS_DIR = ROOT / "models"
OUTPUT_DIR = ROOT / "output"
CHARTS_DIR = OUTPUT_DIR / "charts"
SNAP_DIR = OUTPUT_DIR / "snapshots"

DEFAULTS = {
    "database": {"backend": "mysql", "host": "127.0.0.1", "port": "3306", "user": "cis_app",
                 "password": "", "name": "criminal_id", "sqlite_path": "data/cis_demo.sqlite"},
    "web": {"host": "127.0.0.1", "port": "5050", "secret_key": "", "max_upload_mb": "40"},
    "face": {"threshold": "0.55", "upsample": "1", "min_face_px": "60", "frame_skip": "2",
             "scale": "0.5", "log_cooldown_seconds": "30"},
}


def load(path=None):
    cp = configparser.ConfigParser(inline_comment_prefixes=(";", "#"))
    cp.read_dict(DEFAULTS)
    p = Path(path) if path else ROOT / "config.ini"
    if p.exists():
        cp.read(p, encoding="utf-8")
    cfg = {s: dict(cp[s]) for s in cp.sections()}
    env = {"CIS_DB_BACKEND": "backend", "CIS_DB_HOST": "host", "CIS_DB_PORT": "port",
           "CIS_DB_USER": "user", "CIS_DB_PASSWORD": "password", "CIS_DB_NAME": "name",
           "CIS_SQLITE_PATH": "sqlite_path"}
    for k, field in env.items():
        if os.environ.get(k):
            cfg["database"][field] = os.environ[k]
    return cfg
