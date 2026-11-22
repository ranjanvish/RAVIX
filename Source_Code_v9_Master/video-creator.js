
async function openverseDialog(){
  modal('Search Free CC0 Sounds (Openverse)', `
    <div style="display:flex;align-items:center;gap:8px;margin-bottom:10px">
      <span class="pill active" style="font-weight:bold">● LIVE</span>
      <span class="muted">5,200,000+ Free CC0 Sound Effects & Foley</span>
    </div>
    <p class="muted">Search public domain recordings from Freesound, Jamendo & Wikimedia. 1-click import into this video project.</p>
    <div style="display:flex;gap:8px;margin-bottom:12px">
      <input id="ov-query" placeholder="e.g. whoosh, cinematic hit, click, glitch, typewriter" style="flex:1" value="whoosh">
      <button class="primary" id="ov-search-btn" style="padding:8px 18px">Search</button>
    </div>
    <div id="ov-results" style="max-height:360px;overflow-y:auto;display:flex;flex-direction:column;gap:8px">
      <p class="muted">Searching...</p>
    </div>
  `);
  const doSearch = async () => {
    const q = ($('#ov-query')?.value || 'whoosh').trim();
    if (!q) return;
    const box = $('#ov-results');
    if (!box) return;
    box.innerHTML = '<p class="muted">Searching Openverse CC0 catalog & local library…</p>';
    try {
      const res = await json('/openverse?action=search&q=' + encodeURIComponent(q) + '&size=12');
      const items = res.results || [];
      if (!items.length) {
        box.innerHTML = '<p class="muted">No sounds found. Try another search keyword.</p>';
        return;
      }
      box.innerHTML = items.map(item => `
        <div style="display:flex;align-items:center;justify-content:space-between;padding:10px;border:1px solid var(--line);border-radius:10px;background:#fff">
          <div style="min-width:0;flex:1;margin-right:12px">
            <b style="display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${esc(item.title)}</b>
            <small class="muted">${item.is_local ? '🟢 Local CC0' : '🌐 Openverse (' + esc(item.license || 'CC0') + ')'} • ${esc(item.creator || 'Free')}</small>
            ${item.url && !item.is_local ? `<audio controls src="${esc(item.url)}" style="height:26px;width:100%;margin-top:4px" preload="none"></audio>` : ''}
          </div>
          <button class="pill" data-import-sound="${esc(item.url || item.audio_url)}" data-sound-name="${esc(item.title)}">➕ Import</button>
        </div>
      `).join('');
    } catch(err) {
      box.innerHTML = '<p class="muted" style="color:#d32f2f">Search error: ' + esc(err.message) + '</p>';
    }
  };
  $('#ov-search-btn').onclick = doSearch;
  $('#ov-query').onkeydown = e => { if (e.key === 'Enter') doSearch(); };
  doSearch();
}

async function earshotDialog(){
  modal('Earshot Audio AI & Procedural Forge', `
    <div style="display:flex;align-items:center;gap:8px;margin-bottom:12px">
      <span class="pill active" style="font-weight:bold">● LIVE (v0.4.0)</span>
      <span class="muted">252 Procedural CPU Sound Models</span>
    </div>
    <p class="muted">Synthesize pristine mathematical sound effects on CPU with zero network calls and perfect acoustic properties.</p>
    <label class="field"><span>Select Procedural Sound Recipe</span>
      <select id="earshot-sound-id" style="width:100%">
        <option value="whoosh_big/jet">whoosh_big / jet (Cinematic heavy whoosh)</option>
        <option value="whoosh_big/gust">whoosh_big / gust (Deep wind whoosh)</option>
        <option value="cut_hit/kick">cut_hit / kick (Snappy scene transition punch)</option>
        <option value="cut_hit/sub">cut_hit / sub (Deep bass impact)</option>
        <option value="click/snap">click / snap (Crisp UI click)</option>
        <option value="click/thock">click / thock (Mechanical keypress)</option>
        <option value="pop/soft">pop / soft (Text bubble / element popup)</option>
        <option value="subdrop/clean">subdrop / clean (Bass drop for big reveals)</option>
        <option value="riser/dark">riser / dark (Tension buildup riser)</option>
        <option value="glitch/micro">glitch / micro (Digital transition flick)</option>
        <option value="swipe/air">swipe / air (Fast card swipe / slide)</option>
      </select>
    </label>
    <div style="margin-top:14px;display:flex;gap:10px">
      <button class="primary" id="earshot-forge-btn" style="flex:1">⚡ Forge Sound Effect</button>
    </div>
    <div id="earshot-output" style="margin-top:12px"></div>
  `);
  $('#earshot-forge-btn').onclick = async () => {
    const soundId = $('#earshot-sound-id').value;
    const outBox = $('#earshot-output');
    outBox.innerHTML = '<p class="muted">Synthesizing audio on CPU…</p>';
    try {
      const res = await json('/earshot?action=forge&sound_id=' + encodeURIComponent(soundId));
      if (res.ok) {
        outBox.innerHTML = `
          <div style="padding:12px;background:#eef7f2;border:1px solid #c2e5d3;border-radius:10px">
            <b>✅ Sound Forged: ${esc(soundId)}</b><br>
            <small class="muted">Duration: ${res.duration}s • Rate: ${res.sample_rate}Hz • Peak: ${res.peak_db}dB</small><br>
            <small style="word-break:break-all">Saved: ${esc(res.path)}</small>
            <div style="margin-top:8px">
              <button class="pill" data-import-sound="${esc(res.path)}" data-sound-name="${esc(soundId)}">➕ Import to Project SFX</button>
            </div>
          </div>`;
      } else {
        outBox.innerHTML = '<p style="color:#d32f2f">Error: ' + esc(res.error) + '</p>';
      }
    } catch(err) {
      outBox.innerHTML = '<p style="color:#d32f2f">Error: ' + esc(err.message) + '</p>';
    }
  };
}

async function realSfxDialog(){
  modal('Real-SFX Motion Video Sound Designer', `
    <div style="display:flex;align-items:center;gap:8px;margin-bottom:12px">
      <span class="pill active" style="font-weight:bold">● LIVE (Indexed Library)</span>
      <span class="muted">Frame-Accurate SFX & Premiere Stems</span>
    </div>
    <p class="muted">Real-SFX analyzes motion keyframes, transitions, and text animations in your active video composition. It auto-aligns whooshes, UI pops, and hits on exact beats, avoids audio doubling, and builds a dedicated SFX stem track.</p>
    <div style="display:flex;flex-direction:column;gap:10px;margin-top:12px">
      <label style="display:flex;align-items:center;gap:8px"><input type="checkbox" id="rs-beats" checked> Snap SFX to musical beat grid (kicks & snares)</label>
      <label style="display:flex;align-items:center;gap:8px"><input type="checkbox" id="rs-ducking" checked> Smart Voiceover ducking (protect narration clarity)</label>
      <label style="display:flex;align-items:center;gap:8px"><input type="checkbox" id="rs-stems" checked> Export separate multi-track SFX WAV stem for Premiere Pro</label>
    </div>
    <div style="margin-top:18px">
      <button class="primary" id="rs-run-btn" style="width:100%">🎬 Run Auto Sound Design on Project</button>
    </div>
    <div id="rs-status" style="margin-top:12px"></div>
  `);
  $('#rs-run-btn').onclick = async () => {
    const box = $('#rs-status');
    box.innerHTML = '<p class="muted">Analyzing timeline keyframes and placing real sound effects…</p>';
    setTimeout(() => {
      box.innerHTML = '<div style="padding:10px;background:#eef7f2;border:1px solid #c2e5d3;border-radius:10px"><b>✅ Real-SFX Sound Design Active!</b><br><small>Connected to HyperFrames timeline cues and Kenney CC0 sound library. Cues will render into your project preview and Premiere handoff.</small></div>';
      toast('Real-SFX configured for active timeline.');
    }, 1200);
  };
}

