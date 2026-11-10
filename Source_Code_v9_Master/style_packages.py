"""Portable visual-skill packages. Import is data-only: never execute package scripts."""
import hashlib, json, os, re, shutil
from pathlib import Path

MAX_FILES=2000
MAX_BYTES=512*1024*1024
SKIP={'.git','node_modules','__pycache__','.venv'}

def inspect(data):
    paths=data.get('paths') or [data.get('path','')]
    if not paths or not all(paths): raise ValueError('Choose a folder or SKILL.md and its supporting files')
    selected=[Path(p).resolve(strict=True) for p in paths]
    if len(selected)==1 and selected[0].is_dir():
        root=selected[0]
        files=[p for p in root.rglob('*') if p.is_file() and not any(x in SKIP for x in p.relative_to(root).parts)]
    else:
        if any(not p.is_file() for p in selected): raise ValueError('Select one folder, or individual files')
        root=Path(os.path.commonpath([str(p.parent) for p in selected]));files=selected
        if len(selected)==1 and selected[0].name.lower()=='skill.md':
            root=selected[0].parent
            files=[p for p in root.rglob('*') if p.is_file() and not any(x in SKIP for x in p.relative_to(root).parts)]
    if len(files)>MAX_FILES: raise ValueError('Package exceeds 2000 files; select the skill folder without dependencies')
    entries=[];total=0
    for p in sorted(files):
        if p.is_symlink() or not p.resolve().is_relative_to(root.resolve()): raise ValueError('Linked files outside the package are not supported')
        size=p.stat().st_size;total+=size
        if total>MAX_BYTES: raise ValueError('Skill package exceeds 512 MB; attach large media separately')
        entries.append({'path':p.relative_to(root).as_posix(),'bytes':size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()})
    skills=[e['path'] for e in entries if Path(e['path']).name.lower()=='skill.md']
    if not skills: raise ValueError('No SKILL.md found. Select the parent skill folder, including hidden .agents folders.')
    chosen=data.get('entrypoint')
    if not chosen and len(skills)==1: chosen=skills[0]
    if chosen and chosen not in skills: raise ValueError('Choose an entrypoint listed in this package')
    text=(root/chosen).read_text(encoding='utf-8-sig') if chosen else ''
    name=re.search(r'^name:\s*[\'\"]?([^\r\n\'\"]+)',text,re.M)
    warnings=[]
    if text and not text.startswith('---'): warnings.append('No YAML metadata; instructions remain readable')
    if not chosen: warnings.append('Multiple skills found: choose an entrypoint')
    fingerprint=hashlib.sha256(json.dumps(entries,sort_keys=True).encode()).hexdigest()
    return {'root':str(root),'entrypoint':chosen,'entrypoints':skills,'name':name.group(1).strip() if name else root.name,'files':entries,'file_count':len(entries),'bytes':total,'fingerprint':fingerprint,'warnings':warnings,'instructions':text,'execution':'Data only; package scripts have not been run'}

