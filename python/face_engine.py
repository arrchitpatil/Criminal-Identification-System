"""Face detection + recognition with dlib (HOG detector, 5-point landmarks, ResNet descriptor) and OpenCV I/O.

Models (download once with `python download_models.py`):
  models/shape_predictor_5_face_landmarks.dat
  models/dlib_face_recognition_resnet_model_v1.dat
"""
from dataclasses import dataclass
import numpy as np

import config

try:
    import cv2
except ImportError as e:  # pragma: no cover
    raise RuntimeError("opencv-python is required: pip install -r python/requirements.txt") from e

SHAPE_MODEL = "shape_predictor_5_face_landmarks.dat"
REC_MODEL = "dlib_face_recognition_resnet_model_v1.dat"


@dataclass
class Face:
    box: tuple            # left, top, right, bottom (pixels in the original image)
    vec: np.ndarray       # 128-d float32 descriptor


def read_image(path):
    """cv2.imread that also works with unicode paths on Windows."""
    data = np.fromfile(str(path), dtype=np.uint8)
    img = cv2.imdecode(data, cv2.IMREAD_COLOR)
    if img is None:
        raise ValueError(f"Cannot read image: {path}")
    return img


MAX_PIXELS = 40_000_000


def decode_image(data: bytes, max_side=1600):
    """Decodes untrusted image bytes safely (size check before decoding) and downsizes large images."""
    import io
    from PIL import Image
    try:
        with Image.open(io.BytesIO(data)) as im:
            w, h = im.size
        if w * h > MAX_PIXELS:
            raise ValueError("Image is too large")
    except ValueError:
        raise
    except Exception:
        raise ValueError("Not a valid image file")
    img = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR)
    if img is None:
        raise ValueError("Not a valid image file")
    return fit_max_side(img, max_side)


def fit_max_side(img, max_side):
    h, w = img.shape[:2]
    m = max(h, w)
    if m <= max_side:
        return img
    k = max_side / m
    return cv2.resize(img, (int(w * k), int(h * k)), interpolation=cv2.INTER_AREA)


def encode_jpeg(img, quality=90) -> bytes:
    ok, buf = cv2.imencode(".jpg", img, [cv2.IMWRITE_JPEG_QUALITY, quality])
    if not ok:
        raise ValueError("Cannot encode image")
    return buf.tobytes()


def write_image(path, img):
    ok, buf = cv2.imencode(".jpg", img, [cv2.IMWRITE_JPEG_QUALITY, 92])
    if not ok:
        raise ValueError("Cannot encode image")
    buf.tofile(str(path))


class FaceEngine:
    def __init__(self, upsample=1, min_face_px=60):
        try:
            import dlib
        except ImportError as e:
            raise RuntimeError("dlib is not installed. Run: pip install dlib   (Windows: pip install dlib-bin)") from e
        missing = [m for m in (SHAPE_MODEL, REC_MODEL) if not (config.MODELS_DIR / m).exists()]
        if missing:
            raise RuntimeError(f"Missing dlib model file(s) {missing} in {config.MODELS_DIR}. Run: python python/download_models.py")
        self._dlib = dlib
        self.detector = dlib.get_frontal_face_detector()
        self.shape = dlib.shape_predictor(str(config.MODELS_DIR / SHAPE_MODEL))
        self.rec = dlib.face_recognition_model_v1(str(config.MODELS_DIR / REC_MODEL))
        self.upsample = upsample
        self.min_face_px = min_face_px

    def detect_and_encode(self, bgr):
        rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
        faces = []
        for r in self.detector(rgb, self.upsample):
            if min(r.width(), r.height()) < self.min_face_px:
                continue
            shape = self.shape(rgb, r)
            vec = np.array(self.rec.compute_face_descriptor(rgb, shape, 1), dtype=np.float32)
            faces.append(Face((max(r.left(), 0), max(r.top(), 0), r.right(), r.bottom()), vec))
        return faces


class FaceIndex:
    """In-memory nearest-neighbour index over all enrolled descriptors."""

    def __init__(self, encodings, ids, threshold=0.55):
        self.enc = np.asarray(encodings, dtype=np.float32).reshape(-1, 128)
        self.ids = np.asarray(ids)
        self.threshold = float(threshold)

    def __len__(self):
        return len(self.ids)

    def match(self, vec):
        """Returns (criminal_id | None, best_distance, similarity_percent).
        similarity: 100 at distance 0, 50 at the threshold, 0 at 2x threshold."""
        if len(self) == 0:
            return None, float("inf"), 0.0
        d = np.linalg.norm(self.enc - np.asarray(vec, dtype=np.float32), axis=1)
        i = int(np.argmin(d))
        best = float(d[i])
        sim = float(np.clip(1.0 - best / (2.0 * self.threshold), 0.0, 1.0) * 100.0)
        return (int(self.ids[i]) if best <= self.threshold else None), best, sim


def annotate(img, box, label, color):
    l, t, r, b = [int(v) for v in box]
    cv2.rectangle(img, (l, t), (r, b), color, 2)
    (tw, th), _ = cv2.getTextSize(label, cv2.FONT_HERSHEY_SIMPLEX, 0.55, 1)
    cv2.rectangle(img, (l, max(t - th - 10, 0)), (l + tw + 8, max(t, th + 10)), color, -1)
    cv2.putText(img, label, (l + 4, max(t - 5, th + 4)), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (255, 255, 255), 1, cv2.LINE_AA)
