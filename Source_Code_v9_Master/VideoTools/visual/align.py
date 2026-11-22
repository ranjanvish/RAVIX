"""Align the supplied script and voiceover to millisecond word timestamps."""
import argparse
import csv
import json
import subprocess
from pathlib import Path
import numpy as np

def pcm(path):
    run = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", "16000",
                          "-f", "f32le", "-"], capture_output=True, check=True)
    return np.frombuffer(run.stdout, np.float32)

def fallback(audio, lines, lang, name):
    from faster_whisper import WhisperModel
    model = WhisperModel(name, device="cpu", compute_type="int8", cpu_threads=3)
    rows = []
    for line in lines:
        start = float(line["start"])
        end = start + float(line["dur"])
        segments, _ = model.transcribe(audio[int(start * 16000):int(end * 16000)],
            language=lang, word_timestamps=True, initial_prompt=line["text"],
            condition_on_previous_text=False)
        for segment in segments:
            for word in segment.words:
                if word.word.strip():
                    rows.append(dict(line=line["id"], i=sum(r["line"] == line["id"] for r in rows),
                        start=start + word.start, end=start + word.end, word=word.word.strip(),
                        source="faster_whisper"))
    return rows

def align(audio, lines, lang, name):
    import whisperx
    model = whisperx.load_model(name, "cpu", compute_type="int8", language=lang)
    detected = model.transcribe(audio, batch_size=4).get("language") or lang
    del model
    try:
        align_model, metadata = whisperx.load_align_model(language_code=lang or detected, device="cpu")
    except (ValueError, RuntimeError, OSError, KeyError) as exc:
        print(f"WhisperX language model unavailable ({exc}); using faster_whisper.")
        return fallback(audio, lines, lang or detected, name)
    segments = [dict(start=float(row["start"]), end=float(row["start"]) + float(row["dur"]),
                     text=row["text"]) for row in lines]
    result = whisperx.align(segments, align_model, metadata, audio, "cpu",
                            return_char_alignments=False)
    rows = []
    for line, segment in zip(lines, result["segments"]):
        for word in segment.get("words", []):
            if "start" in word and "end" in word and word["word"].strip():
                rows.append(dict(line=line["id"], i=sum(r["line"] == line["id"] for r in rows),
                    start=word["start"], end=word["end"], word=word["word"].strip(), source="whisperx"))
    return rows

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--vo", default="VO.wav")
    parser.add_argument("--lines", default="VO.tsv")
    parser.add_argument("--out", default="WORDS.tsv")
    parser.add_argument("--json", default="words_timeline.json")
    parser.add_argument("--lang")
    parser.add_argument("--model", default="medium")
    args = parser.parse_args()
    with open(args.lines, encoding="utf-8-sig", newline="") as source:
        lines = list(csv.DictReader(source, delimiter="\t"))
    if not lines:
        raise SystemExit("VO.tsv has no script lines")
    rows = align(pcm(args.vo), lines, args.lang, args.model)
    if not rows:
        raise SystemExit("No aligned words; check voiceover and script")
    for row in rows:
        row["start"], row["end"] = round(float(row["start"]), 3), round(float(row["end"]), 3)
    with open(args.out, "w", encoding="utf-8", newline="") as target:
        writer = csv.DictWriter(target, ["line", "i", "start", "end", "word"], delimiter="\t")
        writer.writeheader()
        writer.writerows({key: row[key] for key in writer.fieldnames} for row in rows)
    Path(args.json).write_text(json.dumps(rows, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"wrote {args.out} and {args.json}: {len(rows)} words")

if __name__ == "__main__":
    main()
