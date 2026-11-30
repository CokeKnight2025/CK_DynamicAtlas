# Generate a logo for UnitySkills x Copilot bridge.
# Unity-style hexagon + spark/bolt, on transparent + dark variants.

import math
from pathlib import Path

from PIL import Image, ImageDraw

SIZE = 1024
CX = CY = SIZE / 2


def hexagon_points(cx, cy, r, rot_deg=-90):
    pts = []
    for i in range(6):
        a = math.radians(rot_deg + i * 60)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def draw_bolt(draw, cx, cy, scale, color):
    # stylized lightning bolt (skill "spark")
    pts = [
        (cx + 0.10 * scale, cy - 0.42 * scale),
        (cx - 0.22 * scale, cy + 0.08 * scale),
        (cx - 0.02 * scale, cy + 0.08 * scale),
        (cx - 0.10 * scale, cy + 0.42 * scale),
        (cx + 0.22 * scale, cy - 0.08 * scale),
        (cx + 0.02 * scale, cy - 0.08 * scale),
    ]
    draw.polygon(pts, fill=color)


def rounded_hex_mask(size, r, corner):
    """Return an L-mode mask with a rounded-corner hexagon."""
    m = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(m)
    d.polygon(hexagon_points(CX, CY, r), fill=255)
    return m


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def make_logo(path, bg_style="gradient", size=SIZE):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))

    scale = size / SIZE
    r = 440 * scale

    # Hex badge background
    hex_img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    if bg_style == "gradient":
        # vertical gradient dark slate -> unity-ish indigo
        top = (24, 28, 48)
        bottom = (58, 48, 130)
        grad = Image.new("RGBA", (size, size))
        gd = ImageDraw.Draw(grad)
        for y in range(size):
            gd.line([(0, y), (size, y)], fill=lerp(top, bottom, y / size) + (255,))
        mask = Image.new("L", (size, size), 0)
        md = ImageDraw.Draw(mask)
        md.polygon(hexagon_points(CX * scale * (SIZE / size), CY * scale * (SIZE / size), r), fill=255)
        hex_img.paste(grad, (0, 0), mask)
    else:
        d = ImageDraw.Draw(hex_img)
        d.polygon(hexagon_points(CX, CY, r), fill=(24, 28, 48, 255))

    img = Image.alpha_composite(img, hex_img)
    draw = ImageDraw.Draw(img)

    # Inner hex outline (accent)
    accent = (122, 162, 255, 255)  # unity-copilot blue-violet
    inner = hexagon_points(CX, CY, r * 0.92)
    draw.line(inner + [inner[0]], fill=accent, width=int(10 * scale), joint="curve")

    # Orbit ring (skills / API)
    orbit_r = r * 0.62
    bbox = [CX - orbit_r, CY - orbit_r, CX + orbit_r, CY + orbit_r]
    draw.ellipse(bbox, outline=(140, 170, 255, 160), width=int(6 * scale))
    # orbit nodes
    for ang in (-30, 90, 210):
        a = math.radians(ang)
        nx, ny = CX + orbit_r * math.cos(a), CY + orbit_r * math.sin(a)
        nr = 16 * scale
        draw.ellipse([nx - nr, ny - nr, nx + nr, ny + nr], fill=accent)

    # Central bolt
    draw_bolt(draw, CX, CY, r * 1.05, (255, 205, 90, 255))

    img.save(path)
    print("saved", path)


output_dir = Path(__file__).resolve().parent
make_logo(output_dir / "unity-skills-logo.png", "gradient")
make_logo(output_dir / "unity-skills-logo-flat.png", "flat")
