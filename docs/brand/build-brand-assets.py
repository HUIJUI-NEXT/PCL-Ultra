"""Derive launcher assets from the user-supplied mascot; never redraw the character.

Only near-black pixels connected to an image edge are made transparent.
The original JPEG is retained unchanged in source/mascot-original.jpg.
"""
from __future__ import annotations

import argparse
from collections import deque
from io import BytesIO
from pathlib import Path
import hashlib
import json
import struct

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
IMAGES = ROOT / "Plain Craft Launcher 2" / "Images"
SIZES = (16, 24, 32, 48, 64, 128, 256)


def font(size: int, bold: bool = False):
    return ImageFont.truetype(str(Path("C:/Windows/Fonts") / ("msyhbd.ttc" if bold else "msyh.ttc")), size)


def connected_black_alpha(source: Image.Image, threshold: int = 18):
    """Four-connected edge flood only; disconnected interior dark pixels stay opaque."""
    rgb = source.convert("RGB")
    width, height = rgb.size
    pixels = rgb.load()
    removed = bytearray(width * height)
    pending = deque()

    def enqueue(x, y):
        index = y * width + x
        if not removed[index] and max(pixels[x, y]) <= threshold:
            removed[index] = 1
            pending.append((x, y))

    for x in range(width):
        enqueue(x, 0)
        enqueue(x, height - 1)
    for y in range(1, height - 1):
        enqueue(0, y)
        enqueue(width - 1, y)
    while pending:
        x, y = pending.popleft()
        if x:
            enqueue(x - 1, y)
        if x + 1 < width:
            enqueue(x + 1, y)
        if y:
            enqueue(x, y - 1)
        if y + 1 < height:
            enqueue(x, y + 1)

    alpha = Image.frombytes("L", rgb.size, bytes(0 if value else 255 for value in removed))
    result = rgb.convert("RGBA")
    result.putalpha(alpha)
    interior_dark = sum(1 for y in range(height) for x in range(width)
                        if max(pixels[x, y]) <= threshold and not removed[y * width + x])
    return result, {"threshold_max_rgb": threshold, "removed_edge_connected_pixels": sum(removed),
                    "preserved_disconnected_dark_pixels": interior_dark}


def circle_crop(image: Image.Image, box, size: int):
    """Small icon portrait crop only; full master and larger icons keep the entire artwork."""
    scale = 4
    crop = image.crop(box).resize((size * scale, size * scale), Image.Resampling.LANCZOS)
    mask = Image.new("L", crop.size)
    ImageDraw.Draw(mask).ellipse((1, 1, crop.width - 2, crop.height - 2), fill=255)
    alpha = Image.composite(crop.getchannel("A"), Image.new("L", crop.size), mask)
    crop.putalpha(alpha)
    return crop.resize((size, size), Image.Resampling.LANCZOS)


def icon_frames(master: Image.Image):
    frames = {}
    for size in SIZES:
        if size <= 24:
            frames[size] = circle_crop(master, (280, 260, 1120, 1100), size)
        elif size <= 48:
            frames[size] = circle_crop(master, (90, 140, 1210, 1260), size)
        else:
            frames[size] = master.resize((size, size), Image.Resampling.LANCZOS)
    return frames


def write_ico(frames, destination):
    encoded = []
    for size in SIZES:
        buffer = BytesIO()
        frames[size].save(buffer, format="PNG")
        encoded.append((size, buffer.getvalue()))
    offset = 6 + 16 * len(encoded)
    entries, bodies = [], []
    for size, data in encoded:
        entries.append(struct.pack("<BBBBHHII", 0 if size == 256 else size,
                                   0 if size == 256 else size, 0, 0, 1, 32, len(data), offset))
        bodies.append(data)
        offset += len(data)
    Path(destination).write_bytes(struct.pack("<HHH", 0, 1, len(encoded)) + b"".join(entries) + b"".join(bodies))


def gradient(size, top=(13, 28, 47), bottom=(7, 17, 30)):
    image = Image.new("RGBA", size)
    draw = ImageDraw.Draw(image)
    for y in range(size[1]):
        weight = y / max(1, size[1] - 1)
        fill = tuple(round(a + (b - a) * weight) for a, b in zip(top, bottom)) + (255,)
        draw.line((0, y, size[0], y), fill=fill)
    return image


def splash_image(master):
    result = gradient((900, 480))
    glow = Image.new("RGBA", result.size)
    ImageDraw.Draw(glow).ellipse((70, 90, 350, 385), fill=(24, 161, 195, 38))
    result.alpha_composite(glow.filter(ImageFilter.GaussianBlur(44)))
    result.alpha_composite(master.resize((358, 358), Image.Resampling.LANCZOS), (37, 61))
    draw = ImageDraw.Draw(result)
    draw.text((431, 113), "HUIJUI FORGE", font=font(13, True), fill="#7FAAC2")
    draw.text((425, 146), "PCL Ultra", font=font(39, True), fill="#EEF8FF")
    draw.text((423, 192), "2 Pro", font=font(69, True), fill="#79DFEF")
    draw.line((431, 291, 818, 291), fill="#29435A", width=1)
    draw.text((431, 314), "为热爱，开启新一程。", font=font(19), fill="#B8CBDA")
    draw.text((431, 355), "Personalize. Organize. Play.", font=font(13), fill="#7997AE")
    mask = Image.new("L", result.size)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, 899, 479), radius=18, fill=255)
    result.putalpha(mask)
    return result


