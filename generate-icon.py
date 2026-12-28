"""Generates a crisp multi-resolution Windows .ico file for KidsGamesBrowser."""
import io
import os
import struct
import zlib


def _make_png(size: int) -> bytes:
    # Draw a rounded-square gradient badge with a clean gamepad + shield silhouette
    # Pure Python PNG encoder (no Pillow dependency needed!)
    w = h = size
    rows = []
    r_corner = size * 0.24
    cx = cy = (size - 1) / 2.0

    for y in range(h):
        row = bytearray([0])  # PNG filter type 0
        ny = y / max(1, h - 1)
        for x in range(w):
            nx = x / max(1, w - 1)

            # Signed distance to rounded rect
            dx = max(abs(x - cx) - (w / 2.0 - r_corner), 0.0)
            dy = max(abs(y - cy) - (h / 2.0 - r_corner), 0.0)
            dist = (dx * dx + dy * dy) ** 0.5 - r_corner

            if dist > 0.75:
                row.extend((0, 0, 0, 0))
                continue

            alpha = 255 if dist < -0.75 else int(max(0.0, min(1.0, (0.75 - dist) / 1.5)) * 255)

            # Diagonal gradient: #38bdf8 -> #7146df
            t = (nx * 0.55 + ny * 0.45)
            cr = int(56 + (113 - 56) * t)
            cg = int(189 + (70 - 189) * t)
            cb = int(248 + (223 - 248) * t)

            # Stylized controller body in normalized coords (-1..1)
            ux = (nx - 0.5) * 2.0
            uy = (ny - 0.5) * 2.0

            # Left grip circle, right grip circle, center bridge
            in_left_grip = ((ux + 0.34) ** 2 + (uy - 0.06) ** 2) <= 0.27 ** 2
            in_right_grip = ((ux - 0.34) ** 2 + (uy - 0.06) ** 2) <= 0.27 ** 2
            in_bridge = (-0.34 <= ux <= 0.34) and (-0.21 <= uy <= 0.14)
            in_pad = in_left_grip or in_right_grip or in_bridge

            # D-pad cutout on left
            in_dpad_h = (-0.45 <= ux <= -0.23) and (-0.01 <= uy <= 0.08)
            in_dpad_v = (-0.385 <= ux <= -0.295) and (-0.075 <= uy <= 0.145)
            # Buttons on right
            in_btn1 = ((ux - 0.29) ** 2 + (uy + 0.03) ** 2) <= 0.068 ** 2
            in_btn2 = ((ux - 0.41) ** 2 + (uy - 0.06) ** 2) <= 0.068 ** 2

            # Subtle inner border highlight
            if -2.2 <= dist <= -0.8:
                cr = min(255, cr + 32)
                cg = min(255, cg + 32)
                cb = min(255, cb + 32)

            if in_pad:
                if in_dpad_h or in_dpad_v:
                    cr, cg, cb = 30, 41, 82
                elif in_btn1:
                    cr, cg, cb = 16, 185, 129  # emerald button
                elif in_btn2:
                    cr, cg, cb = 250, 204, 21  # sunny yellow button
                else:
                    cr, cg, cb = 248, 250, 252  # crisp white controller

            row.extend((cr, cg, cb, alpha))
        rows.append(bytes(row))

    raw = b"".join(rows)

    def chunk(tag: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(tag + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    return (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", ihdr)
        + chunk(b"IDAT", zlib.compress(raw, 9))
        + chunk(b"IEND", b"")
    )


def build_ico(out_path: str) -> None:
    sizes = [16, 32, 48, 64, 128, 256]
    pngs = [_make_png(s) for s in sizes]

    header = struct.pack("<HHH", 0, 1, len(sizes))
    offset = 6 + 16 * len(sizes)
    entries = []
    for s, data in zip(sizes, pngs):
        dim = 0 if s == 256 else s
        entries.append(struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset))
        offset += len(data)

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with open(out_path, "wb") as f:
        f.write(header)
        for e in entries:
            f.write(e)
        for data in pngs:
            f.write(data)


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    target = os.path.join(here, "assets", "app.ico")
    build_ico(target)
    print(f"Generated {target} ({os.path.getsize(target)} bytes)")
