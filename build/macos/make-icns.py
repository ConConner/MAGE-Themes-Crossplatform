#!/usr/bin/env python3
"""Regenerates build/macos/MAGE.icns from src/Mage.Desktop/Assets/mage.ico.

The result is committed, so CI does not need this script (it needs Pillow: pip install pillow). Run it only when the
application icon changes:  python3 build/macos/make-icns.py

The .ico only holds 16x16 and 32x32 pixel art, so the 32x32 image is scaled up with nearest neighbour (crisp pixels)
by an integer factor and centred on a transparent 1024x1024 canvas with a margin, like macOS app icons usually have.
The .icns container is written by hand (PNG payloads, types ic07..ic14), so no macOS tooling (iconutil) is needed.
"""
import io
import struct
import sys
from pathlib import Path

from PIL import Image

root = Path(__file__).resolve().parents[2]
ico = Image.open(root / "src/Mage.Desktop/Assets/mage.ico")
ico.size = max(ico.ico.sizes())
src = ico.convert("RGBA")

SCALE = 24  # 32 * 24 = 768 inside a 1024 canvas (128 px margin)
art = src.resize((src.width * SCALE, src.height * SCALE), Image.NEAREST)
canvas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
canvas.paste(art, ((1024 - art.width) // 2, (1024 - art.height) // 2), art)

# icns type -> pixel size
types = [
    ("ic11", 32),    # 16x16@2x
    ("ic12", 64),    # 32x32@2x
    ("ic07", 128),   # 128x128
    ("ic13", 256),   # 128x128@2x
    ("ic08", 256),   # 256x256
    ("ic14", 512),   # 256x256@2x
    ("ic09", 512),   # 512x512
    ("ic10", 1024),  # 512x512@2x
]
chunks = []
for code, size in types:
    buf = io.BytesIO()
    canvas.resize((size, size), Image.LANCZOS if size < 1024 else Image.NEAREST).save(buf, "PNG", optimize=True)
    data = buf.getvalue()
    chunks.append(code.encode("ascii") + struct.pack(">I", len(data) + 8) + data)

body = b"".join(chunks)
out = root / "build/macos/MAGE.icns"
out.write_bytes(b"icns" + struct.pack(">I", len(body) + 8) + body)
print(f"wrote {out} ({out.stat().st_size} bytes)")
