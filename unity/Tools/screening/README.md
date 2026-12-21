# Screening cart and cards

From the repository root, with Blender 5.3.1 and librsvg on the path, run

```sh
blender -b --factory-startup --python-exit-code 1 -P unity/Tools/screening/build.py
rsvg-convert unity/Tools/screening/Cards.svg -o unity/Assets/Aphae/Resources/Screening/Cards.png
```

[build.py](build.py) builds [ScreeningCart.blend](ScreeningCart.blend) from
the wheels up, including the deck, tapes, CRT, colour bars and antenna.
It opens the five [cast sources](../velvet-cast) one at a time, adds the
cart, poses the body, head and arms and renders Watch and Away at 640 × 480
with transparency. The source cast files stay unchanged. The poses are in
the script. The game loads these ten stills on the Last time card.

[Cards.svg](Cards.svg) contains the Last time, week board and verdict
backgrounds at double resolution. Unity adds the lettering, buttons and
images. The board uses the existing venue photos with cast portraits, or
a station still for an action. The verdict uses the existing audience marks.
No grade or reply is painted into an image.
