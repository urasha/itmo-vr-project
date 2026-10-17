"""Original project audio: deterministic mono radio hiss and a seamless 640 Hz service tone."""
import math
from pathlib import Path
import random
import struct
import wave


def main():
    folder = Path(__file__).resolve().parent.parent / "Assets/Game/Art/Antenna"
    folder.mkdir(parents=True, exist_ok=True)
    rate = 22050
    rng = random.Random(3103)
    for name in ("Radio noise", "Service tone"):
        samples = []
        for i in range(rate):
            value = (rng.uniform(-1, 1) * 0.30 if name == "Radio noise"
                     else math.sin(2 * math.pi * 640 * i / rate) * 0.55)
            samples.append(int(value * 32767))
        with wave.open(str(folder / (name + ".wav")), "wb") as output:
            output.setnchannels(1)
            output.setsampwidth(2)
            output.setframerate(rate)
            output.writeframes(struct.pack("<" + str(rate) + "h", *samples))


if __name__ == "__main__":
    main()
