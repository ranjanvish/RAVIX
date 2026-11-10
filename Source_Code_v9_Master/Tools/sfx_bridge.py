#!/usr/bin/env python3
"""
RAVIX Unified Audio & Sound Design Bridge.
Connects:
1. Earshot (AI Audio Perception, Sync Verification & Procedural Sound Forge - 252+ models)
2. Openverse (5.2M+ CC0 Free Real Sound Effects & Foley Search API)
3. Real-SFX (Frame-accurate motion sound designer, HyperFrames & Premiere stems)
"""
import os
import sys
import json
from pathlib import Path

ROOT = Path(os.environ.get("LOCALAPPDATA", "")) / "Programs" / "RAVIX"
if not ROOT.exists():
    ROOT = Path(__file__).resolve().parent.parent

# Ensure packages can be found
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(ROOT / "Tools"))

def get_status():
    """Returns the live status of all 3 sound tools."""
    earshot_live = False
    earshot_ver = "unknown"
    earshot_sounds = 0
    try:
        import earshot
        earshot_ver = getattr(earshot, "__version__", "0.4.0")
        from earshot.forge import bank
        earshot_sounds = len(bank.ids())
        earshot_live = True
    except Exception as e:
        earshot_ver = str(e)

    real_sfx_live = False
    real_sfx_count = 0
    real_sfx_index = ROOT / "RAVIX AI Models" / "Real-SFX" / "library_index.json"
    if real_sfx_index.exists():
        try:
            data = json.loads(real_sfx_index.read_text(encoding="utf-8"))
            real_sfx_count = len(data.get("sounds", []))
            real_sfx_live = real_sfx_count > 0
        except Exception:
            pass

    openverse_live = False
    catalog_count = 0
    try:
        import openverse_client
        ov = openverse_client.check_status()
        openverse_live = ov.get("api_live", False)
        catalog_count = ov.get("total_catalog_media", 5223435)
    except Exception:
        pass

    return {
        "ok": True,
        "earshot": {
            "live": earshot_live,
            "version": earshot_ver,
            "procedural_models": earshot_sounds
        },
        "real_sfx": {
            "live": real_sfx_live,
            "indexed_sounds": real_sfx_count,
            "library_index": str(real_sfx_index)
        },
        "openverse": {
            "live": openverse_live,
            "catalog_media": catalog_count,
            "sources": ["Jamendo", "Wikimedia Commons", "Freesound"]
        }
    }

def earshot_forge(sound_id, output_path=None):
    """Render procedural sound from Earshot bank (252 sounds available)."""
    try:
        import soundfile as sf
        from earshot.forge import bank
        audio, meta = bank.render(sound_id)
        sr = meta.get("sr", 48000)
        
        if not output_path:
            out_dir = ROOT / "Data" / "sfx_cache" / "earshot"
            out_dir.mkdir(parents=True, exist_ok=True)
            safe_name = sound_id.replace("/", "_") + ".wav"
            output_path = str(out_dir / safe_name)
            
        sf.write(output_path, audio, sr)
        return {
            "ok": True,
            "sound_id": sound_id,
            "path": str(output_path),
            "sample_rate": sr,
            "duration": meta.get("dur_s"),
            "peak_db": meta.get("peak_db"),
            "onset_s": float(meta.get("onset_s", 0))
        }
    except Exception as e:
        return {"ok": False, "error": str(e)}

def earshot_list_bank():
    """List all 252 procedural sounds in Earshot."""
    try:
        from earshot.forge import bank
        return {"ok": True, "count": len(bank.ids()), "sounds": bank.ids()}
    except Exception as e:
        return {"ok": False, "error": str(e), "sounds": []}

def openverse_search(query, page=1, page_size=15):
    """Search Openverse CC0 audio."""
    try:
        import openverse_client
        return openverse_client.search_sounds(query, page=page, page_size=page_size)
    except Exception as e:
        return {"ok": False, "error": str(e), "results": []}

def openverse_download(url, filename=None, destination_dir=None):
    """Download Openverse CC0 audio."""
    try:
        import openverse_client
        return openverse_client.download_sound(url, filename=filename, destination_dir=destination_dir)
    except Exception as e:
        return {"ok": False, "error": str(e)}

if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description="RAVIX SFX Bridge")
    sub = parser.add_subparsers(dest="cmd")
    
    sub.add_parser("status")
    
    f_p = sub.add_parser("forge")
    f_p.add_argument("sound_id", help="Earshot sound id, e.g. whoosh_big/jet or click/snap")
    f_p.add_argument("--out", help="Output file path")
    
    sub.add_parser("forge_list")
    
    s_p = sub.add_parser("search")
    s_p.add_argument("query", help="Openverse search query")
    s_p.add_argument("--page", type=int, default=1)
    s_p.add_argument("--size", type=int, default=10)
    
    d_p = sub.add_parser("download")
    d_p.add_argument("url", help="Sound URL")
    d_p.add_argument("--name", help="Custom filename")
    d_p.add_argument("--out", help="Output dir")
    
    args = parser.parse_args()
    
    if args.cmd == "status":
        print(json.dumps(get_status(), indent=2))
    elif args.cmd == "forge":
        print(json.dumps(earshot_forge(args.sound_id, output_path=args.out), indent=2))
    elif args.cmd == "forge_list":
        print(json.dumps(earshot_list_bank(), indent=2))
    elif args.cmd == "search":
        print(json.dumps(openverse_search(args.query, page=args.page, page_size=args.size), indent=2))
    elif args.cmd == "download":
        print(json.dumps(openverse_download(args.url, filename=args.name, destination_dir=args.out), indent=2))
    else:
        parser.print_help()
