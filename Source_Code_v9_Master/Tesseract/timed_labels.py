"""Timed text shared by manifest planning and rendering. No guessed word timing."""
import json, math
from pathlib import Path

def prepare(manifest):
    m=dict(manifest)
    if m.get('wordsFile'):
        if m.get('captions'): raise ValueError('Use wordsFile or captions, not both')
        p=Path(m['wordsFile'])
        if not p.is_absolute() or not p.is_file(): raise ValueError('wordsFile must be an existing absolute path')
        words=json.loads(p.read_text(encoding='utf-8-sig'))
        if isinstance(words,dict): words=words.get('word_segments',words.get('words'))
        if not isinstance(words,list) or not words: raise ValueError('No aligned words found')
        m['captions']=[dict(text=w.get('word',w.get('text','')),start=w.get('start'),end=w.get('end')) for w in words]
    return m

def style(m,w,h):
    s=dict(m.get('captionStyle',{}))
    unknown=set(s)-{'color','backgroundColor','motion','x','y','width','height','fontSize'}
    if unknown: raise ValueError('Unknown caption style: '+','.join(sorted(unknown)))
    s={'color':[1,1,1,1],'backgroundColor':[0.015,0.02,0.04,.9],'motion':'fade','x':w*.08,'y':h*.76,'width':w*.84,'height':h*.16,'fontSize':m.get('captionSize',w*.055),**s}
    for key in ('color','backgroundColor'):
        if len(s[key])!=4 or any(not math.isfinite(float(v)) or not 0<=float(v)<=1 for v in s[key]): raise ValueError('Invalid '+key)
    for key in ('x','y','width','height','fontSize'):
        s[key]=float(s[key])
        if not math.isfinite(s[key]): raise ValueError('Invalid caption geometry')
    if s['x']<0 or s['y']<0 or s['width']<=0 or s['height']<=0 or s['fontSize']<=0 or s['x']+s['width']>w or s['y']+s['height']>h: raise ValueError('Caption box must fit the canvas')
    if s['motion'] not in ('none','fade','rise'): raise ValueError('Unsupported caption motion')
    return s

def validate(m,w,h,duration):
    s=style(m,w,h);previous=0
    if len(m.get('captions',[]))>2000: raise ValueError('At most 2000 caption cues per project')
    for c in m.get('captions',[]):
        start,end=float(c['start']),float(c['end'])
        if not c.get('text','').strip() or not (previous<=start<end<=duration+.001): raise ValueError('Caption timing is missing, overlapping or outside the project')
        if round(end*1000)<=round(start*1000): raise ValueError('Caption cue is shorter than one millisecond')
        previous=end
    return s

def actions(m,w,h,family,font_style):
    s=style(m,w,h);result=[]
    for n,c in enumerate(m.get('captions',[])):
        bg=10000+n*2; text=bg+1;start=round(c['start']*1000);length=round(c['end']*1000)-start
        transform={'anchorPoint':[0,0],'position':[s['x'],s['y']],'scale':[100,100],'rotation':0,'opacity':100}
        common={'compositionId':'main','insertIndex':0,'activeRange':{'start':start,'duration':length},'transform':transform}
        result.append(dict(common,type='createFxRectLayer',layerId=bg,name='Label background '+str(n+1),rect={'size':[s['width'],s['height']],'fillColor':s['backgroundColor'],'roundness':18}))
        result.append(dict(common,type='createFxTextLayer',layerId=text,name='Timed label '+str(n+1),sourceText={'text':c['text'],'fontFamily':family,'fontStyle':font_style,'fontSize':s['fontSize'],'fillColor':s['color'],'justification':'center','boxText':True,'boxPosition':[0,0],'boxSize':[s['width'],s['height']]}))
        if s['motion']!='none' and length>2:
            prop='opacity' if s['motion']=='fade' else 'positionY'
            values=[0,100] if prop=='opacity' else [s['y']+24,s['y']]
            for layer in (bg,text):
                result.append({'type':'setFxPropertyKeyframes','compositionId':'main','property':{'layerId':layer,'propertyType':prop},'keyframes':[{'id':str(layer)+'-entry-'+str(k),'layerTime':t,'value':{'type':'float','value':v},'easing':{'type':'linear'}} for k,(t,v) in enumerate(zip([0,min(120,length-1)],values))]})
    return result
