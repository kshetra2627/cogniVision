# CV-AE1 Test Vectors — How They Were Generated

Per SPEC.md section 17.3: these vectors are generated with an independent reference (the
OpenSSL command-line tool), not with the project's own C# or Python crypto code, so
agreement between the C# and Python implementations cannot hide a shared bug.

**Tool:** `openssl version` → see `generated_with` in `crypto_vectors.json` (OpenSSL 3.5.8,
bundled with Git for Windows, `/ucrt64/bin/openssl`).

**Generator script:** `testdata/generate_crypto_vectors.py`. Re-run it to regenerate
`crypto_vectors.json` from scratch (it calls `openssl` for every cryptographic primitive).

## Exact OpenSSL commands used, per primitive

**PBKDF2-HMAC-SHA256** (password-derived vectors only; dkLen=64, Ke=first 32 bytes, Km=last
32 bytes, per SPEC 17.3):
```
openssl kdf -keylen 64 -kdfopt digest:SHA256 -kdfopt pass:<password> \
  -kdfopt hexsalt:<16-byte salt, hex> -kdfopt iter:600000 PBKDF2
```

**Key derivation from the master key** (emergency-file vectors; SPEC 17.3):
```
Ke = HMAC-SHA256(MK, "cv-dump-enc")
Km = HMAC-SHA256(MK, "cv-dump-mac")
```
computed with:
```
openssl dgst -sha256 -mac HMAC -macopt hexkey:<MK, hex> -binary   # input: the literal ASCII bytes "cv-dump-enc" or "cv-dump-mac"
```

**AES-256-CBC encryption** (PKCS#7 padding is OpenSSL `enc`'s default, matching SPEC 17.3):
```
openssl enc -aes-256-cbc -K <Ke, hex> -iv <IV, hex> -in <plaintext file> -out <ciphertext file>
```

**HMAC-SHA256 tag** (over `header || IV || ciphertext`, full 32 bytes, per SPEC 17.3):
```
openssl dgst -sha256 -mac HMAC -macopt hexkey:<Km, hex> -binary <header+iv+ciphertext file>
```

**Blob assembly** (done by the generator script, not OpenSSL): `header ‖ IV ‖ ciphertext ‖
tag`, where `header = magic(4) ‖ version(1, 0x01) ‖ salt_len(1) ‖ salt(salt_len) ‖
iterations(4, big-endian unsigned)`.

## Vector contents

- **4 positive vectors**: one each for `CVK1` (wrapped key, small single-block plaintext),
  `CVX1` (export, multi-block plaintext), `CVD1` (emergency file, MK-derived keys, zero
  salt/iterations), and one `CVK1` vector with **empty plaintext** (valid per SPEC 17.3 —
  PKCS#7 pads an empty input to exactly one 16-byte block).
- **11 negative vectors**, each a `CVK1` blob tampered one way from the `wrapped_key_small`
  positive vector: a flipped byte in each of the four regions (header, IV, ciphertext, tag),
  wrong magic, wrong version byte, wrong salt length, an iteration count outside the
  accepted list, a truncated blob, extra trailing bytes, and ciphertext with a byte removed
  so its length is no longer a multiple of 16.

Every negative vector must be rejected by both C# and Python with the same generic "wrong
password or damaged file" class of error and no partial output, per SPEC 17.3.