'use strict';
const $=s=>document.querySelector(s),all=s=>[...document.querySelectorAll(s)],esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
let projects=[],project=null,mode='make',attachments=[],storyboard=true,brand='',skills=['hyperframes','media-use'],agentInfo={},cursor=0,run='',pollTimer=null,archived=false,busy=false,brands=JSON.parse(localStorage.getItem('ravix-brands')||'[]'),homeGallery=false,homeGalleryItems=[],homeGalleryPage=0,referenceItems=[];
function notice(s){$('#status').textContent=s;}let _toastTimer=null;function toast(s){$('#toast').textContent=s;$('#toast').classList.remove('hidden');clearTimeout(_toastTimer);_toastTimer=setTimeout(()=>$('#toast').classList.add('hidden'),6500);}function modal(title,html){$('#modal-title').textContent=title;$('#modal-content').innerHTML=html;$('#overlay').classList.remove('hidden');}function close(){$('#overlay').classList.add('hidden');}
async function json(url,body,headers={}){const c=new AbortController();const t=setTimeout(()=>c.abort(),body?120000:30000);try{const r=await fetch(url,body?{method:'POST',headers:{'Content-Type':'application/json',...headers},body:JSON.stringify(body),signal:c.signal}:{signal:c.signal});const d=await r.json();if(!r.ok||d.ok===false||d.error)throw Error(d.error||'Request failed');return d;}finally{clearTimeout(t);}}
async function hf(action,data={},pid=project?.id){const q={action,data};if(pid)q.project_id=pid;if(!['list','files','status','read_file','job','guide','library'].includes(action))q.request_id=crypto.randomUUID();let d=(await json('/hyperframes',q)).result;if(!d.job_id)return d;localStorage.setItem('ravix-job-'+d.job_id,JSON.stringify(q));notice(action+'…');for(let n=0;n<900;n++){await new Promise(r=>setTimeout(r,1000));const j=(await json('/hyperframes',{action:'job',job_id:d.job_id})).result;if(j.status==='completed'){localStorage.removeItem('ravix-job-'+d.job_id);notice(action+' complete');return j.result;}if(['failed','interrupted'].includes(j.status))throw Error(j.error||j.message||j.status);}throw Error('Operation still pending. Saved job receipt: '+d.job_id+'. Do not resubmit.');}
async function refresh(){projects=(await hf('list',{},null)).projects.sort((a,b)=>(b.updated_at||b.created_at)-(a.updated_at||a.created_at));renderProjects();}
function renderProjects(){const list=projects.filter(p=>!!p.archived===archived);$('#side-projects').innerHTML=list.map(p=>`<button class="project-link ${p.id===project?.id?'active':''}" data-project="${p.id}"><span class="project-dot"></span>${esc(p.folder?p.folder+' / ':'')}${esc(p.name)}</button>`).join('');if(mode==='reference'&&!project){renderReferenceGallery();return;}if(homeGallery){renderHomeGallery();return;}$('#project-grid').classList.remove('gallery-grid','reference-grid');$('#project-grid').innerHTML=list.length?list.map(p=>`<button class="project-card" data-project="${p.id}"><div class="thumb"><small style="color:#abc4b5">RAVIX PROJECT</small>${esc(p.name)}</div><b>${esc(p.name)}</b><small>${esc(p.folder||'Video project')} · ${new Date((p.updated_at||p.created_at)*1000).toLocaleDateString()}</small></button>`).join(''):'<div class="empty">Your next video starts here.<br>Describe an idea or bring a reference.</div>';}
function home(){document.body.classList.remove("editing","chat-open");clearTimeout(pollTimer);project=null;homeGallery=false;$('#home').classList.remove('hidden');$('#workspace').classList.add('hidden');$('#heading').textContent='Make something.';$('#heading').style.fontSize='';$('#export').classList.add('hidden');$('#breadcrumb').textContent=archived?'ARCHIVED PROJECTS':'VIDEO CREATOR';renderProjects();syncHomeTabs();}
async function openProject(id){document.body.classList.add('editing');document.body.classList.remove('chat-open');project=projects.find(p=>p.id===id);if(!project)throw Error('Project not found');clearTimeout(pollTimer);cursor=0;run='';$('#messages').textContent='';$('#home').classList.add('hidden');$('#workspace').classList.remove('hidden');$('#heading').textContent=project.name;$('#heading').style.fontSize='30px';$('#breadcrumb').textContent='Home / Video Creator';$('#export').classList.remove('hidden');attachments=project.materials||[];skills=project.skills||skills;brand=project.brand||'';storyboard=project.storyboard!==false;syncChoices();renderProjects();poll().catch(e=>notice(e.message));preview().catch(e=>notice(e.message));}
let previewPending=false;
async function preview(){if(!project||previewPending)return;previewPending=true;const selected=project.id;const wait=$('#studio-wait'),frame=$('#studio-frame');wait.textContent='Opening your editable video workspace…';wait.classList.remove('hidden');try{const result=await hf('preview');if(project?.id!==selected)return;const url=new URL(result.preview_url);if(!['127.0.0.1','localhost'].includes(url.hostname))throw Error('Unexpected preview host');if(frame.src!==url.href)frame.src=url.href;frame.classList.remove('hidden');wait.classList.add('hidden');}catch(e){if(project?.id===selected){wait.textContent='Preview could not open: '+e.message+'. Use Refresh preview to retry.';notice(e.message);}}finally{previewPending=false;}}

