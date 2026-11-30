# GitHub Copilot-style icon v2 for the UnitySkills AI Config panel.
# Cleaner glyph: two interlocking rings + spark accents.

from pathlib import Path

from PIL import Image, ImageDraw

SIZE = 128


def main():
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Dark rounded-square badge
    d.rounded_rectangle([4, 4, SIZE - 4, SIZE - 4], radius=28, fill=(32, 34, 44, 255))
    d.rounded_rectangle([4, 4, SIZE - 4, SIZE - 4], radius=28,
                        outline=(90, 110, 200, 255), width=3)

    cx, cy = SIZE / 2, SIZE / 2
    color = (140, 170, 255, 255)  # copilot periwinkle

    # Two interlocking rings (copilot infinity motif)
    t = 12
    r = 24
    offset = 17
    d.ellipse([cx - offset - r, cy - r, cx - offset + r, cy + r],
              outline=color, width=t)
    d.ellipse([cx + offset - r, cy - r, cx + offset + r, cy + r],
              outline=color, width=t)

    # Spark accents top-right
    for dx, dy, rr in ((36, -30, 5), (46, -19, 3)):
        d.ellipse([cx + dx - rr, cy + dy - rr, cx + dx + rr, cy + dy + rr],
                  fill=(255, 205, 90, 255))

    repo_root = Path(__file__).resolve().parents[1]
    icons = repo_root / "Packages/com.besty.unity-skills@8e367c5ff4/Editor/UI/Icons"
    img.save(icons / "copilot.png")
    print("saved copilot.png v2")


main()
