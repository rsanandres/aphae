from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
import csv

base = Path(__file__).resolve().parent


def font(s, f="Arial Bold"):
    return ImageFont.truetype("/System/Library/Fonts/Supplemental/" + f + ".ttf", s)


def label(a, xy, v, size=26, color="#ffdb88", anchor="lm"):
    ImageDraw.Draw(a).text(xy, v, font=font(size), fill=color, anchor=anchor)


def sheet(title, names, w, h, n, load):
    a = Image.new("RGB", (w * n, (h + 56) * ((len(names) + n - 1) // n)), "#171a30")
    for i, key in enumerate(names):
        x, y = i % n * w, i // n * (h + 56)
        label(a, (x + 20, y + 28), key if title == "After" else f"{i + 1:02}    {key}")
        a.paste(load(key).resize((w, h), Image.Resampling.LANCZOS), (x, y + 56))
    a.save(title + ".jpg", quality=94)


def tile(key):
    a = Image.new("RGB", (360, 360), "#bbc9d7")
    im = Image.open("proof/" + key + ".png")
    a.paste(im, mask=im)
    return a


if __name__ == "__main__":
    sheet(
        "Looks",
        "Paper Pixel Noir Night Blocks Crystal Filament Opal Corduroy Lantern".split(),
        960,
        540,
        2,
        lambda k: (
            Image.open(k + ".jpg").resize((960, 540), Image.Resampling.NEAREST)
            if k == "Pixel"
            else Image.open(k + ".jpg")
        ),
    )
    keys = [r[0] for r in list(csv.reader(open("inventory.csv")))[1:]]
    if len(keys) == 34:
        sheet("Props", keys[9:], 320, 320, 5, tile)
    a = Image.new("RGB", (1820, 2500), "#171a30")
    for j, m in enumerate("Happy Angry Sad Shocked Smug InLove".split()):
        label(a, (328 + j * 270, 35), m.replace("InLove", "In love"), 30, anchor="mm")
        for i, k in enumerate(keys[:9]):
            label(a, (28, 205 + i * 270), k, 31)
            a.paste(tile(k + m).resize((267, 267)), (196 + j * 270, 70 + i * 270))
    a.save("Cast.jpg", quality=94)
