# File: video_pipeline.py
# Dual-Track Autonomous Video Pipeline (Low Laptop Load: Forced Alignment + Auto-Cutout + Elastic Sync + SFX)
import hashlib
import os
import json
import subprocess
import urllib.request
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from content_toolkit.ravix_content import (
    parse_script_to_lines, generate_preview_grid, match_local_asset,
    suggest_sfx_events, format_flow_prompt, key_image,
)

# ── Background-removal session singleton (avoids 645 ms ONNX reload per image) ─
_REMBG_SESSION = None
_REMBG_SESSION_NAME = None

# ── SHA-256 disk cache for cutout results ───────────────────────────────────────
_CUTOUT_CACHE_DIR = Path(__file__).resolve().parent / "Data" / "cutout_cache"


def _get_rembg_session(session_name="u2netp"):
    """Return a cached rembg InferenceSession, creating it only once per model name.

    Saves ~645 ms per image by reusing the ONNX session across calls instead of
    calling new_session() inside every remove_bg_cutout() invocation.
    """
    global _REMBG_SESSION, _REMBG_SESSION_NAME
    if _REMBG_SESSION is None or _REMBG_SESSION_NAME != session_name:
        from rembg import new_session
        # Point U2NET_HOME so rembg reuses the already-downloaded ONNX file
        # and skips any HuggingFace re-download at startup.
        model_dir = Path(__file__).resolve().parent / "RAVIX AI Models" / "Rembg-Cutout"
        if model_dir.is_dir():
            os.environ.setdefault("U2NET_HOME", str(model_dir))
        _REMBG_SESSION = new_session(session_name)
        _REMBG_SESSION_NAME = session_name
    return _REMBG_SESSION


def _cached_cutout(input_img: str, output_png: str):
    """Copy the cached PNG to *output_png* when the input SHA-256 is known.

    Returns *output_png* on a cache hit, None on a miss.
    """
    _CUTOUT_CACHE_DIR.mkdir(parents=True, exist_ok=True)
    try:
        digest = hashlib.sha256(Path(input_img).read_bytes()).hexdigest()
    except OSError:
        return None
    cached = _CUTOUT_CACHE_DIR / (digest + ".png")
    if cached.exists():
        import shutil
        shutil.copy2(cached, output_png)
        return output_png
    return None


def _store_cutout_cache(input_img: str, output_png: str):
    """Persist *output_png* keyed by the SHA-256 of *input_img*."""
    try:
        digest = hashlib.sha256(Path(input_img).read_bytes()).hexdigest()
        import shutil
        shutil.copy2(output_png, _CUTOUT_CACHE_DIR / (digest + ".png"))
    except OSError:
        pass
import hashlib
from pathlib import Path

# ── Background-removal session singleton (avoids 645 ms reload per image) ──
_REMBG_SESSION = None
_REMBG_SESSION_NAME = None

# ── SHA-256 disk cache for cutout results ──
_CUTOUT_CACHE_DIR = Path(__file__).resolve().parent / "Data" / "cutout_cache"


def _get_rembg_session(session_name="u2netp"):
    """Return a cached rembg InferenceSession, creating it only once per model name."""
    global _REMBG_SESSION, _REMBG_SESSION_NAME
    if _REMBG_SESSION is None or _REMBG_SESSION_NAME != session_name:
        from rembg import new_session
        # Point U2NET_HOME so rembg reuses the already-downloaded ONNX file
        # and skips any HuggingFace re-download.
        model_dir = Path(__file__).resolve().parent / "RAVIX AI Models" / "Rembg-Cutout"
        if model_dir.is_dir():
            import os as _os
            _os.environ.setdefault("U2NET_HOME", str(model_dir))
        _REMBG_SESSION = new_session(session_name)
        _REMBG_SESSION_NAME = session_name
    return _REMBG_SESSION


def _cached_cutout(input_img: str, output_png: str):
    """
    Copy the cached PNG to *output_png* when the input SHA-256 is known.
    Returns *output_png* on a cache hit, None on a miss.
    """
    _CUTOUT_CACHE_DIR.mkdir(parents=True, exist_ok=True)
    try:
        digest = hashlib.sha256(Path(input_img).read_bytes()).hexdigest()
    except OSError:
        return None
    cached = _CUTOUT_CACHE_DIR / (digest + ".png")
    if cached.exists():
        import shutil
        shutil.copy2(cached, output_png)
        return output_png
    return None


def _store_cutout_cache(input_img: str, output_png: str):
    """Persist *output_png* keyed by the SHA-256 of *input_img*."""
    try:
        digest = hashlib.sha256(Path(input_img).read_bytes()).hexdigest()
        import shutil
        shutil.copy2(output_png, _CUTOUT_CACHE_DIR / (digest + ".png"))
    except OSError:
        pass


