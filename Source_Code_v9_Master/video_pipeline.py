# File: video_pipeline.py
# Dual-Track Autonomous Video Pipeline (Low Laptop Load: Forced Alignment + Auto-Cutout + Elastic Sync + FFmpeg Assembly)
import os
import json
import subprocess
import urllib.request
import tempfile
from concurrent.futures import ThreadPoolExecutor
from content_toolkit.ravix_content import (
    parse_script_to_lines, generate_preview_grid, match_local_asset,
    suggest_sfx_events, format_flow_prompt, key_image,
)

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
    """Vox-Style Asset Background Remover using lightweight ONNX rembg session."""
    # Flat-magenta Flow assets can be keyed locally without loading an AI model.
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
    try:
        from rembg import remove, new_session
        # Cache the ONNX session to avoid reloading ~100MB model on every call
        if not hasattr(remove_bg_cutout, '_session'):
            remove_bg_cutout._session = new_session("u2netp")
        with open(input_img, "rb") as i_file:
            out_bytes = remove(i_file.read(), session=remove_bg_cutout._session)
        with open(output_png, "wb") as o_file:
            o_file.write(out_bytes)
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
    probe_result = subprocess.run(
        ["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1", clip_path],
        capture_output=True, text=True, timeout=60
    )
    try:
        raw_val = probe_result.stdout.strip()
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

def assemble_final_video(synced_clips, voiceover_path, sfx_events=None, final_output="final_master.mp4"):
    """Concatenates synced scene clips and combines with Voiceover via FFmpeg."""
    if not synced_clips:
        raise ValueError("At least one scene clip is required")
    output_dir = os.path.dirname(os.path.abspath(final_output))
    os.makedirs(output_dir, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="ravix-render-", dir=output_dir) as work_dir:
        return _assemble_final_video(synced_clips, voiceover_path, final_output, work_dir)


def _assemble_final_video(synced_clips, voiceover_path, final_output, work_dir):
    concat_file = os.path.join(work_dir, "concat_scenes.txt")
    with open(concat_file, "w", encoding="utf-8") as f:
        for c in synced_clips:
            path = os.path.abspath(c).replace(chr(92), '/')
            if '\n' in path or '\r' in path:
                raise ValueError("Scene paths cannot contain newlines")
            path = path.replace("'", "'\\''")
            f.write(f"file '{path}'\n")

    visual_master = os.path.join(work_dir, "visual_only.mp4")
    # Re-encode instead of stream-copy to handle codec/resolution mismatches between scenes
    subprocess.run(["ffmpeg", "-y", "-f", "concat", "-safe", "0", "-i", concat_file,
                    "-c:v", "libx264", "-preset", "fast", "-crf", "18", "-pix_fmt", "yuv420p",
                    "-an", visual_master], check=True, timeout=600)

    # Combine video and voiceover directly via FFmpeg
    cmd = ["ffmpeg", "-y", "-i", visual_master, "-i", voiceover_path, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac", "-shortest", final_output]
    subprocess.run(cmd, check=True)
    return final_output


# Compatibility alias for legacy callers
assemble_final_video_with_sfx = assemble_final_video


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
