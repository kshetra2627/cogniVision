"""SPEC.md section 3.4: scene_seed derivation. Mirrored exactly in
unity/CogniVision/Assets/CogniVision/Scripts/Core/Random/SceneSeed.cs (SPEC 23.5: C# and
Python must give identical values)."""
import hashlib

from cv_analysis import units as u


def derive(random_seed: int, galaxy_id: str) -> int:
    input_str = f"{random_seed}|scene|{galaxy_id}"
    digest = hashlib.sha256(input_str.encode("utf-8")).digest()
    value = int.from_bytes(digest[:u.SHA256_PREFIX_BYTES_FOR_SCENE_SEED], "big")
    return value & 0x7FFFFFFFFFFFFFFF