HUB_URL = "http://127.0.0.1:17841"

def dispatch_scene_to_flow_hub(project_name, scene_id, timecode, prompt, media_type="image", aspect_ratio="16:9", mode="agent"):
    """Track A: Zero-latency scene dispatch to Flow MCP Hub with exact scene_id mapping."""
    payload = json.dumps({
        "project_name": project_name,
        "scene_id": scene_id,
        "timecode": timecode,
        "prompt": prompt,
        "prompts": [prompt],
        "media_type": media_type,
        "aspect_ratio": aspect_ratio,
        "mode": mode,
        "agent_name": "VideoPipeline"
    }).encode("utf-8")
    req = urllib.request.Request(f"{HUB_URL}/enqueue", data=payload, headers={"Content-Type": "application/json; charset=utf-8"})
    with urllib.request.urlopen(req, timeout=5) as resp:
        return json.loads(resp.read().decode("utf-8"))

def run_word_level_alignment(audio_path, output_json="words_timeline.json", transcript=None, language="hi"):
    """WhisperX forced alignment in RAVIX's isolated runtime.

    Pass the exact spoken transcript for script-based alignment. Errors propagate;
    the pipeline never silently substitutes approximate ASR word timestamps.
    """
    from pathlib import Path
    root = Path(__file__).resolve().parent
    model_root = Path(os.environ.get("RAVIX_WHISPERX_ROOT", str(root / "RAVIX AI Models" / "WhisperX-Fast")))
    python = model_root / "runtime" / "Scripts" / "python.exe"
    if not python.is_file():
        raise RuntimeError("Install WhisperX from RAVIX Models before alignment")
    audio = Path(audio_path).resolve(strict=True)
    output = Path(output_json).resolve()
    if audio == output:
        raise ValueError("Alignment output must differ from input audio")
    if transcript is not None and not transcript.strip():
        raise ValueError("Transcript must contain spoken text")
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="ravix-whisperx-", dir=output.parent) as temporary:
        request = Path(temporary) / "request.json"
        request.write_text(json.dumps(dict(audio_path=str(audio), output_json=str(output),
            model_root=str(model_root), transcript=transcript, language=language)), encoding="utf-8")
        env = os.environ.copy()
        env.update(HF_HOME=str(model_root / "cache"),
                   HF_HUB_CACHE=str(model_root / "cache" / "hub"),
                   TORCH_HOME=str(model_root / "cache" / "torch"), PYTHONUTF8="1")
        result = subprocess.run([str(python), str(root / "whisperx_runner.py"), str(request)],
            capture_output=True, text=True, encoding="utf-8", errors="replace", env=env)
        if result.returncode:
            raise RuntimeError("WhisperX alignment failed: " + result.stderr[-6000:])
    return json.loads(output.read_text(encoding="utf-8"))


def remove_bg_cutout(input_img, output_png):
    """
    3-tier background remover — fast-path first, never reloads ONNX session.

    Tier 0 — magenta chroma key  : zero-AI, instant (<1 ms) for Flow assets
    Tier 1 — SHA-256 disk cache  : zero-AI, instant on repeat images
    Tier 2 — cached rembg session: singleton ONNX (~207 ms, no 645 ms reload)
    """
    # Tier 0 — magenta chroma key (Flow assets, free and instant)
    try:
        from PIL import Image
        with Image.open(input_img) as image:
            rgb = image.convert("RGB")
            corners = [rgb.getpixel(point) for point in (
                (0, 0), (rgb.width - 1, 0), (0, rgb.height - 1),
                (rgb.width - 1, rgb.height - 1))]
        if all(red > 190 and blue > 190 and green < 100 for red, green, blue in corners):
            return key_image(input_img, output_png)
    except (ImportError, OSError):
        pass

    # Tier 1 — SHA-256 disk cache (instant on previously processed images)
    cached = _cached_cutout(input_img, output_png)
    if cached:
        return cached

    # Tier 2 — persistent rembg ONNX session (session created once per process,
    # saving ~645 ms reload on every subsequent call)
    try:
        from rembg import remove
        session = _get_rembg_session("u2netp")
        with open(input_img, "rb") as i_file:
            out_bytes = remove(i_file.read(), session=session)
        with open(output_png, "wb") as o_file:
            o_file.write(out_bytes)
        _store_cutout_cache(input_img, output_png)
        return output_png
    except Exception:
        return input_img