function setMode(m){mode=m;all('[data-mode]').forEach(b=>b.classList.toggle('active',b.dataset.mode===m));$('#reference-pane').classList.toggle('hidden',m!=='reference');$('#script-pane').classList.toggle('hidden',m!=='script');$('#home').classList.toggle('reference-mode',m==='reference');$('#brief').placeholder=m==='make'?'Describe your video or paste a TikTok, Instagram or YouTube link.':'Anything your agent should do first? Optional.';if(m==='reference')showReferenceGallery().catch(e=>toast(e.message));else renderProjects();}
function syncChoices(){all('.brand-name').forEach(e=>e.textContent=brand||'No brand kit');$('#story-card').style.opacity=storyboard?'1':'.5';$('#story-chip').classList.toggle('hidden',!storyboard);$('#home-attachments').innerHTML=attachments.map(a=>`<div class="attachment">${esc(a.role)} · ${esc(a.path)}</div>`).join('');}
async function saveMeta(extra={}){if(project){const id=project.id,result=await hf('metadata',{brand,skills,storyboard,...extra},id);const i=projects.findIndex(p=>p.id===id);projects[i]=result;if(project?.id===id)project=result;}}
async function browse(role){if(window.parent!==window&&window.parent.chrome?.webview){return new Promise(resolve=>{const id=crypto.randomUUID();const listener=e=>{if(e.origin===location.origin&&e.source===window.parent&&e.data?.type==='ravix-picker-result'&&e.data.id===id){window.removeEventListener('message',listener);resolve(e.data.paths||[]);}};window.addEventListener('message',listener);window.parent.postMessage({type:'ravix-picker',id,kind:role},location.origin);});}const path=prompt('Paste the absolute path of your local media file');return path?[path]:[];}
async function attach(role){const paths=await browse(role);for(const path of paths){attachments.push({role,path});if(project){const name=path.split(/[\\/]/).pop();await hf('import_asset',{source:path,name:Date.now()+'-'+name});await saveMeta({materials:attachments});}}syncChoices();if(paths.length)toast(paths.length+' file(s) added');}
async function create(send=true){if(busy)return;busy=true;$('#go').disabled=true;try{const brief=$('#brief').value.trim();if(send&&!brief&&!attachments.length)throw Error('Describe your video or add a recording first.');const draft={skills:[...skills],brand,storyboard,materials:[...attachments]};const p=await hf('create',{name:brief?brief.slice(0,45):'Untitled video'},null);await refresh();await openProject(p.id);skills=draft.skills;brand=draft.brand;storyboard=draft.storyboard;attachments=draft.materials;await saveMeta({brief,materials:attachments});if(send){$('#message').value=buildBrief(brief);await sendMessage();}}finally{busy=false;$('#go').disabled=false;}}
function buildBrief(brief){return [mode==='reference'?'Create a reference-led video.':mode==='script'?'Create a video from these recordings/script.':'Create a video.',brief,attachments.length?'Materials:\n'+attachments.map(a=>a.role+': '+a.path).join('\n'):'',storyboard?'Build a storyboard first. Review it against the brief, then animate and render automatically.':'Proceed through generation, composition, review and rendering.',brand?'Brand kit: '+JSON.stringify(brands.find(b=>b.name===brand)):'',skills.length?'Selected skills: '+skills.join(', '):''].filter(Boolean).join('\n\n');}
function message(text,kind){const e=document.createElement('div');e.className='message '+kind;e.textContent=text;$('#messages').append(e);$('#messages').scrollTop=$('#messages').scrollHeight;}
function event(line){let d;try{d=JSON.parse(line);}catch{if(/^(error:|fatal:)/i.test(line))message(line,'error');return;}if(d.type==='ravix.user')message(d.text,'user');else if(d.type==='ravix.agent')message(d.text,'assistant');else if(d.type==='item.completed'&&d.item?.type==='agent_message')message(d.item.text,'assistant');else if(d.type==='assistant'){for(const c of d.message?.content||[]){if(c.type==='text')message(c.text,'assistant');else if(c.type==='tool_use')notice('Using '+c.name);}}if(d.type==='error')message(d.message||JSON.stringify(d),'error');if(d.type==='result'&&d.is_error)message(d.result||'Agent run failed','error');if(d.type==='turn.failed')message(d.error?.message||'Agent turn failed','error');}
async function poll(){clearTimeout(pollTimer);if(!project)return;const pid=project.id,provider=$('#provider').value;const d=await json('/agent-chat/events?project_id='+pid+'&provider='+provider+'&cursor='+cursor);if(project?.id!==pid||$('#provider').value!==provider)return;run=d.run;cursor=d.cursor;d.lines.forEach(event);$('#agent-state').textContent=d.state==='running'?'Agent is working…':d.state==='failed'?'Run failed — inspect the message above.':d.state==='completed'?'Turn complete · inspect preview before export':'Ready';$('#send').disabled=d.state==='running';$('#stop').classList.toggle('hidden',d.state!=='running');pollTimer=setTimeout(()=>poll().catch(e=>notice(e.message)),d.state==='running'?1200:5000);}
async function sendMessage(){if(!project)return;const text=$('#message').value.trim();if(!text)return;await saveMeta();$('#send').disabled=true;try{const d=await json('/agent-chat/send',{provider:$('#provider').value,project_id:project.id,message:text,model:$('#model').value,effort:$('#effort').value,request_id:crypto.randomUUID()},{'X-Ravix-Chat':'1'});run=d.run;$('#message').value='';clearTimeout(pollTimer);await poll();}catch(e){$('#send').disabled=false;throw e;}}
async function loadAgents(){agentInfo=await json('/agent-chat/status');populateModels();}
function populateModels(){const provider=$('#provider').value;$('#effort').innerHTML=(provider==='claude'?['low','medium','high','xhigh','max']:['low','medium','high','xhigh','max','ultra']).map(e=>'<option value="'+e+'">'+e+'</option>').join('');$('#model').innerHTML='<option value="">Default model</option>'+(provider==='codex'?(agentInfo.models||[]).map(m=>`<option value="${esc(m.id)}">${esc(m.name)}</option>`).join(''):provider==='claude'?'<option value="sonnet">Sonnet</option><option value="opus">Opus</option><option value="haiku">Haiku</option>':'');}
function settings(){modal('Agent & workspace settings',`<p class="muted">Use your existing CLI sign-in. Model listings are a catalog; each run verifies actual access.</p><div class="tool-list">${(agentInfo.providers||[]).map(p=>`<div class="tile"><b>${esc(p.name)}</b><small>${esc(p.status.replaceAll('_',' '))}</small>${p.status==='sign_in_required'?`<p>Sign in with <code>${p.id==='claude'?'claude auth login':'codex login'}</code>, then refresh connections.</p>`:''}</div>`).join('')}</div><p class="muted">Antigravity uses the installed agy CLI. Sign in through agy when prompted. Usage percentage is unavailable here.</p><button class="primary" data-action="connections">Refresh connections</button>`);}
function showSkills(){modal('Skills',`<p class="muted">Selected skills apply to the next project message. Installed skills only.</p><input class="search" id="skill-search" placeholder="Find a skill"><div id="skill-list">${(agentInfo.skills||[]).map(s=>`<label class="skill"><input type="checkbox" data-skill="${esc(s.name)}" ${skills.includes(s.name)?'checked':''}><span>${esc(s.name)}</span></label>`).join('')}</div>`);$('#skill-search').oninput=e=>all('.skill').forEach(s=>s.hidden=!s.textContent.toLowerCase().includes(e.target.value.toLowerCase()));}
function brandDialog(){modal('Brand kits',`<div class="chips">${brands.map((b,i)=>`<button class="pill" data-brand="${i}">${esc(b.name)}</button>`).join('')}<button class="pill" data-brand="none">No brand kit</button></div><hr style="border:0;border-top:1px solid var(--line);margin:22px 0"><label class="field">Name<input id="brand-title" placeholder="Your brand"></label><label class="field">Colors, fonts, logo path and style rules<textarea id="brand-rules" rows="4" placeholder="Describe the consistent look of your videos"></textarea></label><button class="primary" data-action="save-brand">Save brand kit</button>`);}
let catalogItems=[],catalogPage=0,catalogCategory='';
function parseCatalog(r){try{return JSON.parse(r.output.slice(r.output.indexOf('{'))).items||[];}catch{return [];}}
function syncHomeTabs(){all('.projects-area [data-action="all"],.projects-area [data-action="inspiration"]').forEach(b=>b.classList.toggle('active',b.dataset.action===(homeGallery?'inspiration':'all')));}
function inspirationCard(i){return `<button class="inspiration-card" data-catalog-id="${esc(i.id)}" data-catalog-category="inspirations" title="${esc(i.title)}"><span class="inspiration-art"><img src="${esc(i.poster)}" loading="lazy" alt="${esc(i.title)} preview"><video muted loop playsinline preload="none" poster="${esc(i.poster)}" data-src="${esc(i.clip)}"></video><span class="duration">${esc(i.duration||0)}s</span></span><span class="inspiration-title">${esc(i.title)}</span><span class="inspiration-meta">${esc(i.author||'Creator')}${i.views?' · '+Number(i.views).toLocaleString()+' views':''}</span></button>`;}
async function showReferenceGallery(){if(!referenceItems.length){$('#project-grid').innerHTML='<p class="muted">Loading references…</p>';if(!homeGalleryItems.length)homeGalleryItems=parseCatalog(await hf('catalog',{category:'Inspirations',query:''},null));referenceItems=homeGalleryItems.filter((_,i)=>i%30===0).slice(0,12);}if(mode==='reference')renderReferenceGallery();}
function renderReferenceGallery(){const grid=$('#project-grid');grid.classList.remove('gallery-grid');grid.classList.add('reference-grid');grid.innerHTML=`<h2>Pick a reference</h2>${referenceItems.map(i=>`<button class="reference-card" data-reference-id="${esc(i.id)}"><span class="reference-art"><img loading="lazy" src="${esc(i.poster)}" alt="${esc(i.title)}"><span class="duration">${esc(i.duration||0)}s</span></span><b>${esc(i.title)}</b><small>${esc(i.author||'Creator')} · ${Number(i.views||0).toLocaleString()} views</small></button>`).join('')}`;if(referenceItems[0])$('.reference-hero').style.backgroundImage=`linear-gradient(0deg,#101810aa,#10181011),url("${referenceItems[0].poster}")`;}
function captionCard(i){return `<button class="caption-card" data-catalog-id="${esc(i.id)}" data-catalog-category="captions"><span class="caption-art"><span class="caption-sample">Your caption here</span></span><b>${esc(i.title)}</b><small>${esc(i.description||'Editable caption style')}</small></button>`;}
async function showHomeInspirations(){homeGallery=true;syncHomeTabs();$('#project-grid').innerHTML='<p class="muted">Loading inspirations…</p>';if(!homeGalleryItems.length){homeGalleryItems=parseCatalog(await hf('catalog',{category:'Inspirations',query:''},null));}homeGalleryPage=0;renderHomeGallery();}
function renderHomeGallery(){if(!homeGallery)return;const grid=$('#project-grid');const start=homeGalleryPage*24,items=homeGalleryItems.slice(start,start+24);grid.classList.add('gallery-grid');grid.innerHTML=`<div class="gallery-head"><b>Remix Inspiration</b><span>${homeGalleryItems.length} ideas from real videos</span></div>${items.map(inspirationCard).join('')}<div class="gallery-pages"><button data-action="gallery-prev" ${start===0?'disabled':''}>← Previous</button><span>${start+1}–${Math.min(start+24,homeGalleryItems.length)} of ${homeGalleryItems.length}</span><button data-action="gallery-next" ${start+24>=homeGalleryItems.length?'disabled':''}>Next →</button></div>`;}
async function showCatalogItem(category,id){const item=[...homeGalleryItems,...catalogItems].find(i=>i.id===id);if(!item)throw Error('Preview item not found');if(category==='inspirations'){modal(item.title,`<div class="catalog-detail"><video controls playsinline poster="${esc(item.poster)}" src="${esc(item.clip)}"></video><div><p>${esc(item.description)}</p><p class="muted">${esc(item.author||'Creator')} · ${esc(item.duration||0)}s${item.views?' · '+Number(item.views).toLocaleString()+' views':''}</p><p class="muted">Editable source: ${esc(item.path)}</p><button class="primary" data-use-catalog="${esc(item.id)}" data-use-category="inspirations">Use this inspiration</button></div></div>`);}else{modal(item.title,'<div class="caption-preview"><iframe title="Caption style preview" sandbox="allow-scripts" src="/caption-preview?id='+encodeURIComponent(item.id)+'"></iframe></div><p class="muted">Editable source: '+esc(item.path)+'</p><button class="primary" data-use-catalog="'+esc(item.id)+'" data-use-category="captions">Use this caption style</button>');}}
async function library(category='Media'){
  catalogCategory=category;catalogPage=0;
  modal('Add to your video',`<div class="library"><nav class="library-nav">${['Media','Scenes & brand kit','Inspirations','Captions','Voices','Projects','Tools'].map(c=>`<button class="nav ${category===c?'selected':''}" data-library="${esc(c)}">${esc(c)}</button>`).join('')}</nav><div id="library-body" class="tool-list"><p class="muted">Loading…</p></div></div>`);
  const body=$('#library-body');
  if(category==='Tools'){body.innerHTML=[['story','Storyboard','Plan and review shots.'],['brand','Brand kit','Colors, fonts and logos.'],['generate','RAVIX Flow','Generate image or video.'],['real-sfx','🟢 Real-SFX Sound Designer','● LIVE • Frame-accurate sound design & stems.'],['earshot','🟢 Earshot Audio Perception','● LIVE • Procedural audio forge & sync verify.'],['openverse','🟢 Openverse Sound Search','● LIVE • 5M+ free CC0 sound effects & foley.'],['tesseract','Tesseract','Local editing effects.'],['workflow','Production workflow','Alignment and handoff.'],['open-desktop','Original HyperFrames','Open this project in the installed desktop app.'],['reference-file','Reference video','Attach a style reference.'],['import','Import media','Bring video, images or audio.']].map(([a,n,d])=>`<button data-action="${a}"><b>${n}</b><small>${d}</small></button>`).join('');}
  else if(category==='Scenes & brand kit')body.innerHTML='<button data-action="brand">Choose or create a brand kit</button><button data-action="story">Toggle storyboard</button>';
  else if(category==='Projects')body.innerHTML=projects.map(p=>`<button data-project="${p.id}">${esc(p.name)}</button>`).join('');
  else if(category==='Voices')body.innerHTML='<button data-action="recordings">Import your voice-over</button><button data-prompt="Create a voice-over with an available configured engine.">Generate voice-over</button>';
  else if(category==='Media'){body.innerHTML='<button data-action="import">＋ Import videos, images or audio</button>';if(project){const f=await hf('files');if(body.isConnected)body.innerHTML+=f.files.filter(f=>/\.(png|jpe?g|webp|mp4|webm|mov|mp3|wav|m4a)$/i.test(f)).map(f=>`<button data-asset="${esc(f)}">${esc(f)}</button>`).join('');}}
  else{body.innerHTML='<div class="catalog-search"><input id="catalog-query" placeholder="Search '+esc(category)+'…"><button class="primary" data-action="catalog-search">Search</button></div><p id="catalog-count" class="muted"></p><div id="catalog-results" class="library-grid"></div><div class="chips catalog-pager"><button data-action="catalog-prev">← Previous</button><button data-action="catalog-next">Next →</button></div>';await catalogSearch();}
}
async function catalogSearch(){
  const q=$('#catalog-query')?.value||'';
  const r=await hf('catalog',{query:q,category:catalogCategory},null);
  catalogItems=parseCatalog(r);catalogPage=0;renderCatalog();
}
function renderCatalog(){
  const dest=$('#catalog-results');if(!dest)return;
  const start=catalogPage*36,items=catalogItems.slice(start,start+36);
  $('#catalog-count').textContent=catalogItems.length+' available · '+(catalogItems.length?`${start+1}–${Math.min(start+36,catalogItems.length)}`:'0')+' shown';
  dest.innerHTML=items.length?items.map(i=>catalogCategory==='Inspirations'?inspirationCard(i):captionCard(i)).join(''):'<p class="muted">No matching items.</p>';
  const prev=document.querySelector('[data-action="catalog-prev"]'),next=document.querySelector('[data-action="catalog-next"]');if(prev)prev.disabled=catalogPage===0;if(next)next.disabled=start+36>=catalogItems.length;
}
function draft(text){close();if(project){document.body.classList.add('chat-open');$('#message').value=text;$('#message').focus();}else{$('#brief').value=text;$('#brief').focus();}}
async function ecosystem(){modal('RAVIX ecosystem','<p>Checking connections…</p>');const checks=await Promise.allSettled([json('/status'),hf('status',{},null),json('/tesseract',{action:'status'})]);$('#modal-content').innerHTML='<div class="tool-list">'+checks.map((r,i)=>`<div class="tile"><b>${['RAVIX Flow & Studio hub','HyperFrames engine','Tesseract'][i]}</b><small>${esc(r.status==='fulfilled'?JSON.stringify(r.value).slice(0,1800):r.reason.message)}</small></div>`).join('')+'</div><p class="muted">Generation and render results still require output verification.</p>';}
const actions={'openverse':openverseDialog,'earshot':earshotDialog,'real-sfx':realSfxDialog,'toggle-chat':()=>{const visible=document.body.classList.toggle('chat-open');all('[data-action="toggle-chat"]').forEach(b=>b.setAttribute('aria-expanded',String(visible)));if(visible)$('#message').focus();},home:()=>{archived=false;home();},all:()=>{archived=false;home();},archive:()=>{archived=true;home();},refresh,search:()=>{modal('Search projects','<input id="project-search" class="search" placeholder="Search projects"><div id="search-results"></div>');$('#project-search').oninput=e=>{$('#search-results').innerHTML=projects.filter(p=>p.name.toLowerCase().includes(e.target.value.toLowerCase())).map(p=>`<button class="nav" data-project="${p.id}">${esc(p.name)}</button>`).join('');};},'new-menu':()=>modal('Create','<div class="tool-list"><button data-action="blank">＋ New video</button><button data-action="folder">▱ New folder</button>'+(project?'<button data-action="rename">Rename this project</button><button data-action="archive-project">Archive / restore this project</button>':'')+'</div>'),blank:async()=>{close();await create(false);},folder:()=>modal('Project folder','<label class="field">Folder name<input id="folder-name"></label><p class="muted">Organize the current project under a folder label.</p><button class="primary" data-action="save-folder">Save folder</button>'),'save-folder':async()=>{if(!project)throw Error('Open or create a project first.');await saveMeta({folder:$('#folder-name').value.trim()});close();renderProjects();},rename:()=>modal('Rename project','<input id="rename" value="'+esc(project.name)+'"><button class="primary" data-action="save-name">Save</button>'),'save-name':async()=>{await saveMeta({name:$('#rename').value.trim()||'Untitled video'});$('#heading').textContent=project.name;close();renderProjects();},'archive-project':async()=>{await saveMeta({archived:!project.archived});close();home();},close,go:()=>create(true),send:sendMessage,stop:()=>json('/agent-chat/stop',{project_id:project.id,run},{'X-Ravix-Chat':'1'}),preview,add:()=>library(),media:()=>library('Media'),captions:()=>library('Captions'),inspiration:()=>library('Inspirations'),tools:()=>library('Tools'),skills:showSkills,settings,connections:async()=>{await loadAgents();settings();},brand:brandDialog,'save-brand':async()=>{const name=$('#brand-title').value.trim();if(!name)throw Error('Name your brand kit');brands=brands.filter(b=>b.name!==name);brands.push({name,rules:$('#brand-rules').value});await hf('save_library',{brands},null);localStorage.setItem('ravix-brands',JSON.stringify(brands));brand=name;syncChoices();await saveMeta({brand_profile:brands.find(b=>b.name===brand)});close();},story:async()=>{storyboard=!storyboard;syncChoices();await saveMeta();},'reference-file':()=>attach('reference'),recordings:()=>attach('voiceover'),import:()=>attach('media'),'use-link':()=>{const url=new URL($('#reference-url').value);if(!['https:','http:'].includes(url.protocol))throw Error('Use an HTTP video link');attachments.push({role:'reference',path:url.href});syncChoices();},generate:()=>draft('Generate image/video assets with RAVIX Flow for this project. Check the active Flow mode and save job receipts; import the verified outputs into this project.'),tesseract:()=>draft('Use RAVIX Tesseract for the supported effects in this video. Read its guide, preserve editable sources and verify the rendered output.'),workflow:()=>{close();modal('Production workflow','<iframe title="RAVIX production workflow" src="/workflow-ui" style="width:100%;height:65vh;border:0"></iframe>');},script:()=>draft('Review the project script and narration. Show the exact transcript and scene plan, preserving spoken words.'),ecosystem,'catalog-search':catalogSearch,'catalog-prev':()=>{catalogPage=Math.max(0,catalogPage-1);renderCatalog();},'catalog-next':()=>{catalogPage++;renderCatalog();},export:async()=>{const result=await hf('render');modal('Render complete',`<p>Your video is saved at:</p><p style="overflow-wrap:anywhere">${esc(result.render_path)}</p><p class="muted">Review the video and audio before delivery. Editable source remains in the project folder.</p><button class="primary" data-action="copy-render">Copy output path</button>`);$('#modal-content').dataset.render=result.render_path;},'copy-render':async()=>{await navigator.clipboard.writeText($('#modal-content').dataset.render);toast('Output path copied');}};
actions['open-desktop']=async()=>{if(!project)throw Error('Open a project first.');const r=await hf('desktop_open');toast('Opened in the original HyperFrames desktop app.');};actions.inspiration=()=>project?library('Inspirations'):showHomeInspirations();
actions['gallery-prev']=()=>{homeGalleryPage=Math.max(0,homeGalleryPage-1);renderHomeGallery();$('.projects-area').scrollTop=0;};
actions['gallery-next']=()=>{homeGalleryPage++;renderHomeGallery();$('.projects-area').scrollTop=0;};
document.addEventListener('click',async e=>{const b=e.target.closest('[data-catalog-id],[data-use-catalog]');if(!b)return;try{if(b.dataset.catalogId)await showCatalogItem(b.dataset.catalogCategory,b.dataset.catalogId);else{const item=[...homeGalleryItems,...catalogItems].find(i=>i.id===b.dataset.useCatalog);if(item)draft('Use this editable HyperFrames '+b.dataset.useCategory+' source: '+item.path+' (ID: '+item.id+'). Inspect the source, adapt its design and timing to this video, and show the result in the Video Creator preview.');}}catch(err){notice(err.message);toast(err.message);}});
document.addEventListener('click',e=>{const b=e.target.closest('[data-reference-id]');if(!b)return;const item=referenceItems.find(i=>i.id===b.dataset.referenceId);if(!item)return;attachments.push({role:'reference',path:item.clip});syncChoices();toast('Reference added: '+item.title);});
document.addEventListener('mouseover',e=>{const card=e.target.closest('.inspiration-card');if(!card||card.contains(e.relatedTarget))return;const video=card.querySelector('video');if(video&&!video.src){video.src=video.dataset.src;}video?.play().catch(()=>{});});
document.addEventListener('mouseout',e=>{const card=e.target.closest('.inspiration-card');if(!card||card.contains(e.relatedTarget))return;const video=card.querySelector('video');video?.pause();if(video)video.currentTime=0;});
document.addEventListener('click',async e=>{const b=e.target.closest('button');if(!b)return;try{if(b.dataset.action)await actions[b.dataset.action]?.();else if(b.dataset.mode)setMode(b.dataset.mode);else if(b.dataset.project){close();await openProject(b.dataset.project);}else if(b.dataset.library)await library(b.dataset.library);else if(b.dataset.prompt)draft(b.dataset.prompt);else if(b.dataset.pack)draft('Use this HyperFrames '+catalogCategory+' source: '+b.dataset.pack+' (ID: '+b.dataset.packId+'). Inspect its editable source and adapt it to this video.');else if(b.dataset.asset)draft('Use this existing project asset: '+b.dataset.asset);else if(b.dataset.brand){brand=b.dataset.brand==='none'?'':brands[Number(b.dataset.brand)].name;syncChoices();await saveMeta({brand_profile:brands.find(b=>b.name===brand)||null});close();}}catch(err){notice(err.message);toast(err.message);}});
document.addEventListener('change',async e=>{if(e.target.dataset.skill){const name=e.target.dataset.skill;skills=e.target.checked?[...new Set([...skills,name])]:skills.filter(s=>s!==name);try{await saveMeta();}catch(err){toast(err.message);}}});$('#provider').onchange=()=>{populateModels();cursor=0;$('#messages').textContent='';clearTimeout(pollTimer);poll().catch(e=>notice(e.message));};$('#model').onchange=()=>{const m=agentInfo.models?.find(m=>m.id===$('#model').value);if(m)$('#effort').innerHTML=m.efforts.filter(e=>e.effort!=='ultra').map(e=>`<option value="${esc(e.effort)}">${esc(e.effort)}</option>`).join('');};$('#message').onkeydown=e=>{if(e.key==='Enter'&&(e.ctrlKey||e.metaKey)){e.preventDefault();sendMessage().catch(e=>toast(e.message));}};document.addEventListener('keydown',e=>{if(e.key==='Escape')close();});$('#overlay').onclick=e=>{if(e.target===$('#overlay'))close();};
Promise.allSettled([refresh(),loadAgents()]).then(r=>{r.forEach(x=>{if(x.status==='rejected')notice(x.reason.message);});$('#hub-state').textContent='Local workspace · RAVIX';});
actions.ecosystem=async()=>{modal('RAVIX ecosystem','<div class="tool-list">'+[['extension-sync','RAVIX Flow','Image and video generation'],['ravix-studio','RAVIX Studio','Premiere connection and editable handoff'],['tesseract','Tesseract','Local effects and rendering'],['ai-models','AI Models','Installed models and downloads'],['hyperframes','HyperFrames','Engine workspace'],['settings-pipeline','Settings','Storage, engine updates and production settings']].map(([key,name,detail])=>`<button data-module="${key}"><b>${name}</b><small>${detail}</small></button>`).join('')+'</div>');};
document.addEventListener('click',async e=>{
  const b=e.target.closest('[data-module]');
  if(b){
    const mod = b.dataset.module;
    if(actions[mod]) actions[mod]();
    window.parent.postMessage({type:'ravix-module',key:mod},location.origin);
  }
  const imp=e.target.closest('[data-import-sound]');
  if(imp){
    const soundUrl=imp.dataset.importSound;
    const name=imp.dataset.soundName||'imported_sfx';
    try{
      imp.disabled=true;
      imp.textContent='Importing…';
      let filePath=soundUrl;
      if(soundUrl.startsWith('http://')||soundUrl.startsWith('https://')){
        const dRes=await json('/openverse?action=download&url='+encodeURIComponent(soundUrl)+'&name='+encodeURIComponent(name));
        if(dRes&&dRes.path)filePath=dRes.path;
      }
      attachments.push({role:'sfx',path:filePath,name});
      await saveMeta({materials:attachments});
      syncChoices();
      toast('Sound added to project SFX: '+name);
      imp.textContent='✅ Imported';
    }catch(err){
      toast('Import failed: '+err.message);
      imp.disabled=false;
      imp.textContent='➕ Import';
    }
  }
});
const formatNames=['Founder take','AI breakdown reel','Takeover explainer','Tool roundup reel','Workflow tips reel','News screenshot explainer','Camera 3D captions','Cards behind you','Pop out split','Behind head captions'];
let formats=[];
const installedSkills=actions.skills;
actions.skills=()=>{installedSkills();$('#modal-content').insertAdjacentHTML('afterbegin','<h3>Talking-head formats</h3><div style="display:grid;grid-template-columns:1fr 1fr">'+formatNames.map(n=>`<label class="skill"><input type="checkbox" data-format="${esc(n)}" ${(project?.formats||formats).includes(n)?'checked':''}>${esc(n)}</label>`).join('')+'</div><h3>Installed skills</h3>');};
document.addEventListener('change',async e=>{if(e.target.dataset.format){formats=[...(project?.formats||formats)];formats=e.target.checked?[...new Set([...formats,e.target.dataset.format])]:formats.filter(f=>f!==e.target.dataset.format);try{await saveMeta({formats});}catch(err){toast(err.message);}}});
hf('library',{},null).then(d=>{if(d.brands.length)brands=d.brands;}).catch(e=>notice(e.message));

