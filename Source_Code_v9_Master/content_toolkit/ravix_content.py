"""Optional local content helpers for RAVIX. No legacy folder or service required."""
from pathlib import Path
import csv
import sys
import importlib

ROOT = Path(__file__).resolve().parent
def _core(name):
    return importlib.import_module((__package__ + ".core." if __package__ else "core.") + name)


def key_image(*args, **kwargs):
    return _core("chroma_keyer").key_image(*args, **kwargs)


def batch_key_dir(*args, **kwargs):
    return _core("chroma_keyer").batch_key_dir(*args, **kwargs)


def generate_preview_grid(*args, **kwargs):
    return _core("preview_grid").generate_preview_grid(*args, **kwargs)


parse_script_to_lines = _core("extract_script").parse_script_to_lines
format_flow_prompt = _core("prompt_guard").format_flow_prompt
match_line_to_vault = _core("vault_matcher").match_line_to_vault


def match_local_asset(text):
    """Return an existing bundled PNG match, or None; never invent a fallback."""
    match = match_line_to_vault(text)
    if not match:
        return None
    path = ROOT / "vault" / match["file"]
    return {"path": str(path), "label": match["label"]} if path.is_file() else None


SFX_KEYWORDS = {
    "card": "click.ogg", "कार्ड": "click.ogg", "otp": "select.ogg", "ओटीपी": "select.ogg",
    "npci": "whoosh_fast.mp3", "upi": "upi_chime.ogg", "यूपीआई": "upi_chime.ogg",
    "qr": "qr_scan.ogg", "स्कैन": "qr_scan.ogg", "सफल": "pay_success.ogg", "success": "pay_success.ogg",
    "सिक्के": "coins.ogg", "रुपये": "coins.ogg", "पैसे": "coins.ogg", "coins": "coins.ogg",
    "पेमेंट": "pay_success.ogg", "payment": "pay_success.ogg", "पेज": "whoosh_page.mp3", "screen": "whoosh_page.mp3",
}


def suggest_sfx_events(words_tsv):
    """Suggest timestamped sounds for review; never edit a Premiere timeline."""
    with open(words_tsv, encoding="utf-8", newline="") as source:
        words = list(csv.DictReader(source, delimiter="\t"))
    events = []
    for row in words:
        word = row.get("word", "").lower()
        for keyword, filename in SFX_KEYWORDS.items():
            sound = ROOT / "audio" / "sfx" / filename
            if keyword.lower() in word and sound.is_file():
                events.append({"word": row["word"], "time": float(row["start"]), "file": str(sound)})
                break
    return events


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description="RAVIX local content helpers")
    actions = parser.add_subparsers(dest="action", required=True)
    for action in ("script", "key", "grid"):
        sub = actions.add_parser(action)
        sub.add_argument("source")
        sub.add_argument("output")
    sub = actions.add_parser("asset")
    sub.add_argument("text")
    sub = actions.add_parser("sfx")
    sub.add_argument("words_tsv")
    args = parser.parse_args()
    if args.action == "script": print(parse_script_to_lines(args.source, args.output))
    elif args.action == "key": print(key_image(args.source, args.output))
    elif args.action == "grid": print(generate_preview_grid(args.source, args.output))
    elif args.action == "asset": print(match_local_asset(args.text))
    elif args.action == "sfx": print(suggest_sfx_events(args.words_tsv))
