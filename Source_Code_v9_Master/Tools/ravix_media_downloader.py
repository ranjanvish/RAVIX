"""
RAVIX Unified Media Downloader Engine (v1.2)
Seamless Quad-Engine Media Ingestion:
  1. yt-dlp: Primary Video & Audio stream extraction
  2. curl_cffi: Real-browser TLS / JA3 impersonation (Chrome/Safari) to bypass Cloudflare and bot checks
  3. gallery-dl: Image gallery, carousel, Pinterest, ArtStation, and photo album extraction
  4. FFmpeg: Best-quality stream merging (DASH 1080p/4K video + audio) and transcoding
"""

import sys
import os
import shutil
import subprocess
import json
import re
from urllib.parse import unquote
from pathlib import Path

# Identify binaries
PYTHON_EXE = sys.executable
YTDLP_EXE = shutil.which('yt-dlp') or r'C:\Users\ranja\AppData\Local\Programs\Python\Python313\Scripts\yt-dlp.EXE'
GALLERY_DL_EXE = shutil.which('gallery-dl') or r'C:\Users\ranja\AppData\Local\Programs\Python\Python313\Scripts\gallery-dl.EXE'
FFMPEG_EXE = shutil.which('ffmpeg') or r'C:\Users\ranja\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-9.0.2-full_build\bin\ffmpeg.EXE'
FFMPEG_DIR = os.path.dirname(FFMPEG_EXE) if FFMPEG_EXE and os.path.exists(FFMPEG_EXE) else None

DEFAULT_OUTPUT_DIR = os.path.join(os.path.expanduser('~'), 'Downloads')

# Domains primarily suited for gallery-dl
IMAGE_GALLERY_DOMAINS = [
    'pinterest.com', 'pin.it', 'artstation.com', 'deviantart.com',
    'flickr.com', 'imgur.com', 'pixiv.net', 'danbooru.', 'gelbooru.',
    'safebooru.', 'wallpaperflare.com', 'alphacoders.com', 'wikimedia.org',
    'wikipedia.org'
]

def is_image_gallery_url(url: str) -> bool:
    u = url.lower()
    return any(dom in u for dom in IMAGE_GALLERY_DOMAINS)

def is_pexels_photo_url(url: str) -> bool:
    u = url.lower()
    return 'pexels.com/photo/' in u or ('pexels.com' in u and '/video/' not in u)

def is_video_url(url: str) -> bool:
    u = url.lower()
    if '/video/' in u or 'youtube.com' in u or 'youtu.be' in u or 'tiktok.com' in u or 'vimeo.com' in u:
        return True
    return False

def download_video_ytdlp(url: str, output_dir: str = DEFAULT_OUTPUT_DIR, impersonate: str = "chrome") -> dict:
    """Download video with yt-dlp + curl_cffi impersonation + FFmpeg muxing."""
    os.makedirs(output_dir, exist_ok=True)
    out_template = os.path.join(output_dir, '%(title).100s [%(id)s].%(ext)s')

    cmd = [
        YTDLP_EXE,
        url,
        '--output', out_template,
        '--format', 'bestvideo[ext=mp4]+bestaudio[ext=m4a]/best[ext=mp4]/best',
        '--merge-output-format', 'mp4',
        '--no-playlist',
        '--no-overwrites',
        '--print-json'
    ]

    if impersonate:
        cmd.extend(['--impersonate', impersonate])

    if FFMPEG_DIR:
        cmd.extend(['--ffmpeg-location', FFMPEG_DIR])

    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
        output_text = proc.stdout
        err_text = proc.stderr

        meta = None
        for line in output_text.splitlines():
            line_s = line.strip()
            if line_s.startswith('{') and line_s.endswith('}'):
                try:
                    meta = json.loads(line_s)
                    break
                except Exception:
                    pass

        downloaded_file = None
        if meta:
            filename = meta.get('_filename')
            if filename and os.path.exists(filename):
                downloaded_file = filename
            elif meta.get('filename') and os.path.exists(meta.get('filename')):
                downloaded_file = meta.get('filename')

        if not downloaded_file:
            for line in (output_text + "\n" + err_text).splitlines():
                if '[download] Destination:' in line:
                    dest = line.split('[download] Destination:', 1)[1].strip()
                    if os.path.exists(dest):
                        downloaded_file = dest
                elif '[Merger] Merging formats into' in line:
                    dest = line.split('[Merger] Merging formats into', 1)[1].strip().strip('"')
                    if os.path.exists(dest):
                        downloaded_file = dest

        if proc.returncode == 0:
            return {
                "ok": True,
                "engine": f"yt-dlp (curl_cffi:{impersonate} + ffmpeg)",
                "url": url,
                "title": meta.get('title', 'Unknown') if meta else 'Media Download',
                "duration": meta.get('duration') if meta else None,
                "file": downloaded_file,
                "files": [downloaded_file] if downloaded_file else [],
                "output_dir": output_dir,
                "returncode": 0
            }
        else:
            return {
                "ok": False,
                "engine": "yt-dlp",
                "url": url,
                "error": err_text or output_text,
                "returncode": proc.returncode
            }
    except Exception as ex:
        return {
            "ok": False,
            "engine": "yt-dlp",
            "url": url,
            "error": str(ex)
        }

