"""Reference Director: evidence, editable shot recipes, cached rendering and review.

Local measurements are not semantic judgements. Connected agents supply observations
and asset choices. No external generator is called by this module.
"""
from pathlib import Path
import copy
import hashlib
import json
import math
import re
import shutil
import subprocess
import time
import uuid
import wave

VERSION = 1
MODES = ('same_look', 'same_edit', 'recreate_scene')
IMAGE = {'.jpg', '.jpeg', '.png', '.webp'}
ACTIONS = ('director_configure', 'director_analyze', 'director_observe',
           'director_plan', 'director_recipe', 'director_render', 'director_compare',
           'director_review', 'director_repair', 'director_save_pack',
           'director_apply_pack', 'director_job_receipt')


def sha(path):
    with open(path, 'rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def signature(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=False,
                                    allow_nan=False).encode()).hexdigest()


def write(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temp = path.with_name(path.name + '.' + uuid.uuid4().hex + '.tmp')
    temp.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False), encoding='utf-8')
    temp.replace(path)


def run(args, cwd=None, timeout=180):
    p = subprocess.run(args, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                       timeout=timeout, creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
    if p.returncode:
        raise ValueError(p.stderr.decode('utf-8', 'replace')[-2500:])
    return p.stdout


def probe(path):
    return json.loads(run(['ffprobe', '-v', 'error', '-show_streams', '-show_format', '-of', 'json', str(path)]))


def number(value, low, high, label):
    if isinstance(value, bool):
        raise ValueError(label + ' must be a number')
    n = float(value)
    if not math.isfinite(n) or not low <= n <= high:
        raise ValueError(label + f' must be between {low} and {high}')
    return n


def color(value):
    if not re.fullmatch(r'#[0-9a-fA-F]{6}', str(value)):
        raise ValueError('Use a six-digit hex color')
    return value.lower()


def fresh(s):
    d = s.get('director')
    if not d:
        raise ValueError('Configure Reference Director first')
    return d


def reference_set(s):
    return signature(sorted((m['path'], m['sha256']) for m in refs(s)))


def verify_analysis(s, d):
    analysis=d.get('analysis')
    if not analysis: raise ValueError('Analyze references first')
    analyzed=signature(sorted((r['path'],r['sha256']) for r in analysis['references']))
    if analyzed!=reference_set(s): raise ValueError('Reference attachments changed; analyze again')
    for r in analysis['references']:
        if sha(r['path'])!=r['sha256']: raise ValueError('Reference changed; analyze again')


def invalidate_composition(s, d):
    for key in ('render','comparison','review','sample_approval'): d.pop(key,None)
    if s.get('director_assets_installed'):
        invalidate_delivery(s)
        s.pop('style_review',None)
        s.pop('style_blueprint',None)
        s.pop('director_assets_installed',None)
        s['stage']='assets';s['status']='ready'


def refs(s):
    return [m for m in s.get('materials', []) if m['role'] == 'style_reference']


def timeline_hash(s):
    return signature({'scenes': s.get('scenes', []), 'fps': s['fps'], 'size': s['size'],
                      'audio': s['inputs']['audio_hash']})


def guidance(s):
    d = s.get('director', {})
    if not d: return None
    if not d.get('analysis'): return 'director_analyze: measure references and extract timestamped images; inspect actual motion before observations.'
    if not d.get('observations'): return 'Inspect reference sample frames and actual intervals, then director_observe with timestamped evidence. Measurements alone do not identify style.'
    if not d.get('recipe') or d['recipe'].get('timeline_hash')!=timeline_hash(s): return 'After exact word alignment and scenes, director_plan; then director_recipe to choose real assets, motion and text layers.'
    if not d.get('render'): return 'Review the recipe, resolve missing assets, then director_render with scope=sample before full rendering.'
    if not d.get('comparison'): return 'director_compare measures the rendered shots; inspect reference/output and audio, then director_review.'
    if not d.get('review', {}).get('passed'): return 'Review every rendered shot and audio; director_repair fixes selected shots within the retry limit.'
    return 'Sample approved: director_render scope=full. After full approval, use the existing final render/review/export workflow.' if d['render']['scope'] == 'sample' else 'Director full render reviewed. Final workflow review and export are still required.'


def guide():
    return {'version': VERSION, 'actions': ACTIONS, 'modes': MODES,
            'sequence': ['configure', 'analyze', 'observe', 'plan', 'recipe', 'render sample', 'compare', 'review/repair', 'render full', 'compare', 'review', 'advance', 'final review/export'],
            'observation_contract': {'reference_id': 'r1', 'start': 0, 'end': 2,
                                     'category': 'composition|look|motion|editing|text|sound',
                                     'description': 'Actual observed detail', 'confidence': '0..1', 'basis': 'frames|video|audio'},
            'recipe_contract': 'director_plan returns a draft. director_recipe accepts data.recipe with all shots. Each shot needs scene_id, renderer=local|flow|hyperframes|tesseract, asset {path,source_in,source_out}, background #RRGGBB, fit cover|contain, zoom [1,1.08], fade_seconds [0.1,0.1], text_layers [{text,start,end,x,y,font,size,color,outline,animation,fade_ms}]. x/y are 0..1; times relative to shot; animations fade|rise|none. Generation stays with connected agent and durable job receipts.',
            'reviews': 'director_review needs render_id, findings, audio_checked=true, and one {scene_id,passed,findings} for every rendered shot. Sample approval is required before full render.',
            'repair': 'director_repair accepts scene_ids and optional patches [{scene_id, changes:{...}}]. It invalidates approvals; director_render reuses verified unchanged scene caches. Provider generation needs agent action and a saved job receipt.',
            'limits': 'No pixel-perfect guarantee. Image references provide no observed motion. Palette/frame-difference/audio-onset metrics are proxies, not semantic similarity or beat truth. External costs require an explicit budget; unknown-price jobs require explicit cost acknowledgement.'}


try:
    import numpy as np
    from PIL import Image
except ImportError:
    np = None
    Image = None


def frame_metrics(path):
    if np is None or Image is None:
        raise ImportError("numpy and Pillow are required for frame_metrics; install them with: pip install numpy Pillow")
    with Image.open(path) as im:
        rgb = np.asarray(im.convert('RGB').resize((96, 96)), dtype=np.float32) / 255
        thumb = im.convert('RGB').resize((96, 96)).quantize(colors=5)
        palette = thumb.getpalette()
        colors = sorted(thumb.getcolors(), reverse=True)
        dominant = [{'hex': '#%02x%02x%02x' % tuple(palette[idx*3:idx*3+3]),
                     'share': round(count / 9216, 4)} for count, idx in colors]
    gray = rgb @ np.array([.2126, .7152, .0722])
    return {'luma': round(float(gray.mean()), 4), 'contrast': round(float(gray.std()), 4),
            'palette': dominant, 'rgb_mean': [round(float(x), 4) for x in rgb.mean(axis=(0, 1))]}, gray


def audio_onsets(path, folder, duration):
    import numpy as np
    dst = folder / 'audio-analysis.wav'
    run(['ffmpeg', '-v', 'error', '-y', '-i', str(path), '-t', str(min(duration, 600)),
         '-vn', '-ac', '1', '-ar', '8000', '-c:a', 'pcm_s16le', str(dst)])
    with wave.open(str(dst), 'rb') as w:
        a = np.frombuffer(w.readframes(w.getnframes()), dtype='<i2').astype(float) / 32768
    a = a[:len(a)//160*160].reshape(-1, 160)
    energy = np.sqrt((a*a).mean(axis=1)) if len(a) else np.array([])
    diff = np.diff(energy, prepend=0)
    threshold = max(.015, float(np.percentile(diff, 90))) if len(diff) else 1
    points = []
    for i in range(1, len(diff)-1):
        t = round(i*.02, 3)
        if diff[i] > threshold and diff[i] >= diff[i-1] and diff[i] > diff[i+1] and (not points or t-points[-1] >= .18): points.append(t)
    return {'onset_candidates': points[:500], 'method': '20ms RMS energy rise; includes speech, not verified musical beats',
            'coverage_seconds': min(duration, 600)}


def analyze(s, d, folder, data):
    from PIL import Image, ImageDraw
    selected = refs(s)
    if not selected: raise ValueError('Attach a style_reference image or video first')
    if len(selected) > 12: raise ValueError('Use at most 12 style references per analysis')
    interval = number(data.get('sample_interval', .5), .1, 10, 'sample_interval')
    max_frames = int(number(data.get('max_frames', 120), 4, 240, 'max_frames'))
    generation = folder / ('analysis-' + uuid.uuid4().hex[:12])
    result = []
    for index, material in enumerate(selected):
        path = Path(material['path']).resolve(strict=True)
        h = sha(path)
        if h != material['sha256']: raise ValueError('Reference changed; reattach the current file')
        info = probe(path)
        video = next((v for v in info['streams'] if v['codec_type'] == 'video'), None)
        if not video: raise ValueError('Style reference has no visual stream')
        still = path.suffix.lower() in IMAGE
        duration = 0 if still else float(info['format']['duration'])
        if duration > 600: raise ValueError('Trim references longer than 10 minutes before analysis')
        target = generation / ('r'+str(index+1)); target.mkdir(parents=True)
        step = max(interval, duration/max_frames) if not still else 0
        times = [0] if still else [round(i*step, 6) for i in range(min(max_frames, max(1, math.ceil(duration/step))))]
        if still:
            run(['ffmpeg', '-v', 'error', '-y', '-i', str(path), '-vf', 'scale=480:-2', '-frames:v', '1', str(target/'frame-000001.jpg')])
        else:
            run(['ffmpeg', '-v', 'error', '-y', '-i', str(path), '-vf', f'fps=1/{step}:start_time=0,scale=480:-2',
                 '-frames:v', str(len(times)), '-q:v', '3', str(target/'frame-%06d.jpg')])
        frames = []; previous = None
        for n, frame in enumerate(sorted(target.glob('frame-*.jpg'))):
            metrics, gray = frame_metrics(frame)
            motion = None if previous is None else round(float(abs(gray-previous).mean()), 4)
            frames.append({'path': str(frame), 'time': times[n], 'measurements': metrics,
                           'frame_difference': motion})
            previous = gray
        if not frames: raise ValueError('No reference frames decoded')
        cuts = []
        if not still:
            p = subprocess.run(['ffmpeg', '-hide_banner', '-i', str(path), '-vf',
                                "scale=160:-2,select='gt(scene,0.30)',showinfo", '-an', '-f', 'null', '-'],
                               stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=180,
                               creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
            if p.returncode: raise ValueError('Reference cut detection failed')
            cuts = [float(t) for t in re.findall(r'pts_time:([0-9.]+)', p.stderr.decode('utf-8', 'replace'))][:1000]
        # Compact overview is a sampling aid; original intervals remain available.
        count = min(24, len(frames)); ids = sorted(set(round(i*(len(frames)-1)/max(1, count-1)) for i in range(count)))
        sheet = Image.new('RGB', (720, math.ceil(len(ids)/6)*154), '#151b26'); draw = ImageDraw.Draw(sheet)
        for cell, n in enumerate(ids):
            im = Image.open(frames[n]['path']); im.thumbnail((114, 125))
            x, y = (cell%6)*120, (cell//6)*154
            sheet.paste(im, (x+(114-im.width)//2, y))
            draw.text((x+3, y+130), f"{frames[n]['time']:.2f}s", fill='white')
        sheet.save(target/'contact.jpg')
        audio = audio_onsets(path, target, duration) if any(x['codec_type']=='audio' for x in info['streams']) else None
        result.append({'id': 'r'+str(index+1), 'path': str(path), 'sha256': h, 'kind': 'image' if still else 'video',
                       'duration': duration, 'width': video['width'], 'height': video['height'], 'frames': frames,
                       'contact_sheet': str(target/'contact.jpg'), 'sample_interval': step,
                       'cut_candidates': cuts, 'audio': audio, 'status': 'measured_not_semantically_reviewed'})
    d['analysis'] = {'id': generation.name, 'references': result, 'created': time.time(),
                     'limitations': ['Cut candidates need review; flashes and motion can cause false detections.',
                                     'Frame sampling can miss short events; inspect original intervals.',
                                     'Image references contain no observed motion or audio.']}
    for k in ('observations', 'recipe', 'render', 'comparison', 'review'): d.pop(k, None)
    write(generation/'analysis.json', d['analysis'])


def observe(s, d, data):
    verify_analysis(s,d)
    analysis = d.get('analysis')
    if not analysis: raise ValueError('Analyze references first')
    by_id = {x['id']: x for x in analysis['references']}
    items = data.get('observations', [])
    if not items: raise ValueError('Actual timestamped observations required')
    clean = []
    for item in items:
        ref = by_id.get(item.get('reference_id'))
        if not ref: raise ValueError('Unknown reference_id')
        start = number(item.get('start', 0), 0, ref['duration'], 'observation start')
        end = number(item.get('end', start), start, ref['duration'], 'observation end')
        category = item.get('category'); basis = item.get('basis')
        if category not in ('composition', 'look', 'motion', 'editing', 'text', 'sound'): raise ValueError('Unknown observation category')
        if basis not in ('frames', 'video', 'audio'): raise ValueError('Observation basis must be frames, video or audio')
        if ref['kind']=='image' and (category in ('motion', 'editing', 'sound') or basis!='frames'): raise ValueError('A still image cannot establish motion, editing or sound')
        description = str(item.get('description', '')).strip()
        if len(description)<12: raise ValueError('Describe what was actually observed')
        clean.append(dict(reference_id=ref['id'], start=start, end=end, category=category, basis=basis,
                          description=description[:2000], confidence=number(item.get('confidence', .5), 0, 1, 'confidence')))
    if set(by_id) != {x['reference_id'] for x in clean}: raise ValueError('Inspect every attached reference')
    d['observations'] = {'analysis_id': analysis['id'], 'items': clean, 'created': time.time()}
    d.pop('recipe',None)
    invalidate_composition(s,d)


def plan(s, d):
    if not d.get('observations'): raise ValueError('Inspect references and submit observations first')
    if not s.get('words') or not s.get('scenes') or any('start_frame' not in x for x in s['scenes']):
        raise ValueError('Exact word alignment and scene breakdown must complete first')
    ref = d['analysis']['references'][0]
    # Ignore blank intro/outro frames when suggesting a palette; this is still a draft.
    usable = [f for f in ref['frames'] if .06<f['measurements']['luma']<.98] or ref['frames']
    bg = usable[len(usable)//2]['measurements']['palette'][0]['hex']
    bounds = [0] + [t for t in ref['cut_candidates'] if 0<t<ref['duration']] + ([ref['duration']] if ref['duration'] else [])
    shots = []
    for i, scene in enumerate(s['scenes']):
        asset = s.get('assets', {}).get(str(scene['id']))
        j = min(i, max(0, len(bounds)-2))
        reference = {'id': ref['id'], 'start': bounds[j] if len(bounds)>1 else 0, 'end': bounds[j+1] if len(bounds)>1 else 0}
        if d['mode']=='same_look': reference={'id':ref['id'],'start':0,'end':ref['duration']}
        shots.append({'scene_id': str(scene['id']), 'intent': scene.get('visual', ''),
                      'renderer': 'local' if asset else 'flow', 'asset': {k: asset[k] for k in ('path', 'source_in', 'source_out') if k in asset} if asset else None,
                      'reference': reference,
                      'background': bg, 'fit': 'cover', 'zoom': [1, 1], 'fade_seconds': [0, 0], 'text_layers': [],
                      'notes': ('Recreate composition/action with the new subject using a supported generation provider. ' if d['mode']=='recreate_scene' else '')+'Draft: reference interval is a candidate. Match narrative meaning and inspect assets before rendering.'})
    d['recipe'] = {'schema_version': VERSION, 'mode': d['mode'], 'timeline_hash': timeline_hash(s),
                    'analysis_id': d['analysis']['id'], 'shots': shots, 'status': 'draft',
                    'notes': 'Keep narration boundaries. Explicitly choose motion, text, soundtrack and assets; source audio is muted.'}
    for k in ('render', 'comparison', 'review'): d.pop(k, None)


def validate_recipe(s, d, recipe):
    verify_analysis(s,d)
    q = copy.deepcopy(recipe)
    if q.get('schema_version') != VERSION or q.get('timeline_hash') != timeline_hash(s): raise ValueError('Recipe timeline changed; create a new plan')
    if q.get('analysis_id') != d['analysis']['id']: raise ValueError('Reference analysis changed; recreate the recipe')
    if q.get('mode') != d['mode']: raise ValueError('Recipe mode does not match Director settings')
    scenes = {str(x['id']): x for x in s['scenes']}
    shots = q.get('shots', [])
    if [str(x.get('scene_id')) for x in shots] != list(scenes): raise ValueError('Recipe shots must cover all scenes exactly in order')
    for shot in shots:
        sid = str(shot['scene_id']); shot['scene_id'] = sid
        length = (scenes[sid]['end_frame']-scenes[sid]['start_frame'])/s['fps']
        if shot.get('renderer') not in ('local', 'flow', 'hyperframes', 'tesseract'): raise ValueError('Unsupported renderer')
        shot['background'] = color(shot.get('background', '#101018'))
        if shot.get('fit') not in ('cover', 'contain'): raise ValueError('fit must be cover or contain')
        shot['media_scale']=number(shot.get('media_scale',1),.2,1,'media_scale')
        position=shot.get('position',[.5,.5])
        if len(position)!=2: raise ValueError('position requires x and y')
        shot['position']=[number(x,0,1,'position') for x in position]
        if shot['fit']=='cover' and shot['media_scale']!=1: raise ValueError('Use contain fit to place smaller media on a background')
        zoom = shot.get('zoom', [1, 1]); fades = shot.get('fade_seconds', [0, 0])
        if len(zoom)!=2 or len(fades)!=2: raise ValueError('zoom and fade_seconds require two values')
        shot['zoom'] = [number(x, 1, 1.6, 'zoom') for x in zoom]
        shot['fade_seconds'] = [number(x, 0, length/2, 'fade') for x in fades]
        if len(shot.get('text_layers', []))>20: raise ValueError('At most 20 text layers per shot')
        for layer in shot.get('text_layers', []):
            if not str(layer.get('text', '')).strip() or len(layer['text'])>500: raise ValueError('Text layer needs 1–500 characters')
            layer['start'] = number(layer.get('start', 0), 0, length, 'text start')
            layer['end'] = number(layer.get('end', length), layer['start']+.001, length, 'text end')
            for k in ('x', 'y'): layer[k] = number(layer.get(k, .5), .05, .95, k)
            layer['size'] = number(layer.get('size', 64), 12, 200, 'font size')
            layer['color'] = color(layer.get('color', '#ffffff'))
            layer['outline'] = number(layer.get('outline', 2), 0, 8, 'outline')
            layer['fade_ms'] = int(number(layer.get('fade_ms', 100), 0, min(1000, (layer['end']-layer['start'])*500), 'fade_ms'))
            if layer.get('animation', 'fade') not in ('fade', 'rise', 'none'): raise ValueError('Unsupported text animation')
            font = str(layer.get('font', 'Nirmala UI'))
            if not re.fullmatch(r'[\w .-]{1,80}', font): raise ValueError('Invalid font family')
            layer['font'] = font
        reference = shot.get('reference', {})
        ref = next((r for r in d['analysis']['references'] if r['id']==reference.get('id')), None)
        if not ref: raise ValueError('Each shot needs an analyzed reference')
        number(reference.get('start', 0), 0, ref['duration'], 'reference start')
        number(reference.get('end', 0), reference.get('start', 0), ref['duration'], 'reference end')
        asset = shot.get('asset')
        if asset:
            p = Path(asset['path'])
            if not p.is_absolute() or not p.is_file(): raise ValueError('Shot asset must be an existing absolute file')
            info = probe(p)
            if not any(x['codec_type']=='video' for x in info['streams']): raise ValueError('Shot asset has no video/image stream')
            still = p.suffix.lower() in IMAGE
            start = number(asset.get('source_in', 0), 0, float(info.get('format', {}).get('duration', 0)) if not still else 0, 'source_in')
            end = number(asset.get('source_out', info.get('format', {}).get('duration', 0)), start+.001, float(info['format']['duration'])+.001, 'source_out') if not still else 0
            if not still and shot['zoom'] != [1, 1]: raise ValueError('Local zoom is supported for still images. Compose video camera motion with HyperFrames/Tesseract.')
            shot['asset'] = {'path': str(p.resolve()), 'source_in': start, 'source_out': end, 'sha256': sha(p), 'still': still}
    q['status'] = 'ready' if all(x.get('asset') for x in shots) else 'needs_assets'
    return q


def ass_time(t):
    cs = round(t*100); h, cs = divmod(cs, 360000); m, cs = divmod(cs, 6000); sec, cs = divmod(cs, 100)
    return f'{h}:{m:02}:{sec:02}.{cs:02}'


def ass_file(path, layers, size):
    width, height = size
    text = f'[Script Info]\nScriptType: v4.00+\nPlayResX: {width}\nPlayResY: {height}\nWrapStyle: 0\nScaledBorderAndShadow: yes\n\n[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\nStyle: Default,Nirmala UI,64,&H00FFFFFF,&H00FFFFFF,&H00101018,&H00000000,0,0,0,0,100,100,0,0,1,2,0,5,40,40,40,1\n\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n'
    for layer in layers:
        c = layer['color'].lstrip('#'); bgr = c[4:6]+c[2:4]+c[0:2]
        x, y = round(layer['x']*width), round(layer['y']*height)
        motion = f'\\move({x},{y+30},{x},{y},0,220)' if layer.get('animation')=='rise' else f'\\pos({x},{y})'
        fade = f"\\fad({layer['fade_ms']},{layer['fade_ms']})" if layer.get('animation')!='none' else ''
        tags = '{'+f"\\an5\\fn{layer['font']}\\fs{layer['size']}\\c&H{bgr}&\\bord{layer['outline']}"+motion+fade+'}'
        # User text cannot inject ASS overrides.
        content = layer['text'].replace('\\', '／').replace('{', '｛').replace('}', '｝').replace('\n', '\\N').replace('\r', '')
        text += f"Dialogue: 0,{ass_time(layer['start'])},{ass_time(layer['end'])},Default,,0,0,0,,{tags}{content}\n"
    path.write_text(text, encoding='utf-8-sig')


def render_shot(s, shot, folder):
    scene = next(x for x in s['scenes'] if str(x['id'])==shot['scene_id'])
    frames = scene['end_frame']-scene['start_frame']; fps = s['fps']; duration = frames/fps
    key = signature({'version': VERSION, 'shot': shot, 'frames': frames, 'fps': fps, 'size': s['size']})
    target = folder/'cache'/key; target.mkdir(parents=True, exist_ok=True)
    output = target/'shot.mp4'; receipt = target/'receipt.json'
    if sha(shot['asset']['path'])!=shot['asset']['sha256']: raise ValueError('Shot asset changed; resubmit recipe')
    if output.is_file() and receipt.is_file():
        r = json.loads(receipt.read_text())
        if r.get('sha256') == sha(output): return dict(r, cached=True)
    asset = shot['asset']; width, height = s['size']
    if sha(asset['path']) != asset['sha256']: raise ValueError('Shot asset changed; resubmit recipe')
    cmd = ['ffmpeg', '-v', 'error', '-y']
    if asset['still']: cmd += ['-loop', '1', '-i', asset['path']]
    else: cmd += ['-ss', str(asset['source_in']), '-t', str(min(duration, asset['source_out']-asset['source_in'])), '-i', asset['path']]
    if shot['fit']=='contain':
        box_w=max(2,int(width*shot['media_scale'])//2*2);box_h=max(2,int(height*shot['media_scale'])//2*2)
        px,py=shot['position']
        fit=f'scale={box_w}:{box_h}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)*{px}:(oh-ih)*{py}:color={shot["background"]}'
    else: fit=f'scale={width}:{height}:force_original_aspect_ratio=increase,crop={width}:{height}'
    filters = [fit, 'setsar=1']
    if asset['still'] and shot['zoom'] != [1, 1]:
        a, b = shot['zoom']
        filters += [f"zoompan=z='{a}+({b-a})*on/{max(1,frames-1)}':x='iw/2-iw/zoom/2':y='ih/2-ih/zoom/2':d=1:s={width}x{height}:fps={fps}"]
    else:
        used = duration if asset['still'] else min(duration, asset['source_out']-asset['source_in'])
        filters += [f'setpts=(PTS-STARTPTS)*{duration/used}', f'fps={fps}']
    for is_out, value in enumerate(shot['fade_seconds']):
        if value: filters += [f'fade=t={"out" if is_out else "in"}:st={duration-value if is_out else 0}:d={value}:color={shot["background"]}']
    if shot.get('text_layers'):
        ass_path = target/'layers.ass'
        ass_file(ass_path, shot['text_layers'], s['size'])
        # Use absolute path with proper escaping for FFmpeg libass
        escaped_ass = str(ass_path.resolve()).replace('\\', '/').replace(':', '\\\\:').replace("'", "\\\\'")
        filters += [f"subtitles=filename='{escaped_ass}'"]
    filters += ['tpad=stop_mode=clone:stop_duration=1']
    run(cmd+['-vf', ','.join(filters), '-frames:v', str(frames), '-an', '-c:v', 'libx264', '-preset', 'fast', '-crf', '18', '-pix_fmt', 'yuv420p', str(output)], cwd=target, timeout=600)
    info = probe(output); video = next(x for x in info['streams'] if x['codec_type']=='video')
    if int(video.get('nb_frames', -1)) != frames: raise ValueError('Shot frame count failed verification')
    result = {'scene_id': shot['scene_id'], 'path': str(output), 'sha256': sha(output), 'frames': frames, 'cache_key': key}
    write(receipt, result)
    return dict(result, cached=False)


def render(s, d, folder, data):
    recipe = validate_recipe(s, d, d.get('recipe', {}))
    if recipe['status'] != 'ready': raise ValueError('Resolve missing shot assets with the connected agent first')
    if sha(s['inputs']['audio']) != s['inputs']['audio_hash']: raise ValueError('Narration changed; align a new project')
    scope = data.get('scope', 'sample')
    if scope not in ('sample', 'full'): raise ValueError('scope must be sample or full')
    recipe_hash = signature(recipe)
    if scope=='full' and d.get('sample_approval') != recipe_hash:
        raise ValueError('Render and approve a sample of this recipe before full rendering')
    shots = recipe['shots']
    if scope=='sample':
        stop = d['settings']['sample_seconds']*s['fps']
        ids = {str(x['id']) for x in s['scenes'] if x['start_frame'] < stop}
        shots = [x for x in shots if x['scene_id'] in ids]
    outputs = [render_shot(s, shot, folder) for shot in shots]
    target = folder/('render-'+uuid.uuid4().hex[:12]); target.mkdir()
    listing = target/'concat.txt'
    listing.write_text(''.join("file '"+o['path'].replace('\\','/').replace("'", "'\\''")+"'\n" for o in outputs), encoding='utf-8')
    duration = sum(o['frames'] for o in outputs)/s['fps']
    output = target/'preview.mp4'
    # Soundtrack layers retain the existing workflow's timing and source checks.
    cmd = ['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', str(listing), '-i', s['inputs']['audio']]
    filters = ['[1:a]apad[voice]']; audio_names = ['[voice]']
    for i, layer in enumerate(s.get('audio_layers', [])):
        if sha(layer['path']) != layer['sha256']: raise ValueError('Soundtrack changed')
        cmd += ['-i', layer['path']]
        filters += [f"[{i+2}:a]atrim=start={layer['source_in']}:duration={layer['duration']},asetpts=PTS-STARTPTS,volume={layer['volume']},adelay={round(layer['start']*1000)}:all=1[a{i}]"]
        audio_names.append(f'[a{i}]')
    filters += [''.join(audio_names)+f'amix=inputs={len(audio_names)}:duration=first:normalize=0,alimiter=limit=0.95:level=false:latency=true[mix]']
    run(cmd+['-filter_complex', ';'.join(filters), '-map', '0:v:0', '-map', '[mix]', '-c:v', 'copy', '-c:a', 'aac', '-t', str(duration), '-movflags', '+faststart', str(output)], timeout=300)
    info = probe(output)
    if not any(x['codec_type']=='audio' for x in info['streams']): raise ValueError('Narration missing in preview')
    d['recipe'] = recipe
    d['render'] = {'id': target.name, 'path': str(output), 'sha256': sha(output), 'scope': scope,
                    'recipe_hash': recipe_hash, 'shots': outputs, 'duration': duration,
                    'rendered_shots': sum(not o['cached'] for o in outputs), 'reused_shots': sum(o['cached'] for o in outputs)}
    for k in ('comparison', 'review'): d.pop(k, None)
    write(target/'recipe.json', recipe); write(target/'render.json', d['render'])


def compare(s, d, folder):
    from PIL import Image, ImageDraw
    r = d.get('render')
    if not r or sha(r['path']) != r['sha256']: raise ValueError('Render the current recipe first')
    if signature(d['recipe']) != r['recipe_hash']: raise ValueError('Recipe changed; render again')
    target = folder/r['id']/'comparison'; target.mkdir(exist_ok=True)
    rows = []
    for index, output in enumerate(r['shots']):
        shot = next(x for x in d['recipe']['shots'] if x['scene_id']==output['scene_id'])
        ref = next(x for x in d['analysis']['references'] if x['id']==shot['reference']['id'])
        if sha(ref['path']) != ref['sha256']: raise ValueError('Reference changed')
        if sha(output['path']) != output['sha256']: raise ValueError('Rendered shot changed')
        duration = output['frames']/s['fps']; pairs = []; differences = []
        previous = None
        for j, fraction in enumerate((.15, .5, .85)):
            t = max(0, min(duration-1/s['fps'], duration*fraction))
            ref_t = shot['reference']['start'] + (shot['reference']['end']-shot['reference']['start'])*fraction
            frame = target/f'{index}-{j}.jpg'
            run(['ffmpeg', '-v', 'error', '-y', '-ss', str(t), '-i', output['path'], '-frames:v', '1', '-vf', 'scale=480:-2', str(frame)])
            nearest = min(ref['frames'], key=lambda f: abs(f['time']-ref_t))
            m, gray = frame_metrics(frame)
            if previous is not None: differences.append(round(float(abs(gray-previous).mean()), 4))
            previous = gray
            pairs.append({'output_time': t, 'reference_time': nearest['time'], 'output_frame': str(frame),
                          'reference_frame': nearest['path'], 'luma_delta': round(m['luma']-nearest['measurements']['luma'], 4),
                          'contrast_delta': round(m['contrast']-nearest['measurements']['contrast'], 4),
                          'output_palette': m['palette'], 'reference_palette': nearest['measurements']['palette']})
        sheet = Image.new('RGB', (720, 320), '#151b26'); draw = ImageDraw.Draw(sheet)
        for j, pair in enumerate(pairs):
            for row, key in enumerate(('reference_frame', 'output_frame')):
                im = Image.open(pair[key]); im.thumbnail((230, 130)); sheet.paste(im, (j*240+(230-im.width)//2, row*160))
                draw.text((j*240+5, row*160+135), 'Reference' if row==0 else 'Output', fill='white')
        sheet_path = target/f'shot-{index}.jpg'; sheet.save(sheet_path)
        rows.append({'scene_id': output['scene_id'], 'pairs': pairs, 'frame_difference_samples': differences,
                     'contact_sheet': str(sheet_path), 'judgement': 'needs_visual_and_audio_review'})
    d['comparison'] = {'render_id': r['id'], 'shots': rows, 'automatic_pass': False,
                       'limitations': 'Palette, luma and frame differences are diagnostic proxies. New subjects can legitimately differ. Text accuracy, identity, flicker and sound require actual review.'}
    write(target/'comparison.json', d['comparison'])


def review(s, d, data):
    verify_analysis(s,d)
    r = d.get('render'); c = d.get('comparison')
    if not r or not c or data.get('render_id')!=r['id'] or c['render_id']!=r['id']: raise ValueError('Compare and review the current render_id')
    if sha(r['path'])!=r['sha256'] or signature(d['recipe'])!=r['recipe_hash'] or d['recipe']['timeline_hash']!=timeline_hash(s): raise ValueError('Rendered media, recipe or timeline changed')
    for reference in d['analysis']['references']:
        if sha(reference['path'])!=reference['sha256']: raise ValueError('Reference changed; analyze again')
    if data.get('audio_checked') is not True or len(str(data.get('findings', '')).strip())<12: raise ValueError('Actual audio review and findings required')
    checks = data.get('shots', [])
    expected = {x['scene_id'] for x in r['shots']}
    if len(checks)!=len(expected) or {str(x.get('scene_id')) for x in checks}!=expected: raise ValueError('Review every rendered shot once')
    if any(type(x.get('passed')) is not bool or len(str(x.get('findings','')).strip())<8 for x in checks): raise ValueError('Each shot needs passed boolean and observed findings')
    passed = all(x['passed'] for x in checks)
    if not passed:
        d.pop('sample_approval',None)
    d['review'] = {'render_id': r['id'], 'passed': passed, 'audio_checked': True, 'findings': data['findings'], 'shots': checks}
    if passed and r['scope']=='sample': d['sample_approval'] = r['recipe_hash']
    if passed and r['scope']=='full':
        if s['stage'] in ('alignment', 'transcript_review', 'scenes'): raise ValueError('Finish alignment/scenes before installing rendered assets')
        s['assets'] = {x['scene_id']: {'scene_id': x['scene_id'], 'path': x['path'], 'source_in': 0,
                        'source_out': x['frames']/s['fps'], 'still': False, 'width': s['size'][0], 'height': s['size'][1],
                        'sha256': x['sha256'], 'reason': 'Reviewed Reference Director composition; internal layers editable in recipe/source, baked in MP4'} for x in r['shots']}
        s['style_blueprint'] = {'summary': 'Reference Director: '+d['mode'], 'inspected_references': [
            {'path': ref['path'], 'observations': [o for o in d['observations']['items'] if o['reference_id']==ref['id']]} for ref in d['analysis']['references']],
            'tools': ['Reference Director local compositor']+sorted({x['renderer'] for x in d['recipe']['shots']}),
            'sample_path': r['path'], 'sample_hash': r['sha256']}
        s['style_review'] = {'style_approved': True, 'findings': data['findings']}
        invalidate_delivery(s)
        s['stage']='render'; s['status']='ready'
        s['director_assets_installed']=r['recipe_hash']


def invalidate_delivery(s):
    for k in ('output', 'delivery', 'review', 'review_output_hash', 'fitted_clips', 'handoff_hashes', 'handoff_audio', 'audio_stems', 'render_checks'):
        s.pop(k, None)


def repair(s, d, data):
    if not d.get('render'): raise ValueError('Render before requesting repair')
    ids = [str(x) for x in data.get('scene_ids', [])]
    existing = {x['scene_id'] for x in d['recipe']['shots']}
    if not ids or len(ids)!=len(set(ids)) or not set(ids)<=existing: raise ValueError('Choose valid unique scene IDs')
    rounds = d.setdefault('repair_rounds', {})
    if any(rounds.get(sid, 0)>=d['settings']['max_repairs_per_shot'] for sid in ids): raise ValueError('Shot retry limit reached; review the direction or increase the explicit limit')
    q = copy.deepcopy(d['recipe'])
    allowed = {'intent', 'renderer', 'asset', 'reference', 'background', 'fit', 'media_scale', 'position', 'zoom', 'fade_seconds', 'text_layers', 'notes'}
    for patch in data.get('patches', []):
        sid = str(patch.get('scene_id')); changes = patch.get('changes', {})
        if sid not in ids or set(changes)-allowed: raise ValueError('Invalid repair patch')
        next(x for x in q['shots'] if x['scene_id']==sid).update(changes)
    q = validate_recipe(s, d, q)
    if signature(q)==signature(d['recipe']): raise ValueError('Repair needs a changed recipe or replacement asset; identical output would reuse the cache')
    for sid in ids: rounds[sid]=rounds.get(sid, 0)+1
    d.setdefault('history', []).append({'render_id': d['render']['id'], 'scene_ids': ids, 'reason': str(data.get('reason', 'User requested shot repair')), 'time': time.time()})
    d['recipe']=q
    for key in ('render', 'comparison', 'review', 'sample_approval'): d.pop(key, None)
    invalidate_delivery(s)
    s['stage']='assets'; s['status']='ready'


def handle(action, s, data, root):
    if not re.fullmatch(r'[a-f0-9]{32}',str(s.get('id',''))): raise ValueError('Invalid project ID')
    folder = Path(root)/s['id']/'director'; folder.mkdir(parents=True, exist_ok=True)
    if action=='director_configure':
        mode = data.get('mode', 'same_look')
        if mode not in MODES: raise ValueError('Unknown Reference Director mode')
        d = s.setdefault('director', {'version': VERSION, 'created': time.time(), 'repair_rounds': {}, 'generation_jobs': []})
        if d.get('mode') and mode!=d['mode']:
            d.pop('recipe',None)
            invalidate_composition(s,d)
        d['mode']=mode
        old = d.get('settings', {})
        d['settings'] = {'sample_seconds': number(data.get('sample_seconds', old.get('sample_seconds', 6)), 2, 12, 'sample_seconds'),
                          'max_repairs_per_shot': int(number(data.get('max_repairs_per_shot', old.get('max_repairs_per_shot', 2)), 0, 10, 'max_repairs_per_shot')),
                          'generation_budget': data.get('generation_budget', old.get('generation_budget'))}
        if d['settings']['generation_budget'] is not None:
            d['settings']['generation_budget'] = number(d['settings']['generation_budget'], 0, 100000, 'generation_budget')
    else:
        d = fresh(s)
        if action=='director_analyze':
            analyze(s, d, folder, data)
            invalidate_composition(s,d)
        elif action=='director_observe': observe(s, d, data)
        elif action=='director_plan':
            verify_analysis(s,d)
            plan(s, d)
            invalidate_composition(s,d)
        elif action=='director_recipe':
            d['recipe']=validate_recipe(s, d, data['recipe'])
            invalidate_composition(s,d)
        elif action=='director_render': render(s, d, folder, data)
        elif action=='director_compare': compare(s, d, folder)
        elif action=='director_review': review(s, d, data)
        elif action=='director_repair': repair(s, d, data)
        elif action=='director_save_pack':
            if not d.get('review', {}).get('passed'): raise ValueError('Review the rendered recipe before saving a style pack')
            name = str(data.get('name', '')).strip()
            if not 3<=len(name)<=70: raise ValueError('Pack name must be 3–70 characters')
            templates=[]
            for shot in d['recipe']['shots']:
                templates.append({k: shot[k] for k in ('background', 'fit', 'media_scale', 'position', 'zoom', 'fade_seconds')})
                templates[-1]['text_style']=[{k:v for k,v in layer.items() if k not in ('text','start','end')} for layer in shot.get('text_layers', [])]
            pack={'schema_version': VERSION, 'id':'pack-'+uuid.uuid4().hex[:12], 'name':name, 'mode':d['mode'],
                  'templates':templates, 'notes':'No media, personal paths, narration or generation credentials included.'}
            write(Path(root)/'DirectorPacks'/(pack['id']+'.json'), pack)
            d['saved_pack']={'id':pack['id'], 'name':name}
        elif action=='director_apply_pack':
            pack_id=str(data.get('pack_id', ''))
            if not re.fullmatch(r'pack-[a-f0-9]{12}', pack_id): raise ValueError('Invalid pack ID')
            pack=json.loads((Path(root)/'DirectorPacks'/(pack_id+'.json')).read_text(encoding='utf-8'))
            if not d.get('recipe'): raise ValueError('Create a plan for this narration first')
            q=copy.deepcopy(d['recipe'])
            for i, shot in enumerate(q['shots']):
                template=pack['templates'][i%len(pack['templates'])]
                shot.update({k:template[k] for k in ('background','fit','media_scale','position','zoom','fade_seconds') if k in template})
                scene=next(x for x in s['scenes'] if str(x['id'])==shot['scene_id'])
                seconds=(scene['end_frame']-scene['start_frame'])/s['fps']
                shot['fade_seconds']=[min(x,seconds/2) for x in shot['fade_seconds']]
                for j,layer in enumerate(shot.get('text_layers',[])):
                    if template['text_style']:
                        layer.update(template['text_style'][j%len(template['text_style'])])
                        layer['fade_ms']=min(layer['fade_ms'],int((layer['end']-layer['start'])*500))
                shot['notes']='Style pack applied. Text contents and timings must be chosen for the current narration.'
            d['recipe']=validate_recipe(s,d,q)
            invalidate_composition(s,d)
        elif action=='director_job_receipt':
            job_id=str(data.get('job_id','')).strip(); provider=str(data.get('provider','')).strip()
            if not job_id or not provider: raise ValueError('Actual provider and returned job_id required')
            jobs=d.setdefault('generation_jobs',[])
            if any(x['provider']==provider and x['job_id']==job_id for x in jobs): raise ValueError('Job already recorded; inspect its state instead of generating again')
            cost=data.get('reserved_cost'); budget=d['settings'].get('generation_budget')
            if cost is None:
                if data.get('unknown_cost_approved') is not True: raise ValueError('Unknown provider cost requires explicit user acknowledgement')
            else:
                cost=number(cost,0,100000,'reserved_cost')
                if budget is None or sum(x.get('reserved_cost') or 0 for x in jobs)+cost>budget: raise ValueError('Set sufficient explicit generation budget before dispatching paid generation')
            jobs.append({'job_id':job_id,'provider':provider,'scene_id':str(data.get('scene_id','')),'reserved_cost':cost,'created':time.time(), 'note':'Receipt tracks an external job; it does not submit or retry generation.'})
        else: raise ValueError('Unknown Director action')
    d['next']=guidance(s)
    write(folder/'state.json', d)
    return s


def export_sources(s, target):
    """Export editable recipe, subtitle layers and source map with honest editability."""
    d=s.get('director')
    if not d or not d.get('recipe'): return
    target=Path(target)/'Reference-Director'; target.mkdir()
    q=copy.deepcopy(d['recipe']); sources=target/'Assets'; sources.mkdir()
    for i, shot in enumerate(q['shots']):
        if shot.get('asset'):
            src=Path(shot['asset']['path']); dst=sources/(f'{i:04}'+src.suffix.lower())
            shutil.copy2(src,dst); shot['asset']['path']='Assets/'+dst.name
    write(target/'Recipe.json',q)
    write(target/'Review.json',d.get('review',{}))
    write(target/'Comparison.json',d.get('comparison',{}))
    for i, shot in enumerate(d['recipe']['shots']):
        if shot.get('text_layers'): ass_file(target/f'Text-{i:04}.ass',shot['text_layers'],s['size'])
    (target/'README.txt').write_text('Recipe.json and Text-*.ass preserve composition instructions. Assets/ contains the recipe inputs. Resolve asset paths relative to this folder before re-rendering. Text, zoom and fades are baked in delivered scene MP4s; they are not native Premiere effects. Provider project_source files are supplied in Source-materials when attached. Comparison metrics do not certify semantic similarity.\n',encoding='utf-8')
