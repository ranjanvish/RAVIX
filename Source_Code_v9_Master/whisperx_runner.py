"""Isolated WhisperX worker; FFmpeg decoding avoids PyAV input incompatibilities."""
import json
import math
import os
import re
from pathlib import Path
import shutil
import subprocess
import sys
import unicodedata


def progress(request, stage, completed, **extra):
    if not request.get("progress_path"): return
    path=Path(request["progress_path"])
    state=json.loads(path.read_text(encoding="utf-8"))
    state.update(stage=stage,completed_stages=completed,**extra)
    temporary=path.with_suffix(".progress.tmp")
    temporary.write_text(json.dumps(state,ensure_ascii=False),encoding="utf-8")
    os.replace(temporary,path)


def main(request_path):
    os.environ.setdefault('OMP_NUM_THREADS', '4')
    os.environ.setdefault('MKL_NUM_THREADS', '4')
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
        default_large=root/"models"/"faster-whisper-large-v3"
        asr_path=Path(os.environ.get("RAVIX_ASR_MODEL_PATH", str(default_large)))
        if not all((asr_path/name).is_file() for name in ("model.bin", "config.json", "tokenizer.json")):
            raise RuntimeError("Whisper large-v3 transcription model is missing or incomplete; install or repair it before analyzing audio")
        progress(request,"Loading transcription model",2,duration=duration,asr_model=asr_path.name)
        model=whisperx.load_model(str(asr_path),"cpu",
            compute_type="int8",language=None if language=="auto" else language,
            vad_method="silero",vad_options={"chunk_size":5},download_root=str(root/"models"))
        if language=="auto":
            language=model.detect_language(audio)
    progress(request,"Preparing transcript" if text else "Transcribing speech",2,duration=duration,language=language)
    if text:
        segments=[{"start":0.0,"end":duration,"text":text.strip()}]
    else:
        segments=model.transcribe(audio,batch_size=1,language=language,chunk_size=5)["segments"]
    del model
    warnings=[]
    if not text:
        recognized=' '.join(s['text'] for s in segments)
        tokens=[re.sub(r'[^\w\u0900-\u097f]', '', word).casefold() for word in recognized.split()]
        if any(tokens[i] and tokens[i]==tokens[i-1]==tokens[i-2] for i in range(2,len(tokens))):
            warnings.append('Repeated words detected; check the transcript against the audio')
        if '\ufffd' in recognized:
            warnings.append('Unrecognized character detected; check the transcript against the audio')
    progress(request,"Loading alignment model",3,language=language,expected_words=sum(len(s["text"].split()) for s in segments),quality_warnings=warnings)
    align_path = root / "models" / "hindi-align"
    english_weights = root / "cache" / "wav2vec2_fairseq_large_lv60k_asr_ls960.pth"
    if language == "en" and not english_weights.is_file():
        raise RuntimeError("English large alignment model is missing; install or repair it before aligning English audio")
    if language == "hi" and not (align_path / "config.json").is_file():
        raise RuntimeError("Hindi alignment model is missing; install or repair it before aligning Hindi audio")
    align_name = str(align_path) if language == "hi" and (align_path / "config.json").exists() else ("WAV2VEC2_ASR_LARGE_LV60K_960H" if language == "en" and english_weights.is_file() else None)
    model, metadata = whisperx.load_align_model(language_code=language, device="cpu",
        model_name=align_name,
        model_dir=str(root / "cache"))
    progress(request,"Force-aligning words",4)
    result = whisperx.align(segments, model, metadata, audio, "cpu", return_char_alignments=False)
    # Languages such as Japanese and Chinese do not use spaces between words.
    # Compare text content instead of requiring a space-split word count.
    def spoken_chars(value):
        value = unicodedata.normalize('NFC', value).casefold()
        return ''.join(ch for ch in value if unicodedata.category(ch)[0] in 'LMN')
    expected_text = spoken_chars(''.join(s['text'] for s in segments))
    actual_text = spoken_chars(''.join(w.get('word', '') for w in result['word_segments']))
    if not expected_text or actual_text != expected_text:
        raise RuntimeError('Alignment omitted or changed transcript text; review the transcript and try again')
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
        words.append({"word": word["word"], "start": round(start, 3), "end": round(end, 3), **({'score': round(float(word['score']), 3)} if word.get('score') is not None and math.isfinite(float(word['score'])) else {})})
    if missing or not words:
        raise RuntimeError("WhisperX could not align all words: " + repr(missing))
    target = Path(request["output_json"])
    target.parent.mkdir(parents=True, exist_ok=True)
    temporary = target.with_name(target.name + ".tmp")
    temporary.write_text(json.dumps(words, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(temporary, target)


if __name__ == "__main__":
    main(sys.argv[1])

