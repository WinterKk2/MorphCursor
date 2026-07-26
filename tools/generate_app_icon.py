from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image, ImageDraw


BACKGROUND = "#101317"
ACCENT = "#70F6D2"
ICON_SIZES = tuple(
    (size, size)
    for size in (16, 20, 24, 32, 40, 48, 64, 128, 256)
)


def render(size: int) -> Image.Image:
    scale = 4
    canvas = size * scale
    image = Image.new("RGBA", (canvas, canvas), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)

    margin = round(canvas * 12 / 256)
    radius = round(canvas * 54 / 256)
    draw.rounded_rectangle(
        (margin, margin, canvas - margin, canvas - margin),
        radius=radius,
        fill=BACKGROUND,
    )

    points = [
        (round(canvas * 64 / 256), round(canvas * 72 / 256)),
        (round(canvas * 128 / 256), round(canvas * 178 / 256)),
        (round(canvas * 192 / 256), round(canvas * 72 / 256)),
    ]
    width = max(scale, round(canvas * 30 / 256))
    draw.line(points, fill=ACCENT, width=width, joint="curve")

    end_radius = width // 2
    for x, y in (points[0], points[-1]):
        draw.ellipse(
            (x - end_radius, y - end_radius, x + end_radius, y + end_radius),
            fill=ACCENT,
        )

    return image.resize((size, size), Image.Resampling.LANCZOS)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    parser.add_argument("--preview", type=Path)
    args = parser.parse_args()

    args.output.parent.mkdir(parents=True, exist_ok=True)
    icon = render(256)
    icon.save(args.output, format="ICO", sizes=ICON_SIZES)

    if args.preview:
        args.preview.parent.mkdir(parents=True, exist_ok=True)
        render(512).save(args.preview, format="PNG")


if __name__ == "__main__":
    main()
