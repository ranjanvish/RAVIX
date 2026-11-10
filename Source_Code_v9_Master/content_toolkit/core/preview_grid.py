# -*- coding: utf-8 -*-
"""
Preview Grid: Generates a single visual contact sheet (storyboard collage)
of all scenes in < 3 seconds so the user can approve visuals before rendering.
"""
import os
import glob
from PIL import Image, ImageDraw, ImageFont

W_FRAME, H_FRAME = 360, 640  # 9:16 aspect preview size
BG_COLOR = (241, 233, 216)   # Vox warm paper background
GRID_COLOR = (220, 210, 195)
TEXT_COLOR = (42, 36, 32)

def generate_preview_grid(elements_dir, out_path="preview_grid.jpg", cols=5):
    """
    Stitches thumbnails of available keyed assets or scene mockups into a grid.
    """
    pngs = sorted(glob.glob(os.path.join(elements_dir, "*.png")))
    if not pngs:
        print("No PNG elements found for preview grid.")
        return None

    n = len(pngs)
    rows = (n + cols - 1) // cols
    
    sheet_w = cols * W_FRAME + (cols + 1) * 20
    sheet_h = rows * H_FRAME + (rows + 1) * 40
    
    sheet = Image.new("RGB", (sheet_w, sheet_h), (25, 25, 30))
    draw = ImageDraw.Draw(sheet)
    
    # Try loading font
    font = None
    try:
        font = ImageFont.truetype("Nirmala.ttf", 22)
    except Exception:
        font = ImageFont.load_default()

    for idx, png_path in enumerate(pngs):
        r = idx // cols
        c = idx % cols
        
        x = 20 + c * (W_FRAME + 20)
        y = 20 + r * (H_FRAME + 40)
        
        # Draw 9:16 frame card
        card = Image.new("RGBA", (W_FRAME, H_FRAME), BG_COLOR + (255,))
        card_draw = ImageDraw.Draw(card)
        
        # Draw paper grid
        for gx in range(0, W_FRAME, 40):
            card_draw.line([(gx, 0), (gx, H_FRAME)], fill=GRID_COLOR, width=1)
        for gy in range(0, H_FRAME, 40):
            card_draw.line([(0, gy), (W_FRAME, gy)], fill=GRID_COLOR, width=1)
            
        # Paste element centered
        elem = Image.open(png_path).convert("RGBA")
        elem.thumbnail((int(W_FRAME * 0.8), int(H_FRAME * 0.5)), Image.Resampling.LANCZOS)
        
        ex = (W_FRAME - elem.width) // 2
        ey = (H_FRAME - elem.height) // 2
        
        # Soft shadow
        shadow = Image.new("RGBA", elem.size, (0, 0, 0, 50))
        card.paste(shadow, (ex + 6, ey + 8), elem)
        card.paste(elem, (ex, ey), elem)
        
        sheet.paste(card.convert("RGB"), (x, y))
        
        # Label below
        base_name = os.path.splitext(os.path.basename(png_path))[0]
        label_text = f"Scene {idx+1}: {base_name[:18]}"
        draw.text((x + 5, y + H_FRAME + 8), label_text, fill=(240, 240, 240), font=font)

    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    sheet.save(out_path, quality=92)
    print(f"Preview grid saved: {out_path} ({n} scenes)")
    return out_path

if __name__ == "__main__":
    import sys
    el_dir = sys.argv[1] if len(sys.argv) > 1 else "elements/cut"
    generate_preview_grid(el_dir)