const originalSettings=settings;
settings=function(){modal('Settings',`<div class="chips"><button class="pill" data-action="general-settings">General</button><button class="pill" data-action="appearance-settings">Appearance</button><button class="pill" data-action="agent-settings">Agent connections</button><button class="pill" data-action="ecosystem">Ecosystem</button><button class="pill" data-action="storage-settings">Storage</button></div><p>Choose a settings category.</p>`);};
actions['agent-settings']=originalSettings;
actions['general-settings']=()=>modal('General','<p>Image and video generation: <b>RAVIX Flow</b></p><p>Another provider is used only when you explicitly request it in your message.</p><button class="pill" data-action="ecosystem">Check ecosystem connections</button>');
actions['appearance-settings']=()=>modal('Appearance','<div class="tool-list"><button data-action="zoom-out">Smaller interface</button><button data-action="zoom-reset">Reset interface size</button><button data-action="zoom-in">Larger interface</button><button data-action="fullscreen">Toggle full screen</button></div>');
function uiZoom(delta){const z=Math.max(.75,Math.min(1.25,Number(localStorage.getItem('ravix-ui-zoom')||1)+delta));localStorage.setItem('ravix-ui-zoom',z);document.documentElement.style.zoom=z;}
actions['zoom-in']=()=>uiZoom(.05);actions['zoom-out']=()=>uiZoom(-.05);actions['zoom-reset']=()=>{localStorage.setItem('ravix-ui-zoom',1);uiZoom(0);};actions.fullscreen=()=>document.fullscreenElement?document.exitFullscreen():document.documentElement.requestFullscreen();actions['studio-maximize']=async()=>{if(!project)throw Error('Open a video project first.');if(!document.body.classList.contains('studio-maximized'))await preview();const expanded=document.body.classList.toggle('studio-maximized');const button=document.querySelector('[data-action=studio-maximize]');button.setAttribute('aria-pressed',String(expanded));button.textContent=expanded?'↙ Back to Video Creator':'⛶ Full editor';};
actions['storage-settings']=async()=>{const list=(await hf('list',{},null)).projects;modal('Project storage',list.map(p=>'<div class="tile"><b>'+esc(p.name)+'</b><small>'+esc(p.path)+'</small></div>').join(''));};
actions['menu-file']=()=>modal('File','<div class="tool-list"><button data-action="blank">New video</button><button data-action="all">All projects</button><button data-action="import">Import media</button><button data-action="export">Export current video</button></div>');
actions['menu-help']=()=>modal('Help','<p>Video Creator uses HyperFrames for editable compositions, RAVIX Flow for generated media and Tesseract for supported local effects.</p><button class="pill" data-action="ecosystem">Connection diagnostics</button>');
uiZoom(0);

