"""Isolated WhisperX worker; FFmpeg decoding avoids PyAV input incompatibilities."""
import json
import math
import os
from pathlib import Path
import shutil
import subprocess
import sys


def progress(request, stage, completed, **extra):
    if not request.get("progress_path"): return
    path=Path(request["progress_path"])
    state=json.loads(path.read_text(encoding="utf-8"))
    state.update(stage=stage,completed_stages=completed,**extra)
    temporary=path.with_suffix(".progress.tmp")
    temporary.write_text(json.dumps(state,ensure_ascii=False),encoding="utf-8")
    os.replace(temporary,path)


def main(request_path):
    import numpy as np
    import whisperx
    request = json.loads(Path(request_path).read_text(encoding="utf-8"))
    progress(request,"Decoding audio",1)
    audio_path = Path(request["audio_path"])
    decoded = subprocess.run(["ffmpeg", "-v", "error", "-i", str(audio_path),
        "-f", "f32le", "-ac", "1", "-ar", "16000", "pipe:1"],
        capture_output=True, check=True)
    audio = np.frombuffer(decoded.stdout, dtype=np.float32).copy()
    if not len(audio) or not np.isfinite(audio).all():
        raise ValueError("Audio is empty or invalid")
    duration = len(audio) / 16000
    root = Path(request["model_root"])
    language = request.get("language", "hi")
    text = request.get("transcript")
    # Keep the tokenizer in the isolated model cache. Windows app containers
    # can redirect a user's roaming path after NLTK selected it, causing
    # NLTK's path sandbox to refuse its own resource during ASR.
    try:
        import nltk
        nltk_root = root / "cache" / "nltk_data"
        punkt_target = nltk_root / "tokenizers" / "punkt_tab"
        if not (punkt_target / "english" / "collocations.tab").is_file():
            source = Path(nltk.data.find("tokenizers/punkt_tab/english/").path).parent
            punkt_target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copytree(source, punkt_target, dirs_exist_ok=True)
        os.environ["NLTK_DATA"] = str(nltk_root)
        if str(nltk_root) not in nltk.data.path:
            nltk.data.path.insert(0, str(nltk_root))
    except LookupError:
        raise RuntimeError("NLTK punkt_tab tokenizer missing; install it for WhisperX audio-only transcription")
    model=None
    if language=="auto" or not text:
        progress(request,"Detecting spoken language" if language=="auto" else "Loading transcription model",2,duration=duration)
        asr_path=root/"models"/"faster-whisper-small"
        model=whisperx.load_model(str(asr_path) if asr_path.exists() else "small","cpu",
            compute_type="int8",language=None if language=="auto" else language,
            vad_method="silero",download_root=str(root/"models"))
        if language=="auto":
            language=model.detect_language(audio)
    progress(request,"Preparing transcript" if text else "Transcribing speech",2,duration=duration,language=language)
    if text:
        segments=[{"start":0.0,"end":duration,"text":text.strip()}]
    else:
        segments=model.transcribe(audio,batch_size=4,language=language)["segments"]
    del model
    progress(request,"Loading alignment model",3,language=language,expected_words=sum(len(s["text"].split()) for s in segments))
    align_path = root / "models" / "hindi-align"
    model, metadata = whisperx.load_align_model(language_code=language, device="cpu",
        model_name=str(align_path) if language == "hi" and (align_path / "config.json").exists() else None,
        model_dir=str(root / "cache"))
    progress(request,"Force-aligning words",4)
    result = whisperx.align(segments, model, metadata, audio, "cpu", return_char_alignments=False)
    words = []
    missing = []
    for word in result["word_segments"]:
        if "start" not in word or "end" not in word or word.get("start") is None or word.get("end") is None:
            missing.append(word.get("word", ""))
            continue
        try:
            start, end = float(word["start"]), float(word["end"])
        except (ValueError, TypeError):
            missing.append(word.get("word", ""))
            continue
        if not (math.isfinite(start) and math.isfinite(end) and 0 <= start <= end <= duration + .05):
            raise ValueError("Invalid alignment timestamp")
        words.append({"word": word["word"], "start": round(start, 3), "end": round(end, 3)})
    if missing or not words:
        raise RuntimeError("WhisperX could not align all words: " + repr(missing))
    target = Path(request["output_json"])
    target.parent.mkdir(parents=True, exist_ok=True)
    temporary = target.with_name(target.name + ".tmp")
    temporary.write_text(json.dumps(words, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(temporary, target)


if __name__ == "__main__":
    main(sys.argv[1])
