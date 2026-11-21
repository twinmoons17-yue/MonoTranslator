"""从 t2.icon.jpg 生成应用图标：assets/icon.png 与多尺寸 assets/icon.ico。"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "t2.icon.jpg"
ASSETS = ROOT / "assets"
ASSETS.mkdir(exist_ok=True)


def main() -> None:
    image = Image.open(SOURCE).convert("RGBA")
    # 方图居中裁切，避免非方形缩放变形
    side = min(image.size)
    left = (image.width - side) // 2
    top = (image.height - side) // 2
    image = image.crop((left, top, left + side, top + side))

    png = image.resize((256, 256), Image.LANCZOS)
    png.save(ASSETS / "icon.png", format="PNG", optimize=True)

    image.save(
        ASSETS / "icon.ico",
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    print("generated:", ASSETS / "icon.png", ASSETS / "icon.ico")


if __name__ == "__main__":
    main()
