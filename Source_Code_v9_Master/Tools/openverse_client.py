#!/usr/bin/env python3
"""
Openverse CC0 Sound Search & Downloader for RAVIX Audio Ecosystem.
Searches millions of CC0/Public Domain sound effects, foley, and music
via the official Openverse REST API and combines with local sound index.
"""
import os
import sys
import json
import urllib.request
import urllib.parse
from pathlib import Path

BASE_URL = "https://api.openverse.org/v1/audio/"
STATS_URL = "https://api.openverse.org/v1/audio/stats/"
USER_AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) RAVIX-Audio/1.0"

def get_cache_dir():
    app_data = Path(os.environ.get("LOCALAPPDATA", "")) / "Programs" / "RAVIX" / "Data" / "sfx_cache" / "openverse"
    app_data.mkdir(parents=True, exist_ok=True)
    return app_data

def search_local_library(query):
    """Search local Kenney CC0 and uisfx index first for 0ms instant response."""
    results = []
    q = query.lower().strip()
    root = Path(os.environ.get("LOCALAPPDATA", "")) / "Programs" / "RAVIX"
    index_file = root / "RAVIX AI Models" / "Real-SFX" / "library_index.json"
    
    if index_file.exists():
        try:
            with open(index_file, "r", encoding="utf-8") as f:
                data = json.load(f)
                sounds = data.get("sounds", [])
                for s in sounds:
                    name = s.get("name", "")
                    tags = " ".join(s.get("tags", []))
                    role = s.get("role", "")
                    path = s.get("path", "")
                    if q in name.lower() or q in tags.lower() or q in role.lower():
                        results.append({
                            "id": "local_" + Path(path).stem,
                            "title": name or Path(path).stem,
                            "creator": "RAVIX Local CC0 (Kenney/uisfx)",
                            "url": path,
                            "audio_url": path,
                            "license": "cc0",
                            "duration": s.get("duration", 0),
                            "tags": s.get("tags", []),
                            "source": "local",
                            "is_local": True
                        })
        except Exception:
            pass
    return results

def search_sounds(query, page=1, page_size=15, license_type="cc0"):
    """
    Search Openverse for free CC0 audio recordings.
    """
    local_matches = search_local_library(query)
    params = {
        "q": query,
        "license": license_type,
        "page": page,
        "page_size": page_size
    }
    url = f"{BASE_URL}?{urllib.parse.urlencode(params)}"
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT, "Accept": "application/json"})
    
    online_results = []
    result_count = len(local_matches)
    try:
        with urllib.request.urlopen(req, timeout=18) as resp:
            data = json.loads(resp.read().decode("utf-8"))
            result_count += data.get("result_count", 0)
            for item in data.get("results", []):
                online_results.append({
                    "id": item.get("id"),
                    "title": item.get("title") or "Untitled Sound",
                    "creator": item.get("creator") or "Unknown",
                    "creator_url": item.get("creator_url"),
                    "url": item.get("url"),
                    "foreign_landing_url": item.get("foreign_landing_url"),
                    "license": item.get("license"),
                    "duration": item.get("duration"),
                    "tags": [t.get("name") for t in item.get("tags", []) if isinstance(t, dict)],
                    "source": "openverse",
                    "is_local": False
                })
    except Exception as e:
        # Fallback gracefully to local matches if remote timed out
        pass

    combined = local_matches + online_results
    return {
        "ok": True,
        "result_count": result_count,
        "page": page,
        "results": combined[:page_size]
    }

def download_sound(audio_url, filename=None, destination_dir=None):
    """
    Download sound file directly to the given folder or RAVIX cache.
    """
    dest_dir = Path(destination_dir) if destination_dir else get_cache_dir()
    dest_dir.mkdir(parents=True, exist_ok=True)
    
    if not filename:
        parsed = urllib.parse.urlparse(audio_url)
        filename = Path(parsed.path).name or "sfx_sound.mp3"
        if not any(filename.endswith(ext) for ext in [".mp3", ".wav", ".ogg", ".flac"]):
            filename += ".mp3"
            
    safe_filename = "".join(c for c in filename if c.isalnum() or c in ("-", "_", ".")).strip()
    target_path = dest_dir / safe_filename
    
    req = urllib.request.Request(audio_url, headers={"User-Agent": USER_AGENT})
    try:
        with urllib.request.urlopen(req, timeout=30) as resp, open(target_path, "wb") as out:
            out.write(resp.read())
        return {
            "ok": True,
            "path": str(target_path),
            "filename": safe_filename,
            "bytes": target_path.stat().st_size
        }
    except Exception as e:
        return {"ok": False, "error": str(e)}

def check_status():
    """Verify Openverse API connectivity via stats endpoint."""
    try:
        req = urllib.request.Request(STATS_URL, headers={"User-Agent": USER_AGENT})
        with urllib.request.urlopen(req, timeout=6) as resp:
            data = json.loads(resp.read().decode("utf-8"))
            total_audio = sum(s.get("media_count", 0) for s in data if isinstance(s, dict))
            return {
                "ok": True,
                "api_live": True,
                "available_sources": [s.get("display_name") for s in data if isinstance(s, dict)],
                "total_catalog_media": total_audio
            }
    except Exception as e:
        return {"ok": False, "api_live": False, "error": str(e)}

if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description="Openverse CC0 Sound Client for RAVIX")
    subparsers = parser.add_subparsers(dest="cmd")
    
    s_parser = subparsers.add_parser("search")
    s_parser.add_argument("query", help="Keywords to search for")
    s_parser.add_argument("--page", type=int, default=1)
    s_parser.add_argument("--size", type=int, default=10)
    
    d_parser = subparsers.add_parser("download")
    d_parser.add_argument("url", help="Direct audio URL to download")
    d_parser.add_argument("--out", help="Target output directory")
    d_parser.add_argument("--name", help="Custom output filename")
    
    subparsers.add_parser("status")
    args = parser.parse_args()
    
    if args.cmd == "search":
        print(json.dumps(search_sounds(args.query, args.page, args.size), indent=2))
    elif args.cmd == "download":
        print(json.dumps(download_sound(args.url, filename=args.name, destination_dir=args.out), indent=2))
    elif args.cmd == "status":
        print(json.dumps(check_status(), indent=2))
    else:
        parser.print_help()
