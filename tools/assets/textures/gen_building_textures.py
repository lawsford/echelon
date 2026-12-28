"""Deterministic Procedural PBR Architectural Texture Generator (Python + NumPy, zero PIL required).

Generates crisp, seamless 512x512 Albedo + Normal + Roughness PNG textures for Echelon's
9 Central European reference buildings:
- limestone_facade (weathered ashlar stone + mortar joints)
- plaster_warm (warm European stucco/limestone)
- plaster_white (clean 2020s modern white facade)
- red_brick (running-bond historic European brick)
- concrete_panel (post-war precast slab seams & subtle rain wear)
- glass_curtain (2020s reflective dark blue-green glass curtain wall + aluminum mullions)
- wood_slat (warm cedar horizontal architectural slats)
- terracotta_roof (curved overlapping clay roof tiles)
- slate_mansard (standing-seam zinc/slate roofing)
- gravel_roof (flat commercial tar/gravel rooftop)
- solar_panel (2020s photovoltaic blue-black grid)
- sidewalk_asphalt (urban paving/asphalt + subtle grime)
"""

import argparse
import os
import struct
import zlib
import numpy as np


def save_png_rgb(path: str, rgb_float: np.ndarray):
    """Writes an (H, W, 3) float32/float64 array in [0,1] to a valid RGB PNG using stdlib zlib."""
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    img = np.clip(rgb_float * 255.0, 0, 255).astype(np.uint8)
    h, w, _ = img.shape
    raw = b"".join(b"\x00" + img[y].tobytes() for y in range(h))

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


def save_png_gray(path: str, gray_float: np.ndarray):
    g = np.clip(gray_float, 0.0, 1.0)
    save_png_rgb(path, np.stack([g, g, g], axis=-1))


def height_to_normal(height: np.ndarray, strength: float = 2.5) -> np.ndarray:
    """Converts a seamless tiling height field [0,1] into an OpenGL tangent-space normal map."""
    gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    gy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nx = -gx
    ny = -gy
    nz = np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    return np.stack([nx * inv_len * 0.5 + 0.5, ny * inv_len * 0.5 + 0.5, nz * inv_len * 0.5 + 0.5], axis=-1)


def tile_noise(size: int, scale: int, seed: int) -> np.ndarray:
    """Seamless periodic value noise on a (size, size) grid."""
    rng = np.random.default_rng(seed)
    grid = rng.random((scale, scale), dtype=np.float64)
    y = np.linspace(0, scale, size, endpoint=False)
    x = np.linspace(0, scale, size, endpoint=False)
    yi = np.floor(y).astype(int) % scale
    xi = np.floor(x).astype(int) % scale
    yf = (y - np.floor(y))[:, None]
    xf = (x - np.floor(x))[None, :]
    u = xf * xf * (3.0 - 2.0 * xf)
    v = yf * yf * (3.0 - 2.0 * yf)

    c00 = grid[yi[:, None], xi[None, :]]
    c10 = grid[yi[:, None], (xi[None, :] + 1) % scale]
    c01 = grid[(yi[:, None] + 1) % scale, xi[None, :]]
    c11 = grid[(yi[:, None] + 1) % scale, (xi[None, :] + 1) % scale]
    return (c00 * (1 - u) + c10 * u) * (1 - v) + (c01 * (1 - u) + c11 * u) * v


def fbm_tile(size: int, seed: int) -> np.ndarray:
    return (0.50 * tile_noise(size, 4, seed)
            + 0.28 * tile_noise(size, 8, seed + 17)
            + 0.14 * tile_noise(size, 16, seed + 31)
            + 0.08 * tile_noise(size, 32, seed + 53))


def make_brick_or_stone(size: int, rows: int, cols: int, base_rgb: tuple, mortar_rgb: tuple,
                        variation: float, mortar_w: float, seed: int):
    y = np.linspace(0, rows, size, endpoint=False)[:, None]
    x = np.linspace(0, cols, size, endpoint=False)[None, :]
    row_id = np.floor(y).astype(int)
    x_shift = x + (row_id % 2) * 0.5
    col_id = np.floor(x_shift).astype(int) % cols

    fy = y - np.floor(y)
    fx = x_shift - np.floor(x_shift)

    is_mortar = (fy < mortar_w) | (fy > 1.0 - mortar_w) | (fx < mortar_w * (cols / rows)) | (fx > 1.0 - mortar_w * (cols / rows))

    rng = np.random.default_rng(seed)
    cell_var = rng.uniform(-variation, variation, size=(rows, cols))
    per_cell = cell_var[row_id % rows, col_id]
    grime = (fbm_tile(size, seed + 99) - 0.5) * 0.12

    albedo = np.zeros((size, size, 3), dtype=np.float64)
    for c in range(3):
        albedo[:, :, c] = np.where(is_mortar, mortar_rgb[c] + grime * 0.5, base_rgb[c] + per_cell + grime)

    height = np.where(is_mortar, 0.20, 0.78 + per_cell * 0.3 + grime * 0.4)
    rough = np.where(is_mortar, 0.94, 0.80 + grime * 0.4)
    return albedo, height_to_normal(height, 3.2), rough


