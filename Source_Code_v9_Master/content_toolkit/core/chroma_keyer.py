# -*- coding: utf-8 -*-
"""
Chroma Keyer: Fast, high-accuracy magenta (#FF00FF) keyer.
Extracts clean PNGs with alpha transparency, despill, and border autocrop.
"""
import os
import glob
import numpy as np
from PIL import Image

KEY_HI = 40.0
KEY_LO = -15.0

def magentaness(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return np.minimum(r, b) - g

def key_image(src_path, dst_path, pad=10):
    with Image.open(src_path) as source:
        im = source.convert("RGBA")
    rgba = np.asarray(im).astype(float)
    a = rgba[..., :3]
    W, H = im.size

    mg = magentaness(a)
    sat = a.max(axis=2) - a.min(axis=2)

    # Measure background magenta color
    ring = np.concatenate([a[0], a[-1], a[:, 0], a[:, -1]])
    ring_mg = magentaness(ring.astype(float))
    bg_mask = ring_mg > KEY_HI
    if bg_mask.any():
        B = np.median(ring[bg_mask], axis=0)
    else:
        B = np.array([255., 0., 255.])

    bg_sat = max(float(B.max() - B.min()), 50.0)
    sat_hi = 0.85 * bg_sat
    sat_lo = 0.45 * bg_sat

    # Alpha solving
    denom = max(magentaness(B[None, None, :])[0, 0], 1.0)
    alpha_mg = np.clip(1.0 - (mg / denom), 0.0, 1.0)

    # Saturation gating
    alpha_sat = np.clip((sat_hi - sat) / max(sat_hi - sat_lo, 1.0), 0.0, 1.0)
    alpha = np.maximum(alpha_mg, alpha_sat)

    alpha[mg >= KEY_HI] = 0.0
    alpha[mg <= KEY_LO] = 1.0

    # Despill magenta from border pixels
    F = a.copy()
    diff = F[..., [0, 2]] - F[..., 1:2]
    excess = np.maximum(diff, 0.0).min(axis=2)
    edge_excess = excess * (1.0 - alpha)
    F[..., 0] -= edge_excess
    F[..., 2] -= edge_excess

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., :3] = np.clip(F, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * rgba[..., 3], 0, 255).astype(np.uint8)

    res = Image.fromarray(out, mode="RGBA")
    
    # Auto crop to bounding box
    bbox = res.getbbox()
    if bbox:
        bbox = (
            max(0, bbox[0] - pad),
            max(0, bbox[1] - pad),
            min(W, bbox[2] + pad),
            min(H, bbox[3] + pad)
        )
        res = res.crop(bbox)

    os.makedirs(os.path.dirname(os.path.abspath(dst_path)), exist_ok=True)
    res.save(dst_path, "PNG")
    return dst_path

def batch_key_dir(src_dir, dst_dir):
    os.makedirs(dst_dir, exist_ok=True)
    files = glob.glob(os.path.join(src_dir, "*.*"))
    results = []
    for f in files:
        if f.lower().endswith((".jpg", ".jpeg", ".png", ".webp")):
            name = os.path.splitext(os.path.basename(f))[0]
            out = os.path.join(dst_dir, f"{name}.png")
            key_image(f, out)
            results.append(out)
    return results

if __name__ == "__main__":
    import sys
    if len(sys.argv) >= 3:
        batch_key_dir(sys.argv[1], sys.argv[2])