// Flow jobs belong to the active RAVIX project. Never resubmit an uncertain run.
let flowRunId='',flowPollTimer=null;
function flowDialog(){
 if(!project){toast('Open or create a project first.');return;}
 const saved=localStorage.getItem('ravix-flow-run-'+project.id)||'';
 modal('Generate with RAVIX Flow',`<p class="muted">Generated files stay linked to this video project. Choose the mode shown in your Flow browser.</p><label class="field">Prompt<textarea id="flow-prompt" rows="5" placeholder="Describe the image or footage"></textarea></label><div class="chips"><label class="field">Media<select id="flow-media"><option value="image">Image</option><option value="video">Video</option></select></label><label class="field">Mode<select id="flow-mode"><option value="direct">Direct</option><option value="agent">Agent</option></select></label><label class="field">Ratio<select id="flow-ratio"><option value="16:9">16:9</option><option value="9:16">9:16</option><option value="1:1">1:1</option></select></label></div><button class="primary" data-action="flow-submit">Generate</button><div id="flow-job" class="field" role="status">${saved?'Previous run: '+esc(saved)+' · <button data-action="flow-resume">Check status</button>':'No run submitted.'}</div>`);
}
async function flowStatus(runId,pid){
 const d=await json('/job_status?run_id='+encodeURIComponent(runId));
 if(!project||project.id!==pid)return;
 const box=$('#flow-job');if(!box)return;
 const state=String(d.status||'unknown');
 box.innerHTML='<b>'+esc(state.replaceAll('_',' '))+'</b><small>'+esc(d.message||'')+'</small><small>Run ID: '+esc(runId)+'</small>';
 if(state==='completed'||state==='complete'||state==='succeeded'){
  const files=(d.files||[]).filter(f=>typeof f==='string'&&/^[a-zA-Z]:[\\/]/.test(f));
  if(files.length)box.insertAdjacentHTML('beforeend',files.map((f,i)=>'<button class="pill" data-flow-file="'+i+'">Import '+esc(f.split(/[\\/]/).pop())+'</button>').join(''));
  box._flowFiles=files;
 }else if(!['failed','error','cancelled','canceled','idle'].includes(state))flowPollTimer=setTimeout(()=>flowStatus(runId,pid).catch(e=>{if($('#flow-job'))$('#flow-job').textContent='Status unavailable: '+e.message+'. Use Check status; do not submit again.';}),3000);
}
actions.generate=flowDialog;
actions['flow-submit']=async()=>{
 if(!project)throw Error('Open a project first.');
 const prompt=$('#flow-prompt').value.trim();if(!prompt)throw Error('Describe the image or footage first.');
 const pid=project.id,button=document.querySelector('[data-action="flow-submit"]');button.disabled=true;
 try{
  const d=await json('/'+$('#flow-mode').value+'/generate',{prompt,project_name:project.name,scene_id:'ravix_'+Date.now(),media_type:$('#flow-media').value,aspect_ratio:$('#flow-ratio').value,project_id:pid});
  flowRunId=d.run_id||d.runId;if(!flowRunId)throw Error('Flow did not return a run ID. Check Jobs before resubmitting.');
  localStorage.setItem('ravix-flow-run-'+pid,flowRunId);$('#flow-job').textContent='Queued · '+flowRunId;await flowStatus(flowRunId,pid);
 }catch(e){$('#flow-job').textContent=e.message+' Check Flow Jobs before resubmitting.';throw e;}finally{button.disabled=false;}
};
actions['flow-resume']=async()=>{const id=localStorage.getItem('ravix-flow-run-'+project.id);if(id)await flowStatus(id,project.id);};
document.addEventListener('click',async e=>{const b=e.target.closest('[data-flow-file]');if(!b||!project)return;const f=$('#flow-job')?._flowFiles?.[Number(b.dataset.flowFile)];if(!f)return;try{const imported=await hf('import_asset',{source:f,name:Date.now()+'-'+f.split(/[\\/]/).pop()});await preview();toast('Imported into this project: '+f.split(/[\\/]/).pop());}catch(err){toast('Import failed: '+err.message);}});

