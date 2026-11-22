"""Use the same WhisperX aligner as the visual skill."""
import runpy
from pathlib import Path

runpy.run_path(str(Path(__file__).resolve().parents[2] / "vox-doc" / "scripts" / "align.py"),
               run_name="__main__")