def download_gallery_dl(url: str, output_dir: str = DEFAULT_OUTPUT_DIR) -> dict:
    """Download images/galleries with gallery-dl."""
    os.makedirs(output_dir, exist_ok=True)
    cmd = [
        GALLERY_DL_EXE,
        '--dest', output_dir,
        url
    ]

    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
        output_text = proc.stdout
        err_text = proc.stderr

        downloaded_files = []
        for line in output_text.splitlines():
            line_s = line.strip()
            if (line_s.startswith('C:\\') or line_s.startswith(output_dir)) and os.path.exists(line_s):
                downloaded_files.append(line_s)

        if proc.returncode == 0 and downloaded_files:
            return {
                "ok": True,
                "engine": "gallery-dl",
                "url": url,
                "file": downloaded_files[0] if len(downloaded_files) == 1 else None,
                "files": downloaded_files,
                "count": len(downloaded_files),
                "output_dir": output_dir,
                "returncode": 0
            }
        else:
            return {
                "ok": False,
                "engine": "gallery-dl",
                "url": url,
                "error": err_text or output_text,
                "returncode": proc.returncode
            }
    except Exception as ex:
        return {
            "ok": False,
            "engine": "gallery-dl",
            "url": url,
            "error": str(ex)
        }

def download_photo_curl_cffi(url: str, output_dir: str = DEFAULT_OUTPUT_DIR) -> dict:
    """Download Cloudflare-protected photos (like Pexels) using curl_cffi with real Chrome TLS impersonation."""
    try:
        from curl_cffi import requests
    except ImportError:
        return {"ok": False, "error": "curl_cffi is not installed."}

    os.makedirs(output_dir, exist_ok=True)
    s = requests.Session(impersonate='chrome')
    
    try:
        r = s.get(url)
        if r.status_code != 200:
            return {"ok": False, "error": f"HTTP {r.status_code} while fetching page."}

        html = r.text
        img_url = None

        # 1. Search for direct download link (dl=...)
        dl_match = re.search(r'https://images\.pexels\.com/photos/\d+/[^\s"\'<>]+\?cs=srgb&amp;dl=[^\s"\'<>]+', html)
        if dl_match:
            img_url = dl_match.group(0).replace('&amp;', '&')
        else:
            # 2. Search for meta og:image or high-res photo link
            og = re.search(r'<meta property="og:image" content="([^"]+)"', html)
            if og:
                img_url = og.group(1).replace('&amp;', '&')
            else:
                matches = re.findall(r'https://images\.pexels\.com/photos/\d+/[^\s"\'<>]+', html)
                if matches:
                    img_url = matches[0].replace('&amp;', '&')

        if not img_url:
            return {"ok": False, "error": "Could not extract high-resolution image URL from page."}

        # Filename extraction
        fn_match = re.search(r'dl=([^&]+)', img_url)
        if fn_match:
            filename = unquote(fn_match.group(1))
        else:
            m_id = re.search(r'(\d+)', url)
            photo_id = m_id.group(1) if m_id else 'photo'
            slug_match = re.search(r'/photo/([^/]+)-\d+', url)
            slug = slug_match.group(1) if slug_match else 'pexels-photo'
            filename = f"{slug}-{photo_id}.jpg"

        dest = os.path.join(output_dir, filename)

        # Download the image binary
        resp = s.get(img_url)
        if resp.status_code == 200 and len(resp.content) > 1000:
            with open(dest, 'wb') as f:
                f.write(resp.content)
            return {
                "ok": True,
                "engine": "curl_cffi (Chrome impersonate)",
                "url": url,
                "file": dest,
                "files": [dest],
                "size_bytes": os.path.getsize(dest),
                "output_dir": output_dir
            }
        else:
            return {"ok": False, "error": f"Failed to download image file. Status: {resp.status_code}"}
    except Exception as ex:
        return {"ok": False, "error": str(ex)}

