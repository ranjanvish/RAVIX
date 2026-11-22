"""Full WhisperX Alignment & Subtitle Generator for Long Audio.

Usage:
    python align_full_audio.py <audio_file> [--output-dir <dir>] [--model-root <dir>] [--language <code>] [--desktop-copy]

If no arguments are given, the script prints usage and exits.
"""
import argparse
import json
import math
import os
from pathlib import Path
import subprocess
import sys


def format_time(seconds):
    h = int(seconds // 3600)
    m = int((seconds % 3600) // 60)
    s = int(seconds % 60)
    ms = int(round((seconds - int(seconds)) * 1000))
    if ms >= 1000:
        ms = 999
    return f"{h:02d}:{m:02d}:{s:02d},{ms:03d}"


def _parse_args():
    parser = argparse.ArgumentParser(
        description="Full WhisperX alignment & subtitle generator for long audio."
    )
    parser.add_argument("audio", type=Path, help="Path to the input audio file (WAV, MP3, etc.)")
    parser.add_argument(
        "--output-dir", type=Path, default=None,
        help="Directory for output files. Defaults to same directory as the audio file."
    )
    parser.add_argument(
        "--model-root", type=Path,
        default=Path(os.environ.get(
            "RAVIX_WHISPERX_ROOT",
            str(Path(__file__).resolve().parent / "RAVIX AI Models" / "WhisperX-Fast")
        )),
        help="Root directory containing WhisperX models. Defaults to RAVIX_WHISPERX_ROOT env var or the bundled models."
    )
    parser.add_argument("--language", default="hi", help="Language code for transcription (default: hi)")
    parser.add_argument(
        "--desktop-copy", action="store_true",
        help="Also copy outputs to the user's Desktop folder."
    )
    return parser.parse_args()


def main():
    import numpy as np
    import whisperx

    args = _parse_args()
    audio_path = args.audio.resolve()
    if not audio_path.is_file():
        print(f"ERROR: Audio file not found: {audio_path}", file=sys.stderr)
        sys.exit(1)
    out_dir = args.output_dir or audio_path.parent
    out_dir.mkdir(parents=True, exist_ok=True)
    root = args.model_root.resolve()
    language = args.language
    stem_name = audio_path.stem.replace(" ", "_").replace("-", "_")
    
    print(f"Decoding audio: {audio_path.name}...")
    decoded = subprocess.run([
        "ffmpeg", "-v", "error", "-i", str(audio_path),
        "-f", "f32le", "-ac", "1", "-ar", "16000", "pipe:1"
    ], capture_output=True, check=True)
    audio = np.frombuffer(decoded.stdout, dtype=np.float32).copy()
    duration = len(audio) / 16000
    print(f"Audio loaded: {duration:.2f} seconds ({duration/60:.2f} mins)")

    # 1. Faster-Whisper ASR
    asr_path = root / "models" / "faster-whisper-large-v3"
    if not (asr_path / "model.bin").is_file():
        raise RuntimeError("Whisper large-v3 is missing; install or repair it in RAVIX Models")
    print("Loading Faster-Whisper model...")
    # Use language parameter in model loading
    model = whisperx.load_model(
        str(asr_path),
        "cpu", compute_type="int8", language=language, vad_method="silero",
        vad_options={"chunk_size": 5}, download_root=str(root / "models")
    )
    print("Transcribing with VAD segmentation...")
    transcribe_result = model.transcribe(audio, batch_size=1, language=language, chunk_size=5)
    segments = transcribe_result["segments"]
    print(f"Transcription complete: {len(segments)} segments detected.")
    del model

    # 2. Hindi Align (Wav2Vec2)
    align_path = root / "models" / "hindi-align"
    print("Loading Wav2Vec2 alignment model...")
    align_model, metadata = whisperx.load_align_model(
        language_code=language,
        device="cpu",
        model_name=str(align_path) if (align_path / "config.json").exists() else None,
        model_dir=str(root / "cache")
    )

    print("Aligning phonemes to audio waveform...")
    aligned_result = whisperx.align(segments, align_model, metadata, audio, "cpu", return_char_alignments=False)
    del align_model
    print("Alignment complete! Formatting timestamps...")

    # Extract words with graceful interpolation for unaligned tokens
    raw_word_segments = aligned_result.get("word_segments", [])
    words = []
    
    for i, w in enumerate(raw_word_segments):
        word_text = w.get("word", "").strip()
        if not word_text:
            continue
        start = w.get("start")
        end = w.get("end")
        
        # Missing timestamps are not evidence of a valid alignment.
        if start is None or end is None:
            raise RuntimeError("Missing WhisperX alignment timestamp for word: " + word_text)
        else:
            start = float(start)
            end = float(end)

        words.append({
            "word": word_text,
            "start": round(start, 3),
            "end": round(end, 3)
        })

    print(f"Total aligned words: {len(words)}")

    # 3. Save JSON
    json_path = out_dir / f"{stem_name}_words.json"
    json_data = json.dumps(words, ensure_ascii=False, indent=2)
    json_path.write_text(json_data, encoding="utf-8")
    if args.desktop_copy:
        desktop = Path.home() / "Desktop"
        if desktop.is_dir():
            (desktop / json_path.name).write_text(json_data, encoding="utf-8")

    # 4. Save Word-by-Word SRT
    word_srt_path = out_dir / f"{stem_name}_word_by_word.srt"
    
    srt_lines = []
    for idx, item in enumerate(words, 1):
        s_str = format_time(item["start"])
        e_str = format_time(item["end"])
        srt_lines.append(f"{idx}\n{s_str} --> {e_str}\n{item['word']}\n")
    
    word_srt_content = "\n".join(srt_lines)
    word_srt_path.write_text(word_srt_content, encoding="utf-8")
    if args.desktop_copy:
        desktop = Path.home() / "Desktop"
        if desktop.is_dir():
            (desktop / word_srt_path.name).write_text(word_srt_content, encoding="utf-8")

    # 5. Save Sentence/Phrase-level SRT
    sentence_srt_path = out_dir / f"{stem_name}_sentences.srt"
    
    sent_lines = []
    sent_idx = 1
    for seg in aligned_result.get("segments", segments):
        text = seg.get("text", "").strip()
        if not text:
            continue
        s_str = format_time(float(seg["start"]))
        e_str = format_time(float(seg["end"]))
        sent_lines.append(f"{sent_idx}\n{s_str} --> {e_str}\n{text}\n")
        sent_idx += 1

    sent_srt_content = "\n".join(sent_lines)
    sentence_srt_path.write_text(sent_srt_content, encoding="utf-8")
    if args.desktop_copy:
        desktop = Path.home() / "Desktop"
        if desktop.is_dir():
            (desktop / sentence_srt_path.name).write_text(sent_srt_content, encoding="utf-8")

    print("ALL FILES GENERATED SUCCESSFULLY!")
    print(f"JSON: {json_path}")
    print(f"Word SRT: {word_srt_path}")
    print(f"Sentence SRT: {sentence_srt_path}")

if __name__ == "__main__":
    main()
