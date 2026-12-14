"""PBKDF2-HMAC-SHA256 password hashing. Format: pbkdf2$<iterations>$<salt_b64>$<hash_b64>
The C# app (Rfc2898DeriveBytes, SHA256) verifies exactly the same format."""
import base64, hashlib, hmac, os

ITERATIONS = 200_000


def hash_password(password: str, iterations: int = ITERATIONS) -> str:
    salt = os.urandom(16)
    dk = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, iterations, 32)
    return f"pbkdf2${iterations}${base64.b64encode(salt).decode()}${base64.b64encode(dk).decode()}"


def verify_password(password: str, stored: str) -> bool:
    try:
        scheme, it, salt_b64, hash_b64 = stored.split("$")
        if scheme != "pbkdf2":
            return False
        salt, expected = base64.b64decode(salt_b64), base64.b64decode(hash_b64)
        dk = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, int(it), len(expected))
        return hmac.compare_digest(dk, expected)
    except Exception:
        return False