def checker(size):
    image = Image.new("RGBA", size, "#EAF0F5")
    draw = ImageDraw.Draw(image)
    for y in range(0, size[1], 24):
        for x in range(0, size[0], 24):
            if (x // 24 + y // 24) % 2:
                draw.rectangle((x, y, x + 23, y + 23), fill="#D7E0E8")
    return image


def preview_image(source, master, frames, splash):
    board = Image.new("RGBA", (1320, 1180), "#F3F6FA")
    draw = ImageDraw.Draw(board)
    draw.text((40, 24), "PCL Ultra 2 Pro · 用户原图派生资产", font=font(27, True), fill="#22364B")
    draw.text((40, 67), "保留角色 / 猫 / 圆环；不生成、不重绘角色。", font=font(16), fill="#61768B")
    for x, label in ((40, "用户提供 JPEG 原图"), (675, "透明角处理 · 完整形象")):
        draw.rounded_rectangle((x, 108, x + 605, 652), radius=14, fill="white", outline="#CAD7E1")
        draw.text((x + 21, 123), label, font=font(17, True), fill="#2B4156")
    board.alpha_composite(source.convert("RGBA").resize((480, 480), Image.Resampling.LANCZOS), (102, 160))
    transparent = checker((480, 480))
    transparent.alpha_composite(master.resize((480, 480), Image.Resampling.LANCZOS))
    board.alpha_composite(transparent, (737, 160))
    draw.text((40, 677), "实际图标尺寸：小尺寸聚焦面部，64px 及以上保留完整圆环。", font=font(17, True), fill="#2B4156")
    draw.rounded_rectangle((40, 719, 1280, 890), radius=12, fill="#102034")
    x = 75
    for size in (16, 24, 32, 48, 64, 128):
        board.alpha_composite(frames[size], (x, 734 + (128 - size) // 2))
        draw.text((x, 865), str(size), font=font(12), fill="#B0C8DB")
        x += size + 44
    draw.text((815, 749), "32px 原图缩放 / 优化裁剪", font=font(14), fill="#B0C8DB")
    board.alpha_composite(master.resize((32, 32), Image.Resampling.LANCZOS).resize((96, 96), Image.Resampling.NEAREST), (829, 777))
    board.alpha_composite(frames[32].resize((96, 96), Image.Resampling.NEAREST), (969, 777))
    board.alpha_composite(splash.resize((450, 240), Image.Resampling.LANCZOS), (40, 919))
    draw.text((535, 936), "1254 × 1254 透明 PNG 主标", font=font(20, True), fill="#2B4156")
    draw.text((535, 978), "16 / 24 / 32 / 48 / 64 / 128 / 256 多尺寸 ICO", font=font(16), fill="#61768B")
    draw.text((535, 1016), "900 × 480 圆角启动图", font=font(20, True), fill="#2B4156")
    draw.text((535, 1060), "原 JPEG 原样归档；仅去除边缘连通近黑背景。", font=font(16), fill="#61768B")
    draw.text((535, 1096), "角色与画面来自用户提供素材，非本脚本原创。", font=font(16), fill="#61768B")
    return board


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--preview-dir", type=Path)
    args = parser.parse_args()
    source_path = HERE / "source" / "mascot-original.jpg"
    source = Image.open(source_path).convert("RGB")
    master, audit = connected_black_alpha(source)
    master.save(IMAGES / "UltraPro2Logo.png", optimize=True)
    master.save(HERE / "ultra-pro2-logo.png", optimize=True)
    master.resize((512, 512), Image.Resampling.LANCZOS).save(HERE / "ultra-pro2-logo-512.png", optimize=True)
    frames = icon_frames(master)
    icon_dir = HERE / "icons"
    icon_dir.mkdir(exist_ok=True)
    for size, image in frames.items():
        image.save(icon_dir / f"icon-{size}.png", optimize=True)
    write_ico(frames, IMAGES / "UltraPro2Icon.ico")
    splash = splash_image(master)
    splash.save(IMAGES / "UltraPro2Splash.png", optimize=True)
    alpha = master.getchannel("A")
    audit.update({"source_dimensions": list(source.size), "source_sha256": hashlib.sha256(source_path.read_bytes()).hexdigest(),
                  "source_kind": "user-provided JPEG; no character generation or redraw",
                  "transparent_corners": [alpha.getpixel(point) == 0 for point in ((0, 0), (1253, 0), (0, 1253), (1253, 1253))],
                  "ico_sizes": list(SIZES), "splash_dimensions": list(splash.size)})
    (HERE / "asset-audit.json").write_text(json.dumps(audit, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    if args.preview_dir:
        args.preview_dir.mkdir(parents=True, exist_ok=True)
        preview_image(source, master, frames, splash).save(args.preview_dir / "brand-pro2.png", optimize=True)
        master.resize((512, 512), Image.Resampling.LANCZOS).save(args.preview_dir / "brand-mascot-transparent.png", optimize=True)
    with Image.open(IMAGES / "UltraPro2Icon.ico") as icon:
        assert icon.ico.sizes() == {(size, size) for size in SIZES}
    assert all(audit["transparent_corners"])
    assert audit["preserved_disconnected_dark_pixels"] > 0
    print(json.dumps(audit, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
