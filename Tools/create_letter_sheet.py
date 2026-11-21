"""Render the complete daughter letter used by the six-piece puzzle."""
from pathlib import Path
import random

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets/Resources/Demo/Memory/letter-sheet.png"
FONT = ROOT / "Tools/Ink-Regular.ttf"  # SIL OFL 1.1, see Assets/Resources/Typewriter/Font-License.txt
WIDTH, HEIGHT = 1600, 1040
rng = random.Random(1307)
image = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
draw = ImageDraw.Draw(image)

edge = []
for x in range(38, WIDTH - 37, 25):
    edge.append((x, 39 + rng.randint(-7, 7)))
for y in range(39, HEIGHT - 38, 25):
    edge.append((WIDTH - 40 + rng.randint(-7, 7), y))
for x in range(WIDTH - 40, 38, -25):
    edge.append((x, HEIGHT - 40 + rng.randint(-7, 7)))
for y in range(HEIGHT - 40, 39, -25):
    edge.append((40 + rng.randint(-7, 7), y))

paper = (232, 222, 199, 255)
ink = (57, 49, 42, 255)
draw.polygon(edge, fill=paper)
draw.line(edge + edge[:1], fill=(130, 117, 99, 255), width=2)
for _ in range(8000):
    x, y = rng.randrange(75, WIDTH - 75), rng.randrange(75, HEIGHT - 75)
    n = rng.randint(-12, 10)
    draw.point((x, y), fill=tuple(max(0, min(255, v + n)) for v in paper[:3]) + (255,))

draw.line((126, 90, 126, HEIGHT - 90), fill=(166, 128, 115, 210), width=2)
font = ImageFont.truetype(str(FONT), 78)
for text, position in [
    ("Папа,", (185, 111)),
    ("я оставила свет", (190, 326)),
    ("у окна.", (925, 326)),
    ("Я буду", (190, 660)),
    ("ждать тебя.", (800, 660)),
]:
    draw.text(position, text, font=font, fill=ink)

# Faint fold and water marks make the blank fragments recognisable without
# adding narrative text or hiding the exact letter words.
draw.arc((1180, 85, 1480, 350), 8, 305, fill=(163, 149, 125, 62), width=4)
draw.arc((1190, 100, 1460, 334), 8, 305, fill=(163, 149, 125, 45), width=2)
for centre, radius in [((1190, 815), 43), ((1270, 865), 23), ((1370, 780), 32)]:
    for n in range(3):
        r = radius + n * 8
        draw.arc((centre[0] - r, centre[1] - r, centre[0] + r, centre[1] + r),
                 28, 265, fill=(160, 144, 119, 42), width=3)

OUTPUT.parent.mkdir(parents=True, exist_ok=True)
image.save(OUTPUT)
print(OUTPUT)
