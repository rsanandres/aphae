"""Rebuild the original place sounds with Python 3, NumPy and SciPy. No samples."""
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve

OUT = Path(__file__).resolve().parents[1] / "Assets/Aphae/Resources/Places"
OUT.mkdir(exist_ok=True)
RATE = 22050
rng = np.random.default_rng(931)
tau = 2 * np.pi


def clock(seconds):
    return np.arange(round(seconds * RATE)) / RATE


def band(t, centre, width):
    # Filtering a periodic spectrum gives continuous air across the loop point.
    f = np.fft.rfftfreq(len(t), 1 / RATE)
    spectrum = np.exp(-.5 * ((f - centre) / width) ** 2)
    spectrum[f < 45] = 0
    y = np.fft.irfft(spectrum * np.fft.rfft(rng.normal(size=len(t))), len(t))
    return y / np.std(y)


def strike(hz, decay, attack=.004, glide=0):
    t = clock(7 * decay)
    return (np.sin(tau * t * (hz + glide * t)) *
            (1 - np.exp(-t / attack)) * np.exp(-t / decay))


def add(y, start, sound):
    # Wrap tails, including reflections, into the head.
    indices = (round(start * RATE) + np.arange(len(sound))) % len(y)
    np.add.at(y, indices, sound)


def piano(note):
    # Felt hammer, stretched partials, two slightly detuned strings and a soundboard.
    hz = 440 * 2 ** ((note - 69) / 12)
    y = clock(5) * 0
    for i, weight in enumerate([1, .67, .24, .19, .08, .045, .03], 1):
        for ratio in [1, 1.0017]:
            f = hz * i * np.sqrt(1 + .00014 * i**2) * ratio
            add(y, 0, weight * strike(f, .69 / i**.6, .006))
    t = clock(.1)
    add(y, 0, .17 * band(t, 610, 440) * np.exp(-t / .016))
    t = clock(1.2)
    room = band(t, 950, 870) * np.exp(-t / .24)
    return y + .005 * fftconvolve(y, room)[:len(y)]


def write(name, y, bed=False):
    if bed:
        y = .054 * y / np.std(y)
        # Put the join in a quiet patch with a small slope, without a fade to silence.
        cost = abs(y) + 2 * abs(np.diff(y, prepend=y[-1]))
        y = np.roll(y, -np.argmin(cost[:RATE]))
    else:
        ramp = np.linspace(0, 1, round(.005 * RATE))
        y[:len(ramp)] *= ramp
        y[-len(ramp):] *= ramp[::-1]
        y *= .65 / max(abs(y))
    assert max(abs(y)) < .95
    wavfile.write(OUT / (name + ".wav"), RATE, np.round(y * 32767).astype("<i2"))


def air(seconds, low, high):
    t = clock(seconds)
    phase = tau * t / seconds
    return (band(t, low, low * .45) * (1 + .24 * np.sin(phase * 2)) +
            band(t, high, high * .48) * (.28 + .1 * np.cos(phase * 5)))


def taps(pitches):
    y = clock(1) * 0
    for i, hz in enumerate(pitches):
        start = i * .108 + rng.uniform(0, .045)
        add(y, start, strike(hz, .025))
        add(y, start, .36 * strike(hz * 3.1, .012))
        t = clock(.05)
        add(y, start, .35 * band(t, 2300, 900) * np.exp(-t / .009))
    return y


# Studio ventilation and the distant movement of traffic behind glass.
y = air(23, 143, 850)
t = clock(23)
for i, hz in enumerate([245, 395, 590]):
    y += band(t, hz, 90) * (.5 + .5 * np.cos(tau * t / 23 + i * .67)) ** 6
y += .3 * band(t, 119, 1.5)
write("studio", y, True)
write("keys", taps([335, 280, 410, 345, 290, 235])[:int(.85 * RATE)])
y = clock(.98) * 0
for hz, weight in [(1190, 1), (2770, .4), (610, .7)]:
    add(y, .04, weight * strike(hz, .112))
add(y, .28, .55 * strike(1380, .078))
write("cup", y)

# Velvet, a few widely separated voicings heard from the back of the room.
y = air(31, 172, 560)
for start, note, level in [(1.7, 48, 1), (1.82, 55, .7), (2.1, 63, .66),
                           (4.4, 65, .56), (5.25, 62, .52), (13.4, 44, .9),
                           (13.49, 55, .6), (13.6, 60, .7), (21, 53, .75),
                           (21.22, 60, .5), (22.55, 67, .45), (24, 63, .6)]:
    add(y, start, 2.5 * level * piano(note))
write("velvet", y, True)
y = clock(3.4) * 0
for start, note in [(0, 51), (.11, 58), (.28, 65), (.75, 67)]:
    add(y, start, piano(note)[:int(2.6 * RATE)])
write("piano", y)

# Arcade fans and distant cabinet attract sounds.
y = air(19, 104, 480) + .52 * band(clock(19), 238, 8)
for start, hz in [(1, 392), (7, 523), (12, 294), (16, 440)]:
    for i, ratio in enumerate([1, 1.5, 2]):
        add(y, start + .155 * i, 1.25 * strike(hz * ratio, .093, .012))
write("arcade", y, True)
y = clock(.65) * 0
for i, hz in enumerate([440, 659, 880, 1109]):
    add(y, i * .066, strike(hz, .054) + .19 * strike(hz * 3, .054))
write("credit", y)
write("puck", taps([740, 460, 680])[:int(.46 * RATE)])

# Wavelets against tile and rising bubble resonances.
t = clock(21)
y = air(21, 280, 1500)
y *= 1 + .37 * np.sin(6 * tau * t / 21) + .2 * np.cos(9 * tau * t / 21)
for start in rng.uniform(0, 21, 175):
    add(y, start, rng.uniform(.3, 1.6) * strike(rng.uniform(380, 1650), .036, .006, 1400))
write("pool", y, True)
t = clock(1.15)
y = (.3 * band(t, 560, 380) + .19 * band(t, 2900, 1600)) * np.exp(-t / .18)
for start in rng.uniform(0, .62, 65):
    add(y, start, .33 * strike(rng.uniform(400, 1800), .026, .004, 3300))
write("splash", y)

# Story room, soft rain above a writer's table.
t = clock(25)
y = air(25, 195, 1300) + .58 * band(t, 2400, 1200)
for start in rng.uniform(0, 25, 820):
    add(y, start, rng.uniform(.3, 2) * strike(rng.uniform(630, 3100), .014))
write("story_room", y, True)
t = clock(.65)
y = band(t, 2800, 1650) * np.exp(-((t - .12) / .06) ** 2) * (.5 + .4 * np.sin(134 * t))
add(y, .2, 2 * strike(290, .03))
add(y, .24, strike(760, .024))
write("card", y)