def download_single_media(url: str, output_dir: str = DEFAULT_OUTPUT_DIR, media_type: str = "auto") -> dict:
    url = url.strip()
    if not url:
        return {"ok": False, "error": "Empty URL provided."}

    # 1. Pexels Photo URLs -> curl_cffi with Chrome impersonation
    if is_pexels_photo_url(url):
        res = download_photo_curl_cffi(url, output_dir)
        if res.get("ok"):
            return res
        return download_gallery_dl(url, output_dir)

    # 2. Known Image Galleries (Wikimedia, Pinterest, ArtStation, etc.)
    if media_type == "image" or is_image_gallery_url(url):
        res = download_gallery_dl(url, output_dir)
        if res.get("ok"):
            return res
        res_curl = download_photo_curl_cffi(url, output_dir)
        if res_curl.get("ok"):
            return res_curl
        if media_type == "auto":
            return download_video_ytdlp(url, output_dir)
        return res

    # 3. Known Video URLs (Pexels video, YouTube, etc.)
    if media_type == "video" or is_video_url(url):
        res = download_video_ytdlp(url, output_dir, impersonate="chrome")
        if res.get("ok"):
            return res
        res_safari = download_video_ytdlp(url, output_dir, impersonate="safari")
        if res_safari.get("ok"):
            return res_safari
        return res

    # 4. Generic Auto Mode
    res_video = download_video_ytdlp(url, output_dir, impersonate="chrome")
    if res_video.get("ok"):
        return res_video

    res_gallery = download_gallery_dl(url, output_dir)
    if res_gallery.get("ok"):
        return res_gallery

    res_curl = download_photo_curl_cffi(url, output_dir)
    if res_curl.get("ok"):
        return res_curl

    return res_video

def download_media(url_or_urls, output_dir: str = DEFAULT_OUTPUT_DIR, media_type: str = "auto") -> dict:
    """
    Unified entry point supporting both single URL and multiple/batch URLs.
    """
    if isinstance(url_or_urls, str):
        # Extract all URLs if string contains multiple lines or space-separated URLs
        lines = [line.strip() for line in url_or_urls.replace(',', '\n').splitlines() if line.strip()]
        urls = []
        for l in lines:
            found = re.findall(r'https?://[^\s<>"]+', l)
            if found:
                urls.extend(found)
            elif l.startswith('http://') or l.startswith('https://'):
                urls.append(l)
    elif isinstance(url_or_urls, list):
        urls = [str(u).strip() for u in url_or_urls if str(u).strip()]
    else:
        urls = [str(url_or_urls).strip()]

    if not urls:
        return {"ok": False, "error": "No valid URLs provided."}

    if len(urls) == 1:
        single = download_single_media(urls[0], output_dir, media_type)
        is_ok = bool(single.get("ok"))
        return {
            "ok": is_ok,
            "batch": False,
            "total": 1,
            "succeeded": 1 if is_ok else 0,
            "successful": 1 if is_ok else 0,
            "failed": 0 if is_ok else 1,
            "output_dir": output_dir,
            "results": [single],
            "items": [single],
            "file": single.get("file"),
            "engine": single.get("engine")
        }

    # Batch processing
    items = []
    success_count = 0
    for u in urls:
        r = download_single_media(u, output_dir, media_type)
        items.append(r)
        if r.get("ok"):
            success_count += 1

    return {
        "ok": success_count > 0,
        "batch": True,
        "total": len(urls),
        "succeeded": success_count,
        "successful": success_count,
        "failed": len(urls) - success_count,
        "output_dir": output_dir,
        "results": items,
        "items": items
    }

if __name__ == '__main__':
    if len(sys.argv) < 2:
        print("Usage: python ravix_media_downloader.py <URL(s)> [OUTPUT_DIR] [auto|video|image]")
        sys.exit(1)

    target_input = sys.argv[1]
    target_out = sys.argv[2] if len(sys.argv) > 2 else DEFAULT_OUTPUT_DIR
    target_type = sys.argv[3] if len(sys.argv) > 3 else "auto"

    print(f"[*] RAVIX Media Downloader starting...", file=sys.stderr)
    result = download_media(target_input, target_out, target_type)
    print(json.dumps(result, indent=2))
    sys.exit(0 if result.get("ok") else 1)
