"""Install a selected alignment model only after the Hub user clicks Setup."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import traceback
import time
import urllib.request


def reporter(folder):
    path = folder / "progress.json"
    def report(stage, received=0, total=0):
        payload = {"stage": stage, "received": received, "total": total,
                   "percent": round(received * 100 / total, 1) if total else None}
        temporary = path.with_suffix(".tmp")
        temporary.write_text(json.dumps(payload), encoding="utf-8")
        for attempt in range(10):
            try:
                temporary.replace(path)
                break
            except PermissionError:
                if attempt == 9:
                    # UI readers can briefly lock the status file on Windows.
                    # A stale progress update must not abort a model download.
                    return
                time.sleep(0.05)
    return report


def download_models(files, report):
    sizes = []
    for url, target in files:
        request = urllib.request.Request(url, method="HEAD",
                                         headers={"User-Agent": "Flow-MCP-Hub/3.0"})
        with urllib.request.urlopen(request, timeout=60) as response:
            size = response.headers.get("X-Linked-Size") or response.headers.get("Content-Length")
            sizes.append(int(size) if size and size.isdigit() else 0)
    total = sum(sizes) if all(sizes) else 0
    received = sum(size for (_, path), size in zip(files, sizes)
                   if size and path.exists() and path.stat().st_size == size)
    report("Downloading model files", received, total)
    for (url, target), size in zip(files, sizes):
        if size and target.exists() and target.stat().st_size == size:
            continue
        target.parent.mkdir(parents=True, exist_ok=True)
        partial = target.with_name(target.name + ".part")
        request = urllib.request.Request(url, headers={"User-Agent": "Flow-MCP-Hub/3.0"})
        with urllib.request.urlopen(request, timeout=600) as source, partial.open("wb") as output:
            for chunk in iter(lambda: source.read(1024 * 1024), b""):
                output.write(chunk)
                received += len(chunk)
                report("Downloading " + target.name, received, total)
        if size and partial.stat().st_size != size:
            raise IOError("Incomplete download: " + target.name)
        partial.replace(target)
    report("Validating model files", received, total)


def hf_files(repository, names, destination):
    return [("https://huggingface.co/" + repository + "/resolve/main/" + name,
             destination / name) for name in names]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mode", choices=("fast", "legacy"), required=True)
    parser.add_argument("--target", required=True)
    args = parser.parse_args()
    if not (3, 10) <= sys.version_info[:2] < (3, 14):
        raise RuntimeError("Python 3.10–3.13 is required.")
    root = Path(args.target).expanduser().resolve()
    folder = root / ("WhisperX-Fast" if args.mode == "fast" else "Whisper-Medium")
    folder.mkdir(parents=True, exist_ok=True)
    report = reporter(folder)
    report("Preparing setup")
    (folder / "setup.ok").unlink(missing_ok=True)
    if shutil.disk_usage(root).free < 5 * 1024**3:
        raise RuntimeError("At least 5 GB free space is needed on the selected drive.")
    runtime = folder / "runtime"
    python = runtime / "Scripts" / "python.exe"
    models = folder / "models"
    temp = folder / "temp"
    for path in (models, temp, folder / "cache"):
        path.mkdir(exist_ok=True)
    env = os.environ.copy()
    env.update(HF_HOME=str(folder / "cache"), HF_HUB_CACHE=str(folder / "cache" / "hub"),
               TORCH_HOME=str(folder / "cache" / "torch"), TMP=str(temp), TEMP=str(temp),
               PYTHONUTF8="1")
    with (folder / "setup.log").open("a", encoding="utf-8") as log:
        def run(command):
            log.write("\n> " + " ".join(map(str, command)) + "\n")
            log.flush()
            subprocess.run(list(map(str, command)), env=env, stdout=log,
                           stderr=subprocess.STDOUT, check=True)

        try:
            if not python.exists():
                report("Creating local Python environment")
                run([sys.executable, "-m", "venv", runtime])
            packages = ["whisperx>=3.8.6", "transformers<5"] if args.mode == "fast" else ["openai-whisper"]
            report("Installing Python packages")
            run([python, "-m", "pip", "install", "--disable-pip-version-check",
                 "--no-cache-dir", *packages])
            if args.mode == "fast":
                asr = models / "faster-whisper-large-v3"
                align = models / "hindi-align"
                files = hf_files("Systran/faster-whisper-large-v3",
                    ["config.json", "model.bin", "tokenizer.json", "vocabulary.json", "preprocessor_config.json"], asr)
                files += hf_files("theainerd/Wav2Vec2-large-xlsr-hindi",
                    ["config.json", ("pytorch_model.bin" if (align / "pytorch_model.bin").exists() else "model.safetensors"), "preprocessor_config.json",
                     "special_tokens_map.json", "tokenizer_config.json", "vocab.json"], align)
                english_name = "wav2vec2_fairseq_large_lv60k_asr_ls960.pth"
                files.append(("https://download.pytorch.org/torchaudio/models/" + english_name, folder / "cache" / english_name))
                download_models(files, report)
                code = (
                    "import whisperx;"
                    "whisperx.load_model(%r,'cpu',compute_type='int8',local_files_only=True,vad_method='silero');"
                    "whisperx.load_align_model(language_code='hi',device='cpu',model_name=%r);"
                    "whisperx.load_align_model(language_code='en',device='cpu',model_name='WAV2VEC2_ASR_LARGE_LV60K_960H',model_dir=%r)"
                    % (str(asr), str(align), str(folder / 'cache'))
                )
                report("Loading and validating int8 alignment model")
                run([python, "-c", code])
                version = subprocess.check_output([str(python), "-c",
                    "from importlib.metadata import version; print('WhisperX ' + version('whisperx'))"],
                    env=env, text=True).strip()
            else:
                url = subprocess.check_output([str(python), "-c",
                    "import whisper;print(whisper._MODELS['medium'])"], env=env, text=True).strip()
                checkpoint = models / "medium.pt"
                download_models([(url, checkpoint)], report)
                code = "import whisper;whisper.load_model(%r,device='cpu')" % str(checkpoint)
                report("Loading and validating Medium model")
                run([python, "-c", code])
                version = subprocess.check_output([str(python), "-c",
                    "from importlib.metadata import version; print('Whisper ' + version('openai-whisper') + ' / medium')"],
                    env=env, text=True).strip()
            (folder / "setup.ok").write_text(version, encoding="utf-8")
            total_bytes = sum(path.stat().st_size for path in models.rglob("*") if path.is_file())
            report("Completed", total_bytes, total_bytes)
            log.write("\nSetup complete.\n")
        except Exception:
            report("Failed; see setup.log")
            traceback.print_exc(file=log)
            raise


if __name__ == "__main__":
    main()