def sync_clip_to_voiceover_duration(clip_path, target_duration, output_clip):
    """
    Smart Elastic Time-Sync:
    - If video is shorter than voiceover -> stretches smoothly via setpts.
    - If video is longer than voiceover -> trims exact duration.
    - If image -> creates smooth Ken Burns zoompan clip for exact target_duration.
    """
    ext = os.path.splitext(clip_path)[1].lower()
    if ext in [".jpg", ".jpeg", ".png", ".webp"]:
        cmd = [
            "ffmpeg", "-y", "-loop", "1", "-i", clip_path,
            "-vf", f"scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080",
            "-t", str(target_duration), "-r", "30", "-c:v", "libx264", "-pix_fmt", "yuv420p", output_clip
        ]
        subprocess.run(cmd, check=True)
        return output_clip

    # Probe video duration
    probe = subprocess.run(
        ["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1", clip_path],
        capture_output=True, text=True
    )
    try:
        raw_val = probe.stdout.strip()
        actual_dur = float(raw_val) if raw_val and raw_val != "N/A" else float(target_duration)
    except (ValueError, TypeError):
        actual_dur = float(target_duration)

    if actual_dur < target_duration:
        stretch = round(target_duration / max(actual_dur, 0.1), 4)
        vf = f"setpts={stretch}*PTS,scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080"
        cmd = ["ffmpeg", "-y", "-i", clip_path, "-vf", vf, "-an", "-t", str(target_duration), "-r", "30", "-c:v", "libx264", "-pix_fmt", "yuv420p", output_clip]
    else:
        vf = "scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080"
        cmd = ["ffmpeg", "-y", "-ss", "0", "-t", str(target_duration), "-i", clip_path, "-vf", vf, "-an", "-r", "30", "-c:v", "libx264", "-pix_fmt", "yuv420p", output_clip]

    subprocess.run(cmd, check=True)
    return output_clip

def assemble_final_video_with_sfx(synced_clips, voiceover_path, sfx_events, final_output="final_master.mp4"):
    """Concatenates synced scene clips and mixes Voiceover + Kenney_CC0 / StableAudio SFX at -16dB."""
    if not synced_clips:
        raise ValueError("At least one scene clip is required")
    output_dir = os.path.dirname(os.path.abspath(final_output))
    os.makedirs(output_dir, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="ravix-render-", dir=output_dir) as work_dir:
        return _assemble_final_video_with_sfx(synced_clips, voiceover_path, sfx_events, final_output, work_dir)


def _assemble_final_video_with_sfx(synced_clips, voiceover_path, sfx_events, final_output, work_dir):
    concat_file = os.path.join(work_dir, "concat_scenes.txt")
    with open(concat_file, "w", encoding="utf-8") as f:
        for c in synced_clips:
            path = os.path.abspath(c).replace(chr(92), '/')
            if '\n' in path or '\r' in path:
                raise ValueError("Scene paths cannot contain newlines")
            path = path.replace("'", "'\\''")
            f.write(f"file '{path}'\n")

    visual_master = os.path.join(work_dir, "visual_only.mp4")
    subprocess.run(["ffmpeg", "-y", "-f", "concat", "-safe", "0", "-i", concat_file, "-c", "copy", visual_master], check=True)

    # Mix Voiceover + SFX events
    inputs = ["-i", visual_master, "-i", voiceover_path]
    filter_parts = []
    mix_labels = ["[1:a]"]

    for idx, ev in enumerate(sfx_events):
        sfx_path = ev["file"]
        delay_ms = int(float(ev["time"]) * 1000)
        if os.path.exists(sfx_path):
            inp_idx = len(inputs) // 2
            inputs.extend(["-i", sfx_path])
            lbl = f"[sfx{idx}]"
            filter_parts.append(f"[{inp_idx}:a]volume=-16dB,adelay={delay_ms}|{delay_ms}{lbl}")
            mix_labels.append(lbl)

    if len(mix_labels) > 1:
        amix = f"{''.join(mix_labels)}amix=inputs={len(mix_labels)}:duration=first:dropout_transition=0[aout]"
        filter_complex = ";".join(filter_parts + [amix])
        cmd = ["ffmpeg", "-y"] + inputs + ["-filter_complex", filter_complex, "-map", "0:v", "-map", "[aout]", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", final_output]
    else:
        cmd = ["ffmpeg", "-y", "-i", visual_master, "-i", voiceover_path, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac", "-shortest", final_output]

    subprocess.run(cmd, check=True)
    return final_output


if __name__ == "__main__":
    import argparse
    from pathlib import Path
    parser = argparse.ArgumentParser(description="RAVIX WhisperX word alignment")
    parser.add_argument("--audio", required=True)
    parser.add_argument("--script", required=True, help="UTF-8 file containing only spoken words")
    parser.add_argument("--output", required=True)
    parser.add_argument("--language", default="hi")
    args = parser.parse_args()
    words = run_word_level_alignment(args.audio, args.output,
        transcript=Path(args.script).read_text(encoding="utf-8-sig"), language=args.language)
    print(json.dumps({"ok": True, "engine": "whisperx", "words": len(words), "output": args.output}))
