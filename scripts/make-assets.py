"""Generate the application's original trophy icon and four short PCM cues."""
import math
import struct
import wave
from pathlib import Path

from PIL import Image, ImageDraw

path = Path(__file__).resolve().parents[1] / "src" / "ClassroomScoreboard" / "Assets"
path.mkdir(parents=True, exist_ok=True)

image = Image.new("RGBA", (256, 256))
draw = ImageDraw.Draw(image)
draw.rounded_rectangle((9, 9, 247, 247), radius=55, fill="#3D306C", outline="#B9A4FF", width=8)
draw.ellipse((53, 79, 117, 145), outline="#FFCD66", width=13)
draw.ellipse((139, 79, 203, 145), outline="#FFCD66", width=13)
draw.rounded_rectangle((82, 64, 174, 151), radius=28, fill="#FFE394")
draw.rectangle((121, 140, 135, 174), fill="#FFE394")
draw.rounded_rectangle((98, 174, 158, 187), radius=6, fill="#FFE394")
draw.ellipse((119, 93, 137, 111), fill="#8D5A34")
image.save(path / "Scoreboard.ico", sizes=[(16, 16), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])

rate = 22050
for name, notes in {
    "AddPoints": [(660, 0.09), (880, 0.14)],
    "DeductPoints": [(395, 0.09), (290, 0.12)],
    "Undo": [(615, 0.08), (480, 0.10), (560, 0.09)],
    "Reset": [(440, 0.08), (555, 0.08), (440, 0.18)],
}.items():
    frames = bytearray()
    for frequency, seconds in notes:
        for index in range(int(rate * seconds)):
            time = index / rate
            envelope = min(1, time / 0.015, (seconds - time) / 0.045)
            phase = math.tau * frequency * time
            value = (math.sin(phase) + 0.12 * math.sin(2 * phase)) * envelope
            frames.extend(struct.pack("<h", int(value * 8000)))
    with wave.open(str(path / f"{name}.wav"), "wb") as output:
        output.setparams((1, 2, rate, 0, "NONE", "not compressed"))
        output.writeframes(frames)