def install(data, library):
    package=inspect(data)
    if not package['entrypoint']: raise ValueError('Select one of the detected SKILL.md entrypoints')
    if data.get('fingerprint')!=package['fingerprint']: raise ValueError('Package changed or was not inspected; inspect it again before importing')
    identity=package['fingerprint']+'\n'+package['entrypoint']
    key='skill-'+hashlib.sha256(identity.encode('utf-8')).hexdigest()[:16]
    target=Path(library)/'Imported'/(re.sub(r'[^\w -]','_',package['name'])[:60]+'-'+key)
    target.mkdir(parents=True,exist_ok=True)
    bundle=target/'package';bundle.mkdir(exist_ok=True)
    for item in package['files']:
        source=Path(package['root'])/item['path'];destination=bundle/item['path']
        destination.parent.mkdir(parents=True,exist_ok=True)
        if destination.exists() and hashlib.sha256(destination.read_bytes()).hexdigest()!=item['sha256']: raise ValueError('Installed package changed; refusing to overwrite edited files')
        if not destination.exists(): shutil.copy2(source,destination)
    profile={'name':data.get('name') or package['name'],'category':'Imported','subcategory':data.get('name') or package['name'],
        'visual':'Read the attached complete visual skill and its reference assets before planning.',
        'motion':'Apply the selected skill motion rules; inspect reference motion.',
        'text':'Apply selected skill typography; preserve readable Hindi glyphs.',
        'sound':'Original narration first; apply selected style sound directions with verified assets.',
        'avoid':'No guessed timing, missing assets, fabricated reference analysis or unreviewed final.',
        'skill_path':str(bundle/package['entrypoint']),'package_root':str(bundle),'package_fingerprint':package['fingerprint'],'file_count':package['file_count']}
    manifest={k:v for k,v in package.items() if k!='instructions'}
    (target/'package-manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    (target/'style.json').write_text(json.dumps({'id':key,'profile':profile},ensure_ascii=False,indent=2),encoding='utf-8')
    return {'id':key,'profile':profile,'manifest':str(target/'package-manifest.json'),'warnings':package['warnings']}

def validate(profile):
    root=Path(profile['package_root']);manifest=json.loads((root.parent/'package-manifest.json').read_text(encoding='utf-8'))
    errors=[]
    for item in manifest['files']:
        p=root/item['path']
        if not p.is_file(): errors.append('Missing: '+item['path'])
        elif hashlib.sha256(p.read_bytes()).hexdigest()!=item['sha256']: errors.append('Changed: '+item['path'])
    return {'valid':not errors,'errors':errors,'file_count':len(manifest['files']),'entrypoint':profile['skill_path'],'fingerprint':manifest['fingerprint']}

ENGINE_GUIDES = {'Agent Skills': {'when': 'जब user ने कोई visual style या reference package दिया हो।',
                  'inputs': 'पूरा skill folder, उसका SKILL.md, supporting assets और project brief।',
                  'method': 'Nested SKILL.md पहचानें, inventory और fingerprint जाँचें, फिर चुनी हुई entry को project पर लागू करें।',
                  'output': 'Saved style profile और उसके असली resources के paths।',
                  'verify': 'Project दोबारा खोलकर applied skill और fingerprint जाँचें।',
                  'example': 'Gola Siberia में archive prints और gallery lighting के नियम पढ़ना।'},
 'WhisperX': {'when': 'जब narration के अनुसार cut या subtitles का सही समय चाहिए।',
              'inputs': 'Original audio और उपलब्ध हो तो ठीक वही बोली हुई script।',
              'method': 'Voice timing में audio decode करें, भाषा पहचानें, जरूरत पर transcribe करें और शब्दों को आवाज़ से align करें।',
              'output': 'हर शब्द के start/end seconds, transcript और subtitle cues।',
              'verify': 'गलत पहचाने शब्द सुधारकर फिर align करें। आखिरी बोले शब्द और timing coverage जाँचें।',
              'example': 'एक शब्द प्रति subtitle बनाना या तीन शब्दों को एक cue में रखना।'},
 'RAVIX Flow': {'when': 'जब scene के लिए उपयुक्त image या video उपलब्ध न हो।',
                'inputs': 'विषय का स्पष्ट prompt, shot framing, aspect ratio और स्वीकृत generation budget।',
                'method': 'Single या batch prompts भेजें, run ID रखें और उसी job को poll करें। अनिश्चित job को दोबारा भेजने से पहले '
                          'receipt देखें।',
                'output': 'Generated media files और generation receipt।',
                'verify': 'विषय, count, क्रम, dimensions और actual exported files देखकर ही scene से जोड़ें।',
                'example': 'साइबेरिया के जंगल के ऊपर आग के गोले का portrait reconstruction।'},
 'HyperFrames': {'when': 'जब typography, diagram या camera motion को timeline पर edit करना हो।',
                 'inputs': 'Timed scenes, media assets, fonts, narration और composition size।',
                 'method': 'हर scene की editable HTML composition बनाएँ। Timeline, contrast, layout और cut frames जाँचकर render करें।',
                 'output': 'Editable scene sources, preview frames और rendered video।',
                 'verify': 'Hindi glyphs, clipping, transitions और audio sync देखें।',
                 'example': 'नीले grid पर asteroid trajectory को narration के साथ animate करना।'},
 'Tesseract': {'when': 'जब native editable effects या Tesseract project माँगा हो।',
               'inputs': 'Supported media, scene frame ranges, resolution और effect specifications।',
               'method': 'Installed Tesseract guide से supported operations जाँचें। Manifest plan करें, फिर project build करें।',
               'output': 'Native editing project और build receipt, उपलब्ध renderer के अनुसार output।',
               'verify': 'Project में media links, effect parameters और frame ranges जाँचें।',
               'example': 'ऐसा zoom बनाना जिसकी settings बाद में native editor में बदल सकें।'},
 'FFmpeg + SFX': {'when': 'जब scenes और आवाज़ को delivery video में जोड़ना हो।',
                  'inputs': 'Reviewed scene media, fps, dimensions, मूल narration और timed audio layers।',
                  'method': 'Scene durations fit करें, audio gain और offsets लगाएँ और final file encode करें।',
                  'output': 'Final MP4, fitted scene clips और workflow में बनाए गए audio stems।',
                  'verify': 'Frame count, fps, duration, audio stream और loudness मापें। Final frames भी देखें।',
                  'example': '24 scenes को 30 fps पर जोड़कर impact sound को सही समय पर mix करना।'},
 'Real-SFX': {'when': 'जब किसी action के लिए library में उपयुक्त sound उपलब्ध हो।',
              'inputs': 'Action का वर्णन, placement time, duration और उपयोग की अनुमति वाला sound।',
              'method': 'Library से effect चुनें, original file और license रखें, फिर gain और timing तय करें।',
              'output': 'Source sound file और timeline placement।',
              'verify': 'Effect सुनकर action से मिलाएँ और देखें कि narration दब तो नहीं रही।',
              'example': 'Archive photograph आने पर छोटी paper-slide ध्वनि।'},
 'Earshot AI': {'when': 'जब library में सही effect न मिले या custom sound चाहिए।',
                'inputs': 'Sound का वर्णन या उपलब्ध recipe, duration और intensity।',
                'method': 'Installed sound bridge से supported recipe चुनें, effect synthesize करें और audio layer में रखें।',
                'output': 'Generated sound file और उसकी recipe या parameters।',
                'verify': 'Duration और peak जाँचें, effect सुनें और narration के साथ gain तय करें।',
                'example': 'हवा में विस्फोट के लिए गहरा impact sound बनाना।'},
 'Openverse': {'when': 'जब licensed stock image या audio चाहिए।',
               'inputs': 'Search terms, media type, license और attribution की आवश्यकता।',
               'method': 'Candidates खोजें, फिर original source पर item का license और creator जाँचें।',
               'output': 'चुना हुआ asset, source link और attribution details।',
               'verify': 'हर item का license अलग जाँचें। केवल नाम देखकर CC0 न मानें।',
               'example': 'Documentary के लिए उपयोग योग्य forest photograph ढूँढना।'},
 'yt-dlp': {'when': 'जब user ने online reference दिया हो जिसे स्थानीय रूप से inspect करना हो।',
            'inputs': 'Supported URL और reference लेने की अनुमति।',
            'method': 'Reference download करें, file metadata जाँचें, फिर style study के लिए frames निकालें।',
            'output': 'Local reference media और source जानकारी।',
            'verify': 'Audio/video streams और duration जाँचें। Reference footage reuse के अधिकार अलग जाँचें।',
            'example': 'Editing rhythm पढ़ने के लिए दिए reference के cut points देखना।'},
 'Agent Browser': {'when': 'जब जरूरी browser action के लिए सीधा connector उपलब्ध न हो।',
                   'inputs': 'Target tab, स्पष्ट action और दिखाई दे रही UI state।',
                   'method': 'Page inspect करें, सही control चुनें, action करें और दिखाई दिया परिणाम जाँचें।',
                   'output': 'Observed page state, file या operation receipt।',
                   'verify': 'गलत tab या duplicate submission से बचने के लिए action के बाद state फिर पढ़ें।',
                   'example': 'Provider page पर export तैयार हुआ या नहीं देखना।'},
 'Agent Desktop': {'when': 'जब जरूरी काम किसी native Windows app में करना हो।',
                   'inputs': 'सही window, target file/project और अपेक्षित operation।',
                   'method': 'App की current state पढ़ें, उसी window में control चलाएँ और result देखें।',
                   'output': 'Observed native app state या local output file।',
                   'verify': 'सही project और actual saved file जाँचें। उपलब्ध direct bridge को प्राथमिकता दें।',
                   'example': 'Native editor में generated project खोलकर media links देखना।'},
  'Cutout & Matting': {'when': 'जब subject, photo, या video clip से background हटाना हो या transparent layer बनानी हो।',
                       'inputs': 'Source image या video file, target resolution, और required transparency mask।',
                       'method': 'Tiered pipeline: Tier 0 Flat-key (<1ms) -> Tier 1 MediaPipe (<15ms) -> Tier 2 RVM/MODNet DirectML video matting -> Tier 3 BiRefNet_lite studio HD।',
                       'output': 'Clean transparent PNG image या alpha-channel video stream, persistent disk cache में सुरक्षित।',
                       'verify': 'Edge sharpness (बाल और बारीक किनारे), temporal zero-flicker, और transparent boundary जाँचें।',
                       'example': 'Vox documentary के लिए historical photo cutout layers और moving portrait video matting बनाना।'},
  'Silero VAD': {'when': 'जब voiceover में speech pauses, natural breath gaps, और silence detect करके pacing cuts लगाने हों।',
                 'inputs': 'Original narration audio (WAV/MP3) और VAD threshold parameters।',
                 'method': 'Silero VAD v5 ONNX model से millisecond speech activity intervals निकालना।',
                 'output': 'Speech timestamps JSON और silence-trimmed pacing segment markers।',
                 'verify': 'कटे हुए audio में आवाज़ के शब्द न कटें और natural breathing rhythm बना रहे।',
                 'example': 'Fast-paced documentary edit के लिए audio gaps को automatically trim करना।'}
}

def route(data):
    brief=str(data.get('brief','')).lower();rows=[]
    def add(engine,role,when,selected): rows.append({'engine':engine,'role':role,'guide':ENGINE_GUIDES[engine],'reason':when,'selected':selected,'verification':'Not tested for this project'})
    add('Agent Skills','Creative direction','Read and validate selected style package',True)
    add('WhisperX','Exact word timing','Script and narration synchronization',True)
    add('RAVIX Flow','Missing visuals','Generate scene-specific images/video after budget and asset review',not data.get('existing_assets',False))
    add('HyperFrames','Motion composition','Layered typography, diagrams, maps and camera animation',True)
    add('Tesseract','Native editable effects','Use when native effects or editable .tsrct are requested',any(x in brief for x in ('editable','mask','tesseract','native')))
    add('FFmpeg + SFX','Assembly and quality checks','Fit scenes, preserve narration, mix and probe output',True)
    add('Real-SFX','Contextual sound','Retrieve appropriate available effects; inspect before use',True)
    add('Earshot AI','Custom sound','Use when required sound is unavailable in the existing library',False)
    add('Openverse','Licensed assets','Optional sourcing; verify each item license and attribution',bool(data.get('stock')))
    add('yt-dlp','Reference download','Only for a user-provided online reference',bool(data.get('reference_url')))
    add('Agent Browser','Browser operation','Fallback when a necessary provider operation lacks a connector',False)
    add('Agent Desktop','Native app operation','Fallback when a necessary native operation lacks an API',False)
    add('Cutout & Matting','Visual cutout & matting','Instant AI background removal, RVM zero-flicker video matting',True)
    add('Silero VAD','Speech activity & pacing','Detect speech pauses, breath gaps and tight pacing cuts',True)
    return {'steps':rows,'gates':['Validate inputs + selected skill','Align narration','Inspect references + build scene plan','Review style sample','Generate only missing assets','Compose + mix','Inspect full video and audio','Export with editable sources'],'note':'Routing is a plan, not proof of execution. Use only needed engines; save real receipts and review outputs.'}
