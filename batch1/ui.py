from sheets import *
from PIL import ImageOps, ImageFilter

names = [
    "Switchboard",
    "Windowsill",
    "Thread",
    "Matchpoint",
    "Splice",
    "Gambit",
    "Evidence",
    "Radar",
    "Encore",
    "Dollhouse",
]
room = Image.open("proof/room.png").convert("RGB")
faces = [
    Image.open("proof/" + n + ".png").convert("RGBA")
    for n in ("MonaAngry", "PeelAngry", "DotShocked")
]
white = "#fff8e8"
dark = "#17172a"
lines = [
    ["You cut my entire solo", "after I covered for you", "all through rehearsal!"],
    ["You took my last verse.", "Was I supposed to", "thank you for that?"],
]


def rect(x, y, w, h, c, r=0, b=None):
    d.rounded_rectangle((x, y, x + w - 1, y + h - 1), r, c, b, 2)


def txt(x, y, s, size=20, c=None, a="lm", f="Arial Bold"):
    d.text((x, y), s, fill=c or fg, font=font(size, f), anchor=a)


def stage(x, y, w, h, blur=2):
    im = ImageOps.fit(room, (w, h)).filter(ImageFilter.GaussianBlur(blur))
    canvas.paste(im, (x, y))


def person(i, x, y, h, crop=False):
    im = faces[i]
    if crop:
        im = im.crop((40, 0, 320, 226))
    im = im.resize((int(im.width * h / im.height), h), Image.Resampling.LANCZOS)
    canvas.paste(im, (x - im.width // 2, y), im)


def bubble(i, x, y, tail=True):
    c = [white, "#ffdf9e"][i]
    rect(x + 3, y + 5, 300, 116, dark, R)
    rect(x, y, 300, 116, c, R, dark)
    if tail:
        d.polygon([(x + 123, y + 110), (x + 146, y + 135), (x + 157, y + 110)], c)
    txt(x + 17, y + 20, ["MONA", "PEEL"][i], 17, "#9e3036")
    for j, line in enumerate(lines[i]):
        txt(x + 17, y + 46 + j * 24, line, 21, dark)


def badge(x, y, s, w=200):
    rect(x, y, w, 35, accent, R)
    txt(x + w / 2, y + 18, s, 18, dark, "mm")


def common():
    rect(12, 12, 264, 36, panel, R)
    txt(24, 30, "Day 3    19:42", 19)
    txt(254, 30, "1x", 20, fg, "rm")
    for j, t in enumerate(["II", ">1x", "2x", "3x"]):
        rect(284 + j * 52, 12, 48, 36, accent if j == 1 else panel, R)
        txt(308 + j * 52, 30, t, 18, dark if j == 1 else fg, "mm")
    rect(1128, 12, 140, 36, "#bc1c38", R)
    txt(1198, 30, "●  ON AIR", 19, white, "mm", "Arial")
    if k == 1:
        d.polygon([(324, 491), (352, 452), (368, 491)], panel)
    if k == 7:
        d.polygon([(198, 491), (235, 439), (261, 491)], panel)
    rect(12, 476, 380, 232, panel, R, accent)
    if k in [1, 2, 6, 7]:
        if k == 6:
            rect(16, 480, 372, 224, "#ffe6bd")
            d.ellipse((341, 491, 359, 509), fill="#bc1c38")
        c = panel if k == 6 else fg
        txt(
            30,
            508,
            [
                "",
                "",
                "Mona   /   Profile",
                "",
                "",
                "",
                "Mona   /   File 01",
                "Mona   /   Selected",
            ][k]
            if k != 1
            else "Mona   /   Check-in",
            22,
            c,
        )
        txt(30, 538, "Talking with Peel", 19, c)
        txt(30, 565, "Bold  /  Precise  /  Guarded", 17, c)
        for j, (n, v) in enumerate(
            zip(
                ["Energy", "Hunger", "Social", "Productivity", "Health"],
                [62, 38, 71, 48, 93],
            )
        ):
            x, y = 30 + 175 * (j % 2), 603 + j // 2 * 36
            txt(x, y, n, 17, c)
            txt(x + 151, y, str(v), 19, c, "rm")
        return
    txt(28, 503, "Mona", 28)
    txt(375, 502, "INSPECT", 16, fg, "rm")
    txt(28, 533, "Talking with Peel", 19)
    txt(28, 557, "Bold  /  Precise  /  Guarded", 17)
    for j, (n, v) in enumerate(
        zip(
            ["Energy", "Hunger", "Social", "Productivity", "Health"],
            [62, 38, 71, 48, 93],
        )
    ):
        y = 583 + j * 24
        txt(28, y, n, 17)
        rect(151, y - 5, 173, 10, "#87818b", 4)
        rect(151, y - 5, int(1.73 * v), 10, accent, 4)
        txt(372, y, str(v), 17, fg, "rm")


def link(x, y):
    rect(x, y, 365, 45, panel, R)
    txt(x + 182, y + 23, "Mona    /    Peel  -18    •    Dot  +32", 19, fg, "mm")


def choices(x, y, v=False):
    txt(x, y, "NUDGE", 18)
    for j, t in enumerate(["> Ask Dot", "Call a break", "Let it play"]):
        u = x + (0 if v else 186 * j)
        z = y + 23 + (56 * j if v else 0)
        rect(u, z, 174, 47, accent if not j else panel, R, accent)
        txt(u + 87, z + 24, t, 20, dark if not j else fg, "mm")


def title(x, y, t, size=30):
    txt(x, y, t, size, fg, "lm", "Georgia Bold" if k in [1, 5, 6, 8] else "Arial Black")


def save(key):
    canvas.save(key + ".jpg", quality=96, subsampling=0)
    canvas.resize((800, 450), Image.Resampling.LANCZOS).save("proof/" + key + ".png")


for k, name in enumerate(names):
    bg, panel, accent = [
        "10121d 25293d 62efce",
        "e2d7bd 3a5046 feda92",
        "efe8fc 362353 ffbe9a",
        "091332 122861 dfff53",
        "232125 373439 ffc876",
        "10433f 16232f ffcc64",
        "835338 392525 f7d599",
        "092830 103442 73ffe5",
        "341d38 482541 ffbbbd",
        "bce1e2 254458 ffda69",
    ][k].split()
    bg, panel, accent = ["#" + a for a in (bg, panel, accent)]
    fg = white
    R = [4, 18, 17, 0, 3, 12, 1, 5, 20, 10][k]
    canvas = Image.new("RGB", (1280, 720), bg)
    d = ImageDraw.Draw(canvas)
    if k == 0:
        for i, x in enumerate([12, 436, 860]):
            stage(x, 70, 408, 357, 5)
            rect(x, 70, 408, 40, panel)
            txt(x + 16, 90, ["01    VOCAL", "02    REPLY", "03    REACTION"][i])
            person(i, x + 204, 242 if i < 2 else 119, 184 if i < 2 else 303, i < 2)
            if i < 2:
                bubble(i, x + 54, 116)
        badge(955, 393, "Dot overhears")
        link(413, 464)
        title(417, 553, "Route the next cue")
        choices(417, 609)
        for j in range(17):
            h = 40 + int(76 * abs(__import__("math").sin(j * 0.43)))
            rect(1006 + j * 15, 683 - h, 10, h, accent if h < 100 else "#ff8b77")
    if k == 1:
        stage(0, 0, 1280, 720, 52)
        rect(0, 282, 1280, 193, "#f9e5c5", 24)
        rect(0, 450, 1280, 25, "#875944", 12)
        for i, x in enumerate([344, 670, 934]):
            d.ellipse((x - 47, 441, x + 47, 456), fill="#9d694c")
            person(i, x, 303, 154)
            if i < 2:
                bubble(i, x - 150, 167)
        badge(844, 236, "Dot overhears")
        rect(1061, 282, 219, 211, panel, 18)
        choices(1083, 301, True)
        link(402, 480)
    if k == 2:
        rect(412, 60, 560, 646, "#fffaff", 28)
        txt(448, 99, "BACKSTAGE   /   LIVE THREAD", 22, panel)
        for i in range(2):
            y = 141 + i * 153
            person(i, 507 if not i else 878, y, 125, True)
            bubble(i, 605 if not i else 460, y, False)
        person(2, 535, 453, 108, True)
        badge(619, 491, "Dot overhears")
        rect(412, 574, 560, 132, panel, 15)
        txt(433, 603, "NUDGE   /   QUICK REPLY", 17)
        for j, t in enumerate(["> Ask Dot", "Call a break", "Let it play"]):
            x = 422 + 181 * j
            rect(x, 635, 169, 47, accent if not j else panel, 22, accent)
            txt(x + 85, 659, t, 19, dark if not j else fg, "mm")
        rect(990, 62, 278, 644, panel, 23)
        person(0, 1129, 97, 166, True)
        txt(1129, 304, "Mona", 31, fg, "mm")
        txt(1129, 350, "CONTACTS", 18, accent, "mm")
        for i, t in enumerate(["Peel   -18", "Dot   +32"]):
            person(i + 1, 1059, 397 + 115 * i, 85, True)
            txt(1120, 442 + 115 * i, t, 21)
        txt(30, 224, "03", 112, panel, "lm", "Arial Black")
        txt(33, 307, "Episode chat", 31, panel)
        txt(33, 348, "3 cast in this room", 21, panel)
    if k == 3:
        for x in range(0, 1280, 98):
            d.polygon(
                [(x, 55), (x + 55, 55), (x - 210, 475), (x - 265, 475)], "#11224c"
            )
        title(506, 88, "SOLO DISPUTE", 32)
        for i, x in enumerate([221, 1059]):
            person(i, x, 255, 205, True)
            bubble(i, x - 150, 120)
        txt(640, 224, "VS", 125, accent, "mm", "Arial Black")
        person(2, 640, 285, 135, True)
        badge(540, 422, "Dot overhears")
        rect(402, 476, 878, 232, panel)
        link(415, 492)
        txt(1235, 516, "VELVET    /    ROUND 03", 20, accent, "rm")
        choices(435, 593)
    if k == 4:
        for i, x in enumerate([222, 640, 1058]):
            stage(x - 201, 65, 402, 397, 8)
            person(i, x, 228 if i < 2 else 152, 234 if i < 2 else 310, True)
            if i < 2:
                bubble(i, x - 150, 79)
            else:
                badge(x - 100, 91, "Dot overhears")
        link(411, 477)
        for i, t in enumerate(["Solo", "Cut", "Reply", "Reaction", "Next cue"]):
            x = 417 + i * 169
            rect(
                x,
                534,
                163,
                58,
                ["#804861", "#344b7e", "#745184", "#206051", "#824727"][i],
                5,
            )
            txt(x + 81, 563, t, 20, white, "mm")
        rect(949, 519, 3, 85, accent)
        choices(419, 622)
    if k == 5:
        for radius in [245, 256, 397, 402]:
            d.ellipse(
                (640 - radius, 354 - radius, 640 + radius, 354 + radius),
                outline="#407867",
                width=3,
            )
        for i, x in enumerate([228, 1052, 640]):
            rect(x - 164, 83, 328, 381, panel, 22, accent)
            if i < 2:
                bubble(i, x - 150, 98)
            person(i, x, 239 if i < 2 else 89, 211 if i < 2 else 306)
        badge(540, 407, "Dot overhears")
        link(426, 473)
        txt(823, 496, "NUDGE   /   PLAY ONE", 19)
        for j, t in enumerate(["> Ask Dot", "Call a break", "Let it play"]):
            x = 422 + j * 278
            rect(x, 537, 263, 171, accent if not j else panel, 19, accent)
            txt(x + 22, 575, "0" + str(j + 1), 25, dark if not j else accent)
            txt(x + 131, 654, t, 27, dark if not j else fg, "mm", "Georgia Bold")
    if k == 6:
        for y in range(0, 720, 13):
            d.line((0, y, 1280, y), fill="#905e42")

        for i, x in enumerate([209, 1048, 620]):
            rect(x - 168, 79, 336, 382, "#ffe6bd", 1)
            stage(x - 152, 98, 304, 202, 6)
            person(i, x, 107, 189, True)
            d.ellipse((x - 8, 83, x + 8, 99), fill="#b72330")
            if i < 2:
                bubble(i, x - 150, 318, False)
        badge(520, 338, "Dot overhears")
        rect(411, 477, 843, 222, panel)
        title(431, 519, "Case 03  /  The missing solo", 24)
        d.line((210, 91, 210, 65, 1048, 65, 1048, 91), "#fa433f", 5)
        badge(784, 50, "Mona / Peel   -18", 184)
        d.line((210, 91, 620, 91), "#fa433f", 5)
        badge(324, 75, "Mona / Dot   +32", 179)
        choices(435, 591)
    if k == 7:
        stage(0, 0, 1280, 720)
        canvas = Image.blend(canvas, Image.new("RGB", canvas.size, bg), 0.62)
        d = ImageDraw.Draw(canvas)
        for x in range(0, 1700, 76):
            d.line((x, 0, x - 422, 720), "#43545b")
        for y in range(0, 720, 72):
            d.line((0, y, 1280, y), "#43545b")
        d.line([(235, 414), (664, 418), (1028, 288)], accent, 4)
        for i, x in enumerate([235, 664, 1028]):
            y = 417 if i < 2 else 288
            d.ellipse((x - 103, y - 33, x + 103, y + 33), outline=accent, width=5)
            if i == 0:
                d.ellipse((x - 116, y - 43, x + 116, y + 43), outline=white, width=3)
            person(i, x, y - 191, 195)
            if i < 2:
                bubble(i, x - 150, 78)
        badge(926, 310, "Dot overhears")
        rect(893, 371, 274, 247, panel, 12)
        choices(944, 409, True)
        link(432, 520)
    if k == 8:
        stage(0, 0, 1280, 720, 9)
        for i, x in enumerate([259, 1019]):
            person(i, x, 218, 249, True)
            bubble(i, x - 150, 80)
        person(2, 641, 89, 171, True)
        badge(542, 262, "Dot overhears")
        rect(0, 475, 1280, 245, panel, 24)
        title(431, 530, "The stolen verse")
        link(888, 502)
        choices(433, 595)
    if k == 9:
        for x, y, w, h in [
            (20, 76, 823, 384),
            (856, 76, 405, 384),
            (406, 475, 855, 233),
        ]:
            rect(x, y, w, h, panel, 11)
            im = ImageOps.fit(room.crop((0, 120, 1600, 575)), (w - 18, h - 18))
            canvas.paste(im, (x + 9, y + 9))
            rect(x + 9, y + h - 116, w - 18, 107, "#784442")
            for j in range(4):
                rect(x + 9, y + h - 113 + 26 * j, w - 18, 2, "#95564a")
        for i, x in enumerate([268, 643, 1065]):
            d.ellipse((x - 74, 410, x + 74, 435), fill="#462736")
            person(i, x, 246, 192)
            if i < 2:
                bubble(i, x - 150, 103)
        badge(968, 174, "Dot overhears")
        rect(423, 497, 810, 187, panel, 13)
        link(441, 510)
        txt(1199, 534, "LOUNGE   /   3 CAST", 19, accent, "rm")
        choices(452, 579)
    common()
    save(name)
sheet("Sampler", names, 800, 450, 2, lambda n: Image.open(n + ".jpg"))
for k in [0, 7, 8]:
    panel, accent, R = {
        0: ("#25293d", "#62efce", 4),
        7: ("#103442", "#73ffe5", 5),
        8: ("#482541", "#ffbbbd", 20),
    }[k]
    canvas = Image.new("RGB", (1280, 720), "#151726")
    d = ImageDraw.Draw(canvas)
    if k == 0:
        stage(18, 85, 805, 482, 8)
        person(2, 419, 124, 436)
        badge(39, 109, "03   /   DOT")
        for i in range(2):
            stage(846, 85 + 245 * i, 414, 237, 9)
            person(i, 1050, 94 + i * 245, 220, True)
        rect(18, 582, 1242, 121, panel)
        txt(49, 641, "“They both asked me to keep the same secret.”", 31)
        badge(990, 623, "Cue playback")
    if k == 7:
        stage(0, 0, 1280, 720, 4)
        canvas = Image.blend(canvas, Image.new("RGB", canvas.size, "#092830"), 0.79)
        d = ImageDraw.Draw(canvas)
        for r in [210, 269, 316]:
            d.ellipse((435 - r, 382 - r, 435 + r, 382 + r), outline="#3b7674", width=3)
        for i, (x, y) in enumerate([(256, 190), (617, 190), (435, 443)]):
            d.line((x, y + 89, 435, 532), accent, 5)
        for i, (x, y) in enumerate([(256, 190), (617, 190), (435, 443)]):
            person(i, x, y, 178)
            badge(x - 100, y + 187, ["Mona", "Peel", "Dot"][i])
        rect(800, 118, 450, 532, panel, 12)
        title(831, 185, "Episode 03", 39)
        for i, t in enumerate(
            [
                "NUDGE     /     Ask Dot",
                "Dot confirmed the solo was cut.",
                "Mona + Peel      -18  to  -12",
                "Mona + Dot       +32  to  +37",
            ]
        ):
            txt(831, 269 + i * 63, t, 21)
        badge(831, 567, "Next episode")
    if k == 8:
        stage(0, 0, 1280, 720, 13)
        person(2, 643, 71, 438, True)
        rect(51, 488, 1178, 198, panel, R)
        title(91, 533, "Dot   /   Confessional", 27)
        txt(91, 605, "“They both asked me to keep the same secret.”", 32)
        badge(990, 589, "Continue")
    rect(0, 0, 1280, 63, panel)
    txt(30, 31, "EPISODE WRAP" if k == 7 else "CONFESSIONAL     /     CAM 03", 21)
    txt(1244, 31, "DAY 3     19:48     /     OFF AIR", 20, accent, "rm")
    save(names[k] + "After")
labels = {
    "01 Switchboard · Confessional": "SwitchboardAfter",
    "08 Radar · Episode wrap": "RadarAfter",
    "09 Encore · Confessional": "EncoreAfter",
}
sheet("After", list(labels), 800, 450, 1, lambda n: Image.open(labels[n] + ".jpg"))
