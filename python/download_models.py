"""Downloads the two dlib model files (~100 MB total) into ./models. Needs internet access once."""
import bz2, sys, urllib.request
import config

FILES = {
    "shape_predictor_5_face_landmarks.dat": "http://dlib.net/files/shape_predictor_5_face_landmarks.dat.bz2",
    "dlib_face_recognition_resnet_model_v1.dat": "http://dlib.net/files/dlib_face_recognition_resnet_model_v1.dat.bz2",
}


def main():
    config.MODELS_DIR.mkdir(exist_ok=True)
    for name, url in FILES.items():
        dest = config.MODELS_DIR / name
        if dest.exists():
            print(f"[ok] {name} already present")
            continue
        print(f"[..] downloading {url}")
        try:
            with urllib.request.urlopen(url, timeout=120) as r:
                dest.write_bytes(bz2.decompress(r.read()))
        except Exception as e:
            print(f"[!!] failed: {e}\n     Download it manually from {url} and extract into {config.MODELS_DIR}")
            sys.exit(1)
        print(f"[ok] saved {dest}")


if __name__ == "__main__":
    main()