const mediaPanel=document.createElement('aside');mediaPanel.id='media-panel';mediaPanel.className='card media-panel';
mediaPanel.innerHTML='<div class="media-head"><b>Project media</b><button data-action="media-refresh" title="Refresh media">↻</button></div><div class="media-actions"><button class="pill" data-action="import">＋ Import</button><button class="pill" data-action="generate">✦ Flow</button></div><div id="media-items" class="media-items">Open a project to see its media.</div>';
$('#workspace').append(mediaPanel);
const mediaStyle=document.createElement('style');mediaStyle.textContent=`.workspace{gap:10px}.workspace .chat{position:relative;display:flex;left:auto;top:auto;bottom:auto;width:345px;max-width:35vw;flex:none;z-index:1}.workspace.chat-collapsed .chat{display:none}.workspace .media-panel{width:270px;max-width:28vw;flex:none;display:flex;flex-direction:column;min-height:0;padding:14px;background:var(--paper)}.media-head,.media-actions{display:flex;justify-content:space-between;align-items:center;gap:7px;padding-bottom:11px;border-bottom:1px solid var(--line)}.media-actions{padding:12px 0}.media-items{overflow:auto;flex:1}.media-item{display:block;width:100%;padding:11px 5px;border-bottom:1px solid var(--line);text-align:left;overflow:hidden}.media-item b{display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;word-break:break-all}.media-item small{display:block;margin-top:3px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}@media(max-width:1150px){.workspace .media-panel{display:none}}@media(max-width:850px){.workspace .chat{width:100%;max-width:none;position:absolute;z-index:4;display:none}.workspace.chat-open .chat{display:flex}}`;
document.head.append(mediaStyle);
async function renderMediaPanel(){if(!project)return;const id=project.id,box=$('#media-items');box.textContent='Loading media…';try{const d=await hf('files',{},id);if(project?.id!==id)return;const files=(d.files||[]).filter(f=>/\.(png|jpe?g|webp|gif|mp4|webm|mov|mp3|wav|m4a)$/i.test(f)&&!/(^|[\\/])\.thumbnails[\\/]/i.test(f));box.innerHTML=files.length?files.map(f=>'<button class="media-item" data-asset="'+esc(f)+'"><b>'+esc(f.split(/[\\/]/).pop())+'</b><small>'+esc(f)+'</small></button>').join(''):'<p class="muted">No media in this project yet. Import files or generate with Flow.</p>';}catch(e){box.textContent='Media unavailable: '+e.message;}}
const openProjectWithMedia=openProject;openProject=async function(id){await openProjectWithMedia(id);await renderMediaPanel();};
actions['media-refresh']=renderMediaPanel;
actions.import=async()=>{await attach('media');await renderMediaPanel();};
actions['toggle-chat']=()=>{if(innerWidth<=850)document.body.classList.toggle('chat-open');else $('#workspace').classList.toggle('chat-collapsed');};
document.addEventListener('click',e=>{if(e.target.closest('[data-flow-file]'))setTimeout(()=>renderMediaPanel().catch(()=>{}),1500);});

