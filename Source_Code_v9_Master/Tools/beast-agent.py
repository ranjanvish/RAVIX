import argparse
import json
import pathlib
import subprocess
import sys

CLI = r'C:\Users\ranja\Documents\Codex\work\beast\apps\cli\dist\bin\vidbee.mjs'


def run_beast(args):
    result = subprocess.run(['node', CLI, '--vidbee-no-autostart', *args], capture_output=True, text=True, encoding='utf-8')
    try:
        response = json.loads(result.stdout)
    except json.JSONDecodeError as exc:
        raise RuntimeError('Beast returned no valid result; inspect its queue before retrying') from exc
    if not response.get('ok'):
        raise RuntimeError(str(response.get('message') or response.get('code') or 'Beast failed'))
    return response


def choose(formats):
    candidates = []
    for item in formats:
        if item.get('vcodec') in (None, 'none') or 'storyboard' in (item.get('format_note') or '').lower():
            continue
        width, height = item.get('width'), item.get('height')
        if not width or not height:
            continue
        resolution = min(width, height)
        if resolution <= 1080:
            candidates.append((resolution, item.get('tbr') or 0, item))
    if not candidates:
        raise RuntimeError('No verified video dimensions at or below 1080p; inspect formats manually')
    return max(candidates, key=lambda item: (item[0], item[1]))[2]


def main():
    parser = argparse.ArgumentParser(description='Download through Beast Desktop with a 1080p maximum')
    parser.add_argument('url')
    parser.add_argument('project_root', type=pathlib.Path)
    parser.add_argument('--folder', default='Beast Downloads')
    args = parser.parse_args()
    if (not args.project_root.is_dir() or args.folder in ('.', '..') or
            pathlib.Path(args.folder).name != args.folder or '/' in args.folder or '\\' in args.folder):
        raise RuntimeError('Project root must exist and folder must be a single folder name')
    probe = run_beast(['-J', '--no-playlist', args.url])
    info = json.loads(probe['ytDlp']['stdout'])
    video = choose(info.get('formats', []))
    format_id = video['format_id']
    if video.get('acodec') in (None, 'none'):
        format_id += '+ba/b'
    folder = args.project_root / args.folder
    folder.mkdir(exist_ok=True)
    output = str(folder / '%(title).160B [%(id)s].%(ext)s')
    result = run_beast(['--vidbee-wait', '--no-overwrites', '--no-playlist', '-f', format_id, '-o', output, args.url])
    task = result.get('task') or {}
    if task.get('status') != 'completed':
        raise RuntimeError(f"Beast task {task.get('id')} did not complete; inspect its queue")
    path = (task.get('output') or {}).get('filePath')
    if not path or not pathlib.Path(path).is_file():
        raise RuntimeError('Beast reported completion without a verified output file')
    check = subprocess.run(['ffprobe', '-v', 'error', '-show_streams', '-show_format', '-of', 'json', path], capture_output=True, text=True, check=True)
    streams = json.loads(check.stdout)['streams']
    v = next((s for s in streams if s.get('codec_type') == 'video'), None)
    if not v or min(v.get('width', 0), v.get('height', 0)) > 1080:
        raise RuntimeError('Downloaded video dimensions could not be verified')
    print(json.dumps({'task_id': task['id'], 'path': path, 'width': v['width'], 'height': v['height'], 'codec': v.get('codec_name'), 'audio': any(s.get('codec_type') == 'audio' for s in streams)}, ensure_ascii=False))


if __name__ == '__main__':
    try:
        main()
    except Exception as exc:
        print(str(exc), file=sys.stderr)
        sys.exit(1)
