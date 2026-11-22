"""Import explicitly scene-named Flow project media without guessing order."""
import hashlib
import re
import shutil
import tempfile
import zipfile
from pathlib import Path, PurePosixPath

MEDIA = {'.jpg', '.jpeg', '.png', '.webp', '.mp4', '.mov', '.mkv', '.webm'}
NAME = re.compile(r'^scene[ _-]*0*(\d+)(?:_[0-9a-f]{8,})?$', re.IGNORECASE)


def digest(path):
    h = hashlib.sha256()
    with Path(path).open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()


def import_scene_zip(archive, scenes, destination):
    archive = Path(archive).resolve(strict=True)
    expected = {str(int(str(scene['id']))) for scene in scenes}
    if not expected or len(expected) != len(scenes):
        raise ValueError('Scene IDs must be unique numbers')
    chosen = {}
    with zipfile.ZipFile(archive) as z:
        for info in z.infolist():
            path = PurePosixPath(info.filename.replace('\\', '/'))
            if info.is_dir() or path.suffix.lower() not in MEDIA:
                continue
            match = NAME.fullmatch(path.stem)
            if not match:
                continue
            sid = str(int(match.group(1)))
            if sid not in expected or sid in chosen:
                raise ValueError('Unknown or duplicate scene file: ' + path.name)
            if info.file_size > 2 * 1024**3 or info.file_size < 1:
                raise ValueError('Invalid scene file size: ' + path.name)
            chosen[sid] = info
        if set(chosen) != expected:
            raise ValueError('Missing exactly named scene files: ' + ', '.join(sorted(expected - set(chosen), key=int)))
        destination = Path(destination)
        destination.mkdir(parents=True, exist_ok=True)
        target = destination / ('flow-zip-' + digest(archive)[:16])
        with tempfile.TemporaryDirectory(prefix='flow-import-', dir=destination) as tmp:
            temp = Path(tmp)
            result = []
            for sid in sorted(expected, key=int):
                info = chosen[sid]
                filename = 'Scene ' + sid.zfill(2) + Path(info.filename).suffix.lower()
                with z.open(info) as source, (temp / filename).open('wb') as output:
                    shutil.copyfileobj(source, output)
                result.append({'scene_id': sid, 'path': str(target / filename)})
            if target.exists():
                for item in result:
                    existing = Path(item['path'])
                    if not existing.is_file() or digest(existing) != digest(temp / existing.name):
                        raise ValueError('Existing imported scene files differ; preserve and inspect them')
            else:
                shutil.move(str(temp), str(target))
            return result