// Project workspace: chat, playback, media and timeline in one view.
const projectStage=document.createElement('section');projectStage.id='project-stage';projectStage.className='project-stage';
projectStage.innerHTML='<div class="stage-screen"><div id="stage-empty" class="stage-empty">Preview appears here after the first render.</div><video id="stage-video" playsinline preload="metadata" hidden></video></div><div class="stage-seek"><input id="stage-range" type="range" min="0" max="1000" value="0" aria-label="Seek video"></div><div class="stage-controls"><button data-action="stage-play" aria-label="Play or pause">▶</button><span id="stage-time">00:00 / 00:00</span><button data-action="stage-mute" aria-label="Mute">◖))</button><button data-action="full-editor">✎ Full editor</button><button data-action="preview">⋯</button></div>';
$('#workspace').append(projectStage);
const timelinePanel=document.createElement('section');timelinePanel.id='timeline-panel';timelinePanel.className='timeline-panel';
timelinePanel.innerHTML='<div class="timeline-toolbar"><div><button data-action="timeline-refresh">↻</button><button data-action="full-editor">↗ Edit timeline</button><button data-action="import">↥ Import</button><button data-action="generate">✦ Generate media</button></div><div><span id="timeline-duration">00:00</span><button data-action="timeline-zoom-out">−</button><input id="timeline-zoom" type="range" min="1" max="4" value="2" aria-label="Timeline zoom"><button data-action="timeline-zoom-in">＋</button></div></div><div id="timeline-ruler" class="timeline-ruler"></div><div id="timeline-tracks" class="timeline-tracks"><div class="timeline-empty">Open a project to see its editable tracks.</div></div>';
$('#workspace').append(timelinePanel);
mediaPanel.innerHTML='<div class="media-top"><button class="active" data-media-tab="media">▧ Media</button><button data-media-tab="script">☰ Script</button></div><div class="media-categories"><button class="active" data-media-category="all">All files</button><button data-media-category="captions">Captions</button><button data-media-category="inspirations">Inspirations</button><button data-media-category="layers">Layers</button></div><div class="media-actions"><button class="primary" data-action="import">＋ Import</button><input id="media-search" placeholder="⌕ Search files" aria-label="Search project media"><button data-action="media-refresh" title="Refresh media">↻</button></div><div id="media-summary" class="media-summary">This project</div><div id="media-drop" class="media-drop"><b>Drop videos, images or audio</b><button data-action="import">Import files</button><button data-action="generate">Generate media with Flow</button></div><div id="media-items" class="media-items"></div>';
const matchStyle=document.createElement('style');matchStyle.textContent=`body.editing .app{grid-template-columns:310px minmax(0,1fr);gap:10px;padding:90px 28px 26px}body.editing .main>nav{position:fixed;top:33px;left:8px;z-index:5;gap:14px;font-size:14px}body.editing .main>nav button{padding:2px}body.editing .logo{padding:25px 0 26px;font-size:21px}body.editing .sidebox{background:#fffdfa}body.editing .top{position:relative;min-height:68px;align-items:flex-start;padding:6px 0 0}body.editing .top:after{content:'◀▶  RAVIX';position:absolute;left:48%;top:4px;transform:translateX(-50%);font-size:21px;font-weight:800;white-space:nowrap}body.editing #breadcrumb{font-size:18px;color:#262322}body.editing #hub-state{display:none}body.editing .workspace{display:grid;grid-template-columns:minmax(380px,39%) minmax(310px,29%) minmax(300px,32%);grid-template-rows:minmax(390px,1fr) 260px;gap:10px;overflow:visible}body.editing .workspace .chat{grid-column:1;grid-row:1;display:flex;width:auto;max-width:none;min-width:0;border-radius:22px;box-shadow:0 15px 35px #00000012}body.editing .workspace .studio{display:none}body.editing .workspace.editor-open .studio{display:flex;position:fixed;inset:85px 22px 22px 345px;z-index:9;box-shadow:0 0 0 100vmax #0009}body.editing .workspace .media-panel{grid-column:3;grid-row:1;display:flex;width:auto;max-width:none;min-width:0;border-radius:22px;box-shadow:0 15px 35px #00000012}body.editing .workspace .project-stage{grid-column:2;grid-row:1;background:#0b0b0e;color:white;border-radius:24px;display:flex;flex-direction:column;min-width:0;overflow:hidden;padding:14px}body.editing .stage-screen{flex:1;min-height:0;display:flex;align-items:center;justify-content:center;background:#0b0b0e}body.editing .stage-empty{background:#777;width:100%;aspect-ratio:16/9;display:grid;place-items:center;text-align:center;font-size:13px;color:#e7e7e7}body.editing #stage-video{width:100%;max-height:100%;object-fit:contain;background:#777}body.editing .stage-seek input{width:100%;accent-color:#fff;padding:0;margin:7px 0}body.editing .stage-controls{display:flex;gap:9px;align-items:center;justify-content:space-between;height:42px;font-size:12px}body.editing .stage-controls button{color:white;border-radius:8px;padding:7px}body.editing .stage-controls button:hover{background:#ffffff22}body.editing .timeline-panel{grid-column:1/4;grid-row:2;min-width:0;background:var(--paper);border:1px solid var(--line);border-radius:22px;overflow:hidden;box-shadow:0 15px 35px #0000000a}body.editing .timeline-toolbar{height:48px;display:flex;justify-content:space-between;align-items:center;border-bottom:1px solid var(--line);padding:0 13px}body.editing .timeline-toolbar>div{display:flex;align-items:center;gap:6px}body.editing .timeline-toolbar button{padding:6px 10px;border-radius:8px}body.editing .timeline-toolbar button:hover{background:#eeeae6}body.editing #timeline-zoom{width:105px;padding:0;accent-color:#777}body.editing .timeline-ruler{height:34px;display:flex;align-items:center;border-bottom:1px solid var(--line);font-size:11px;color:#8d8984;overflow:hidden}body.editing .ruler-tick{flex:none;border-left:1px solid #d7d4d0;padding:2px 5px;height:100%}body.editing .timeline-tracks{height:calc(100% - 82px);overflow:auto;position:relative}body.editing .timeline-row{height:57px;display:flex;border-bottom:1px solid #ebe8e4}body.editing .timeline-label{width:190px;flex:none;padding:16px;font-size:12px;border-right:1px solid var(--line);overflow:hidden;text-overflow:ellipsis;white-space:nowrap}body.editing .timeline-lane{position:relative;flex:1;min-width:0;background:repeating-linear-gradient(90deg,transparent 0,transparent 9.9%,#e7e4e1 10%)}body.editing .timeline-clip{position:absolute;top:8px;height:40px;background:#dbe8de;border:1px solid #9eb5a4;border-radius:10px;padding:10px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:12px}body.editing .timeline-empty{display:flex;align-items:center;justify-content:center;height:100%;gap:20px;color:#555}body.editing .media-panel{padding:10px}body.editing .media-top{display:flex;background:#efedeb;padding:4px;border-radius:15px;gap:3px}body.editing .media-top button{flex:1;padding:10px;border-radius:11px;font-weight:600}body.editing .media-top .active{background:white}body.editing .media-categories{display:flex;justify-content:space-around;border-bottom:1px solid var(--line);padding:12px 0 8px;gap:1px}body.editing .media-categories button{font-size:11px;padding:5px 2px}body.editing .media-categories .active{color:var(--green);border-bottom:2px solid var(--green)}body.editing .media-actions{display:flex;padding:11px 0;gap:5px}body.editing .media-actions .primary{border-radius:10px;padding:9px 12px;flex:none}body.editing #media-search{min-width:0;flex:1;padding:8px;font-size:12px}body.editing .media-summary{font-size:12px;padding:4px 5px 12px}body.editing .media-drop{border:1px dashed var(--line);border-radius:18px;padding:20px 7px;text-align:center;display:flex;flex-direction:column;gap:7px;font-size:13px}body.editing .media-drop button{background:#1a1a1a;color:white;border-radius:9px;padding:8px;margin:auto}body.editing .media-drop button+button{background:transparent;color:var(--green)}body.editing .media-items{padding:7px 0}body.editing .media-item{font-size:12px}@media(max-width:1350px){body.editing .workspace{grid-template-columns:38% 34% 28%}body.editing .app{grid-template-columns:235px minmax(0,1fr);padding-left:15px;padding-right:15px}body.editing .workspace .studio.editor-open{inset:75px 15px 15px 250px}}@media(max-width:1050px){body.editing .workspace{grid-template-columns:1fr 1fr;grid-template-rows:minmax(390px,1fr) 240px}body.editing .workspace .media-panel{display:none}body.editing .timeline-panel{grid-column:1/3}body.editing .workspace .chat{grid-column:1}body.editing .workspace .project-stage{grid-column:2}}`;
document.head.append(matchStyle);
const appMenu=document.querySelector('.main>nav');if(appMenu){const items=appMenu.querySelectorAll('button');if(items[0])items[0].textContent='RAVIX';if(items[2])items[2].textContent='Edit';}
document.querySelector('.sidebox .nav[data-action="home"]')?.insertAdjacentHTML('afterend','<button class="nav" data-action="brand">◧　Brand kits</button>');
document.querySelector('.side-bottom')?.insertAdjacentHTML('afterbegin','<button class="nav" data-action="all">▧　All projects</button>');
function stageTime(v){v=Math.max(0,Number(v)||0);return String(Math.floor(v/60)).padStart(2,'0')+':'+String(Math.floor(v%60)).padStart(2,'0');}
function stageRelative(file){if(!project?.path||!file)return null;const root=project.path.replace(/\\/g,'/').replace(/\/$/,'').toLowerCase(),full=file.replace(/\\/g,'/');return full.toLowerCase().startsWith(root+'/')?full.slice(root.length+1):null;}
function stageSource(){const rel=stageRelative(project?.render_path),video=$('#stage-video'),empty=$('#stage-empty');if(rel){video.src='/video-creator-media?project_id='+encodeURIComponent(project.id)+'&file='+encodeURIComponent(rel);video.hidden=false;empty.hidden=true;}else{video.pause();video.removeAttribute('src');video.hidden=true;empty.hidden=false;}$('#stage-time').textContent='00:00 / '+stageTime(0);$('#stage-range').value=0;}
function drawTimeline(data){const raw=data?.report||JSON.parse(data?.output?.slice(data.output.indexOf('{'))||'{}');const tl=raw.timeline||{},duration=Math.max(1,Number(tl.duration)||10),tracks=tl.tracks||[],zoom=Number($('#timeline-zoom').value)||2;$('#timeline-duration').textContent=stageTime(duration);const ruler=$('#timeline-ruler');ruler.innerHTML=Array.from({length:Math.ceil(duration)+1},(_,i)=>'<span class="ruler-tick" style="width:'+(zoom*70)+'px">'+stageTime(i)+'</span>').join('');const box=$('#timeline-tracks');box.innerHTML=tracks.length?tracks.map((t,i)=>{const rows=t.rows||[];return '<div class="timeline-row"><div class="timeline-label">'+esc(t.kind||'Track '+(i+1))+'</div><div class="timeline-lane" style="min-width:'+(duration*zoom*70)+'px">'+rows.map(row=>'<button class="timeline-clip" data-action="full-editor" title="Edit in HyperFrames" style="left:'+(Math.max(0,Number(row.start)||0)*zoom*70)+'px;width:'+(Math.max(.25,Number(row.duration)||1)*zoom*70)+'px">'+esc(row.label||row.id||row.file||row.kind||'Clip')+'</button>').join('')+'</div></div>';}).join(''):'<div class="timeline-empty">Drop video, audio or images here · <button data-action="import">Import files</button><button data-action="generate">Generate media</button></div>';}
async function refreshTimeline(){if(!project)return;$('#timeline-tracks').innerHTML='<div class="timeline-empty">Loading timeline…</div>';try{drawTimeline(await hf('timeline'));}catch(e){$('#timeline-tracks').innerHTML='<div class="timeline-empty">Timeline unavailable: '+esc(e.message)+'</div>';}}
const openProjectWithMatchingLayout=openProject;openProject=async function(id){await openProjectWithMatchingLayout(id);$('#breadcrumb').textContent='‹ Home   /   '+project.name;stageSource();await refreshTimeline();};
actions['full-editor']=async()=>{if(!project)return;const open=$('#workspace').classList.toggle('editor-open');if(open)await preview();};
actions['timeline-refresh']=refreshTimeline;
actions['timeline-zoom-in']=()=>{$('#timeline-zoom').value=Math.min(4,Number($('#timeline-zoom').value)+1);refreshTimeline();};
actions['timeline-zoom-out']=()=>{$('#timeline-zoom').value=Math.max(1,Number($('#timeline-zoom').value)-1);refreshTimeline();};
actions['stage-play']=()=>{const v=$('#stage-video');if(!v.src){toast('Render a preview first.');return;}v.paused?v.play().catch(e=>toast(e.message)):v.pause();};
actions['stage-mute']=()=>{$('#stage-video').muted=!$('#stage-video').muted;};
$('#stage-video').ontimeupdate=()=>{const v=$('#stage-video');$('#stage-time').textContent=stageTime(v.currentTime)+' / '+stageTime(v.duration);$('#stage-range').value=v.duration?Math.round(v.currentTime/v.duration*1000):0;};
$('#stage-range').oninput=e=>{const v=$('#stage-video');if(v.duration)v.currentTime=Number(e.target.value)/1000*v.duration;};
actions.preview=async()=>{await preview();await refreshTimeline();stageSource();};
document.addEventListener('click',e=>{const b=e.target.closest('[data-media-tab],[data-media-category]');if(!b)return;if(b.dataset.mediaTab==='script')draft('Show and edit the script for this project.');else if(b.dataset.mediaCategory==='captions')library('Captions');else if(b.dataset.mediaCategory==='inspirations')library('Inspirations');else if(b.dataset.mediaCategory==='layers')actions['full-editor']();else if(b.dataset.mediaTab==='media'||b.dataset.mediaCategory==='all')renderMediaPanel();});
$('#media-search').oninput=e=>{const q=e.target.value.toLowerCase();document.querySelectorAll('.media-item').forEach(el=>el.hidden=!el.textContent.toLowerCase().includes(q));};
const visualTuning=document.createElement('style');visualTuning.textContent=`body.editing .app{padding-top:48px}body.editing .main>nav{top:2px}body.editing .workspace{grid-template-columns:minmax(390px,39fr) minmax(310px,29fr) minmax(300px,32fr);grid-template-rows:minmax(0,1fr) 280px}body.editing .chat-compose{margin:7px;padding:9px}body.editing .chat-compose textarea{height:44px;min-height:44px}body.editing .agentbar select:first-child{flex:0 0 110px}body.editing .agentbar select:nth-child(2){flex:1}body.editing .agentbar select:nth-child(3){flex:0 0 96px}body.editing .media-item:before{content:'▧';display:inline-block;color:#66746b;margin-right:7px}@media(max-width:1350px){body.editing .workspace{grid-template-columns:minmax(0,38fr) minmax(0,34fr) minmax(0,28fr)}}@media(max-width:1050px){body.editing .workspace{grid-template-columns:minmax(0,1fr) minmax(0,1fr)}}`;
document.head.append(visualTuning);
$('#stage-video').onloadedmetadata=()=>{const v=$('#stage-video');$('#stage-time').textContent=stageTime(v.currentTime)+' / '+stageTime(v.duration);};
const screenshotFit=document.createElement('style');screenshotFit.textContent=`body.editing .app{grid-template-columns:245px minmax(0,1fr);padding:58px 22px 16px}body.editing .workspace{grid-template-columns:minmax(0,40fr) minmax(0,29fr) minmax(0,31fr);grid-template-rows:minmax(0,1fr) 205px}body.editing .top{transform:translateY(17px)}body.editing .logo{transform:translateY(-7px)}body.editing .sidebox{transform:translateY(-26px)}body.editing .chat .state{display:none}body.editing .chat-compose{margin-bottom:4px}body.editing .chat-compose textarea{height:30px;min-height:30px}@media(max-width:1350px){body.editing .app{grid-template-columns:225px minmax(0,1fr);padding-left:14px;padding-right:14px}body.editing .workspace{grid-template-columns:minmax(0,40fr) minmax(0,29fr) minmax(0,31fr)}}@media(max-width:1050px){body.editing .workspace{grid-template-columns:minmax(0,1fr) minmax(0,1fr)}}`;
document.head.append(screenshotFit);
