"""Generate the GameClear application icon (no third-party art assets)."""
from pathlib import Path
from PIL import Image, ImageDraw

SIZE = 1024
canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))

# Diagonal mint -> cyan gradient.
grad = Image.new("RGBA", (SIZE, SIZE))
gp = grad.load()
start = (107, 255, 208)
end = (22, 189, 214)
for y in range(SIZE):
    for x in range(SIZE):
        t = min(1.0, max(0.0, (x + y) / (2 * SIZE - 2)))
        gp[x, y] = tuple(int(start[i] * (1 - t) + end[i] * t) for i in range(3)) + (255,)

mask = Image.new("L", (SIZE, SIZE), 0)
md = ImageDraw.Draw(mask)
pad = 34
md.rounded_rectangle((pad, pad, SIZE - pad, SIZE - pad), radius=260, fill=255)
canvas.paste(grad, (0, 0), mask)

draw = ImageDraw.Draw(canvas)
bolt = [(592, 162), (264, 553), (453, 553), (392, 876), (770, 443), (553, 443)]
draw.polygon(bolt, fill=(6, 32, 27, 255))

out = Path(__file__).resolve().parent.parent / "GameClear.App" / "Assets" / "app.ico"
out.parent.mkdir(parents=True, exist_ok=True)
canvas.save(out, format="ICO", sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)])
print(out)
