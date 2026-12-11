"""Makes the wayside-shrine sample mod's bell (docs/mods/wayside-shrine/sound/bell.wav; docs/MODS.md "sound").

The bell is synthesised here from numbers alone, so the sample holds no recording of anyone's:

* sound/bell.wav, 3 seconds, 22050 Hz mono: a small hand bell struck once (the partials of a bell, each fading at its own rate).

The sample's picture, pictures/shrine.png, is not made here: it is painted art (art: Arkana Mechanika Studios).

Run with the project's Python (no packages needed):

    tools/python/Scripts/python.exe -I -B tools/samples/wayside_shrine_bell.py docs/mods/wayside-shrine

The output is the same on every run, so the file in the repository can be made again and compared.
"""

import math
import os
import struct
import sys
import wave


# ---- the bell -------------------------------------------------------------------------------------------------------------

def bell(path, rate=22050, seconds=3.0):
    """A small hand bell: a bell's partials (hum, prime, tierce, quint, nominal and above), each fading at its own rate."""
    base = 784.0  # the bell's prime, about G5
    partials = [  # (ratio to the prime, loudness, how fast it fades)
        (0.5, 0.30, 1.4), (1.0, 0.55, 1.9), (1.19, 0.32, 2.6), (1.5, 0.18, 3.2),
        (2.0, 0.40, 3.0), (2.52, 0.16, 4.5), (2.66, 0.12, 5.0), (3.01, 0.10, 6.0), (4.17, 0.06, 8.0),
    ]
    frames = int(rate * seconds)
    samples = bytearray()
    for i in range(frames):
        t = i / rate
        # a short strike: a few milliseconds' attack
        attack = min(1.0, t / 0.004)
        value = sum(loud * math.exp(-fade * t) * math.sin(2 * math.pi * base * ratio * t) for ratio, loud, fade in partials)
        # the end faded to silence so the file does not click
        tail = min(1.0, (seconds - t) / 0.2)
        samples.extend(struct.pack("<h", int(max(-1.0, min(1.0, value * attack * tail * 0.6)) * 32767)))
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(bytes(samples))


def main():
    mod = sys.argv[1] if len(sys.argv) > 1 else os.path.join("docs", "mods", "wayside-shrine")
    os.makedirs(os.path.join(mod, "sound"), exist_ok=True)
    bell(os.path.join(mod, "sound", "bell.wav"))
    print("wrote", os.path.join(mod, "sound", "bell.wav"))


if __name__ == "__main__":
    main()
