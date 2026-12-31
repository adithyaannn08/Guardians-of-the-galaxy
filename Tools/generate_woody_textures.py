"""Generate the original, tileable Woody textures used by Driftwake (requires NumPy and Pillow)."""
from pathlib import Path
import numpy as np
from PIL import Image

SIZE = 512
OUT = Path(__file__).resolve().parents[1] / "Assets/Driftwake/Textures"
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(618)
y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE


def noise(nx, ny):
    grid = rng.random((ny, nx))
    gx, gy = x * nx, y * ny
    ix, iy = gx.astype(int), gy.astype(int)
    fx, fy = gx - ix, gy - iy
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    return ((1 - fy) * ((1 - fx) * grid[iy % ny, ix % nx] + fx * grid[iy % ny, (ix + 1) % nx])
            + fy * ((1 - fx) * grid[(iy + 1) % ny, ix % nx] + fx * grid[(iy + 1) % ny, (ix + 1) % nx]))


def save(name, rgb):
    Image.fromarray(np.uint8(np.clip(rgb, 0, 255)), "RGB").save(OUT / (name + ".png"))


warp = noise(9, 5) * .045 + noise(30, 12) * .012
grooves = (.5 + .5 * np.cos(2 * np.pi * (x * 31 + warp * 31))) ** 9
grain = .48 * noise(90, 18) + .28 * noise(180, 50) + .24 * noise(35, 7)
tone = np.clip(.35 + .65 * grain - .43 * grooves, 0, 1)
save("WoodyBark", np.stack([42 + 112 * tone, 23 + 76 * tone, 12 + 42 * tone], axis=-1))

radius = np.sqrt(((x - .5) * 1.02) ** 2 + ((y - .5) * .94) ** 2)
rings = (.5 + .5 * np.cos(2 * np.pi * (radius * 30 + noise(10, 10) * .33))) ** 5
tone = .58 + .22 * noise(65, 65) - .38 * rings
save("WoodyRings", np.stack([78 + 120 * tone, 42 + 86 * tone, 20 + 49 * tone], axis=-1))

leaf = .55 * noise(20, 20) + .30 * noise(55, 55) + .15 * noise(130, 130)
save("WoodyLeaves", np.stack([34 + 53 * leaf, 74 + 91 * leaf, 19 + 33 * leaf], axis=-1))