def make_glass_curtain(size: int):
    """Crisp 2020s dark reflective glass curtain wall with metallic aluminum mullions."""
    rows, cols = 4, 8
    y = np.linspace(0, rows, size, endpoint=False)[:, None]
    x = np.linspace(0, cols, size, endpoint=False)[None, :]
    fy = y - np.floor(y)
    fx = x - np.floor(x)

    # Thick horizontal spandrel floor slab band + crisp vertical mullions
    is_spandrel = (fy < 0.22)
    is_mullion = (fx < 0.06) | (fx > 0.94) | (fy < 0.25)
    interior_var = tile_noise(size, 8, 701)

    albedo = np.zeros((size, size, 3), dtype=np.float64)
    glass_col = (0.24, 0.38, 0.46)
    spandrel_col = (0.33, 0.43, 0.49)
    mullion_col = (0.56, 0.61, 0.64)

    for c in range(3):
        pane = glass_col[c] + (interior_var - 0.5) * 0.06 + (1.0 - fy) * 0.04
        val = np.where(is_spandrel, spandrel_col[c], pane)
        val = np.where(is_mullion & (~is_spandrel), mullion_col[c], val)
        albedo[:, :, c] = val

    height = np.where(is_mullion, 0.85, np.where(is_spandrel, 0.55, 0.35))
    rough = np.where(is_mullion, 0.38, np.where(is_spandrel, 0.30, 0.09))
    return albedo, height_to_normal(height, 2.2), rough


def make_terracotta_roof(size: int):
    rows, cols = 16, 20
    y = np.linspace(0, rows, size, endpoint=False)[:, None]
    x = np.linspace(0, cols, size, endpoint=False)[None, :]
    fy = y - np.floor(y)
    fx = x - np.floor(x)
    row_id = np.floor(y).astype(int) % rows
    col_id = np.floor(x).astype(int) % cols

    rng = np.random.default_rng(404)
    tile_var = rng.uniform(-0.07, 0.07, size=(rows, cols))[row_id, col_id]
    grime = (fbm_tile(size, 411) - 0.5) * 0.10

    ridge = np.sin(fx * np.pi)
    overlap_shadow = np.where(fy < 0.14, -0.10, 0.0)
    base = (0.58, 0.32, 0.21)

    albedo = np.zeros((size, size, 3), dtype=np.float64)
    for c in range(3):
        albedo[:, :, c] = base[c] + tile_var + grime + overlap_shadow + (ridge - 0.5) * 0.05

    height = 0.35 + 0.45 * ridge * (0.6 + 0.4 * fy)
    rough = 0.78 + grime * 0.3
    return albedo, height_to_normal(height, 3.8), rough


def make_slate_mansard(size: int):
    cols = 12
    x = np.linspace(0, cols, size, endpoint=False)[None, :]
    fx = x - np.floor(x)
    seam = (fx < 0.07) | (fx > 0.93)
    grime = (fbm_tile(size, 502) - 0.5) * 0.09
    base = (0.34, 0.38, 0.42)

    albedo = np.zeros((size, size, 3), dtype=np.float64)
    for c in range(3):
        albedo[:, :, c] = np.where(seam, base[c] * 0.72, base[c] + grime)
    height = np.where(seam, 0.85, 0.45 + grime * 0.2)
    rough = np.where(seam, 0.45, 0.55 + grime * 0.3)
    return albedo, height_to_normal(height, 3.0), rough


def make_wood_slat(size: int):
    rows = 24
    y = np.linspace(0, rows, size, endpoint=False)[:, None]
    fy = y - np.floor(y)
    gap = fy < 0.12
    grain = (fbm_tile(size, 603) - 0.5) * 0.09
    base = (0.52, 0.36, 0.21)

    albedo = np.zeros((size, size, 3), dtype=np.float64)
    for c in range(3):
        albedo[:, :, c] = np.where(gap, base[c] * 0.42, base[c] + grain)
    height = np.where(gap, 0.20, 0.75 + grain * 0.2)
    rough = np.where(gap, 0.90, 0.68 + grain * 0.2)
    return albedo, height_to_normal(height, 2.8), rough


def make_solar_panel(size: int):
    rows, cols = 6, 4
    y = np.linspace(0, rows, size, endpoint=False)[:, None]
    x = np.linspace(0, cols, size, endpoint=False)[None, :]
    fy = y - np.floor(y)
    fx = x - np.floor(x)
    frame = (fy < 0.06) | (fy > 0.94) | (fx < 0.06) | (fx > 0.94)
    sub_grid = ((fy * 4.0) % 1.0 < 0.04) | ((fx * 2.0) % 1.0 < 0.04)

    albedo = np.zeros((size, size, 3), dtype=np.float64)
    cell = (0.08, 0.14, 0.24)
    silver = (0.62, 0.65, 0.68)
    for c in range(3):
        val = np.where(sub_grid, cell[c] + 0.08, cell[c])
        albedo[:, :, c] = np.where(frame, silver[c], val)
    height = np.where(frame, 0.80, 0.40)
    rough = np.where(frame, 0.35, 0.12)
    return albedo, height_to_normal(height, 2.0), rough


def make_flat_weathered(size: int, base_rgb: tuple, noise_amp: float, rough_base: float, seed: int):
    n = fbm_tile(size, seed) - 0.5
    fine = (tile_noise(size, 64, seed + 7) - 0.5) * 0.5
    albedo = np.zeros((size, size, 3), dtype=np.float64)
    for c in range(3):
        albedo[:, :, c] = base_rgb[c] + n * noise_amp + fine * (noise_amp * 0.35)
    height = 0.5 + n * 0.4 + fine * 0.15
    rough = rough_base + n * 0.15
    return albedo, height_to_normal(height, 1.8), rough


def write_pbr_set(out_dir: str, name: str, albedo: np.ndarray, normal: np.ndarray, rough: np.ndarray):
    save_png_rgb(os.path.join(out_dir, f"{name}_albedo.png"), albedo)
    save_png_rgb(os.path.join(out_dir, f"{name}_normal.png"), normal)
    save_png_gray(os.path.join(out_dir, f"{name}_rough.png"), rough)
    print(f"[TEX-GEN] Built PBR set: {name}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--size", type=int, default=512)
    args = parser.parse_args()
    s = args.size

    write_pbr_set(args.out_dir, "limestone_facade", *make_brick_or_stone(s, 10, 5, (0.72, 0.68, 0.60), (0.54, 0.50, 0.44), 0.045, 0.035, 101))
    write_pbr_set(args.out_dir, "plaster_warm", *make_flat_weathered(s, (0.76, 0.67, 0.55), 0.10, 0.82, 102))
    write_pbr_set(args.out_dir, "plaster_white", *make_flat_weathered(s, (0.84, 0.83, 0.80), 0.07, 0.78, 103))
    write_pbr_set(args.out_dir, "red_brick", *make_brick_or_stone(s, 22, 10, (0.52, 0.28, 0.21), (0.45, 0.42, 0.38), 0.07, 0.06, 104))
    write_pbr_set(args.out_dir, "concrete_panel", *make_brick_or_stone(s, 6, 4, (0.64, 0.63, 0.59), (0.42, 0.41, 0.39), 0.04, 0.025, 105))
    write_pbr_set(args.out_dir, "glass_curtain", *make_glass_curtain(s))
    write_pbr_set(args.out_dir, "wood_slat", *make_wood_slat(s))
    write_pbr_set(args.out_dir, "terracotta_roof", *make_terracotta_roof(s))
    write_pbr_set(args.out_dir, "slate_mansard", *make_slate_mansard(s))
    write_pbr_set(args.out_dir, "gravel_roof", *make_flat_weathered(s, (0.36, 0.37, 0.38), 0.16, 0.90, 106))
    write_pbr_set(args.out_dir, "solar_panel", *make_solar_panel(s))
    write_pbr_set(args.out_dir, "sidewalk_asphalt", *make_brick_or_stone(s, 8, 8, (0.50, 0.50, 0.49), (0.36, 0.36, 0.36), 0.04, 0.03, 107))


if __name__ == "__main__":
    main()
