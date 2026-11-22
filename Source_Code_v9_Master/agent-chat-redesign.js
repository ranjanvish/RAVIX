// Conversation-first RAVIX chat. Provider events remain available under the activity menu.
(() => {
  const css = document.createElement('style');
  css.textContent = `
    body{background:#f7f9f8;color:#17221e;font-family:'Segoe UI',system-ui,sans-serif}
    header{background:#f7f9f8;border-bottom:1px solid #e3e9e6;max-height:46vh;padding:10px}
    .toolbar{display:grid;grid-template-columns:repeat(4,minmax(0,1fr)) auto;gap:6px;align-items:stretch}
    .chat-select-card{min-width:0;border:1px solid #e1e8e4;background:#fff;border-radius:12px;padding:7px 9px;box-shadow:0 2px 10px #174f3908}
    .chat-select-card label{display:block;color:#697770;font-size:10px;letter-spacing:.01em;margin-bottom:3px}
    .chat-select-card select,.chat-select-card #project{display:block;width:100%;max-width:none;margin:0;border:0;background:transparent;padding:5px 0;font-size:12px;color:#17221e;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .chat-header-actions{display:flex;align-items:center;gap:3px}.chat-header-actions button{margin:0!important;border:1px solid #e1e8e4!important;border-radius:9px!important;background:#fff!important;padding:6px 9px!important}
    .connection{padding:6px 3px 0;color:#697770}.connection #state{font-size:11px;font-weight:600;color:#24664a}.connection #catalog{font-size:10px}
    #messages{padding:17px 14px 28px;background:#fafcfb;scroll-behavior:auto}
    .chat-entry{display:grid;grid-template-columns:33px minmax(0,1fr);gap:9px;margin-bottom:16px;align-items:start}
    .chat-avatar{width:33px;height:33px;border-radius:10px;display:grid;place-items:center;background:#174f39;color:#fff;font-weight:800;font-size:17px;flex:none}
    .chat-entry.user .chat-avatar{border-radius:50%;background:#d3f2e4;color:#1a6a4a;font-size:12px}
    .chat-entry.antigravity .chat-avatar{background:#1c2520}.chat-entry.claude .chat-avatar{background:#f3e3d7;color:#b75c2c}
    .chat-avatar svg{width:24px;height:24px}
    .chat-entry-body{min-width:0}.chat-meta{display:flex;align-items:center;gap:7px;min-height:25px;font-size:12px;font-weight:700;color:#22332b}
    .chat-meta .chat-provider{font-size:10px;font-weight:500;color:#788880}.chat-meta .chat-copy{margin-left:auto;padding:2px 6px;border:0;background:transparent;color:#697770;font-size:11px}
    .chat-entry .message{margin:0;border:1px solid #e5eae7;border-radius:13px;padding:12px 14px;background:#f0f3f1;color:#26352e;font-size:13px;line-height:1.65;white-space:pre-wrap;overflow-wrap:anywhere;box-shadow:0 2px 10px #174f3906}
    .chat-entry.user .message{background:#dff4eb;border-color:#d6eee1}.chat-entry .chat-sent-file{border:1px solid #d3e6d8;border-radius:8px;padding:6px 8px;background:#f8fcfa}
    .chat-working{display:grid;grid-template-columns:33px minmax(0,1fr);gap:9px;margin:0 0 16px}.chat-working .chat-work-body{border:1px solid #e4eae7;border-radius:13px;background:#f1f5f3;padding:12px;color:#53665a;font-size:12px}
    .chat-spinner{display:inline-block;width:15px;height:15px;border:2px solid #b8e4ca;border-top-color:#198253;border-radius:50%;animation:chatspin .8s linear infinite;vertical-align:middle;margin-right:7px}@keyframes chatspin{to{transform:rotate(360deg)}}
    footer{box-shadow:0 5px 22px #174f3911;border-color:#dce7df;margin:9px;border-radius:16px;padding:10px}footer textarea{height:78px;font-size:13px}footer .row{align-items:center;gap:5px}footer .row button{font-size:12px;padding:7px 9px}#send{border-radius:10px;background:linear-gradient(100deg,#08794f,#0a9366);font-weight:700;padding:8px 13px}#chat-files{margin-bottom:5px}
    @media(max-width:700px){.toolbar{grid-template-columns:repeat(2,minmax(0,1fr))}.chat-header-actions{grid-column:1/-1;justify-content:flex-end}header{max-height:42vh}}
  `;
  document.head.append(css);

  const toolbar = document.querySelector('.toolbar');
  const actions = document.createElement('div'); actions.className = 'chat-header-actions';
  for (const id of ['refresh']) actions.append($(id));
  for (const button of [...toolbar.querySelectorAll('button')]) if (button.parentElement === toolbar) actions.append(button);
  const cards = [];
  for (const [id, label] of [['provider','Agent'], ['model','Provider / Model'], ['effort','Version / Tier'], ['project','Project']]) {
    const card = document.createElement('div'); card.className = 'chat-select-card';
    const caption = document.createElement('label'); caption.textContent = label; if (id !== 'project') caption.htmlFor = id;
    card.append(caption, $(id)); cards.push(card);
  }
  toolbar.replaceChildren(...cards, actions);

  const icons = {
    codex: '<svg viewBox="0 0 48 48" fill="none" stroke="white" stroke-width="2.4" stroke-linejoin="round"><path d="M24 5c5-3 12 0 13 7 6 1 9 8 6 13 3 6-1 13-7 14-3 6-11 7-16 3-6 2-12-3-12-9-5-3-6-10-2-15 0-7 7-11 13-9 2-2 4-3 5-4Z"/><path d="M16 13 28 8 37 14 36 27 28 36 15 32 11 22 19 15 30 18 32 28 24 34 17 28 19 20 27 17"/></svg>',
    antigravity: '<svg viewBox="0 0 48 48" fill="none"><path d="M24 5 42 40H32l-8-17-8 17H6L24 5Z" fill="white"/><path d="M18 35h12" stroke="#7bd4a1" stroke-width="4"/></svg>',
    claude: '<span aria-hidden="true">✳</span>'
  };
  msg = function (value, cls = '') {
    const feed = $('messages'), follow = feed.scrollHeight - feed.scrollTop - feed.clientHeight < 90;
    const entry = document.createElement('div'); entry.className = 'chat-entry ' + (cls === 'user' ? 'user' : $('provider').value);
    const avatar = document.createElement('div'); avatar.className = 'chat-avatar'; avatar.innerHTML = cls === 'user' ? '<span>YOU</span>' : icons[$('provider').value] || icons.codex;
    const body = document.createElement('div'); body.className = 'chat-entry-body';
    const meta = document.createElement('div'); meta.className = 'chat-meta';
    const name = document.createElement('span'); name.textContent = cls === 'user' ? 'You' : $('provider').selectedOptions[0]?.text || 'Agent'; meta.append(name);
    if (cls !== 'user') { const copy = document.createElement('button'); copy.className = 'chat-copy'; copy.type = 'button'; copy.textContent = 'Copy'; copy.title = 'Copy response'; meta.append(copy); copy.onclick = async () => { try { await navigator.clipboard.writeText(bubble.textContent); copy.textContent = 'Copied'; setTimeout(() => copy.textContent = 'Copy', 1300); } catch {} }; }
    const bubble = document.createElement('div'); bubble.className = 'message ' + cls; bubble.textContent = value;
    body.append(meta, bubble); entry.append(avatar, body); feed.append(entry); if (follow) feed.scrollTop = feed.scrollHeight;
    return bubble;
  };

  let working = null;
  function showWorking(text = 'Agent is working… Response will appear as it arrives.') {
    if (working) { working.querySelector('.chat-work-body').lastChild.textContent = text; return; }
    const card = document.createElement('div'); card.className = 'chat-working';
    const avatar = document.createElement('div'); avatar.className = 'chat-avatar'; avatar.innerHTML = icons[$('provider').value] || icons.codex;
    const body = document.createElement('div'); body.className = 'chat-work-body'; const spinner = document.createElement('span'); spinner.className = 'chat-spinner'; body.append(spinner, document.createTextNode(text));
    card.append(avatar, body); $('messages').append(card); working = card; $('messages').scrollTop = $('messages').scrollHeight;
  }
  function hideWorking() { working?.remove(); working = null; }
  const previousEvent = event;
  event = function (line) {
    const feed = $('messages'), follow = feed.scrollHeight - feed.scrollTop - feed.clientHeight < 90;
    let item; try { item = JSON.parse(line); } catch {}
    if (item?.type === 'ravix.activity' && active) showWorking('Agent is using project tools…');
    if (item?.type === 'ravix.delta' || item?.type === 'ravix.agent' || item?.type === 'item.completed' || (item?.event === 'step_update' && item?.step_update?.step_type === 'agent_response')) hideWorking();
    if (item?.type === 'ravix.turn' || (item?.type === 'ravix.state' && item?.state !== 'running')) hideWorking();
    previousEvent(line);
    if (follow && (item?.type === 'ravix.delta' || item?.type === 'ravix.agent' || item?.event === 'step_update')) feed.scrollTop = feed.scrollHeight;
  };
  const oldSend = $('send').onclick;
  $('send').onclick = async e => { if (!pid || active || $('send').disabled) return; showWorking(); if (oldSend) await oldSend(e); if (!active) hideWorking(); };
  const oldStop = $('stop').onclick; $('stop').onclick = async e => { if (oldStop) await oldStop(e); hideWorking(); };
  const oldProviderChange = $('provider').onchange; $('provider').onchange = e => { hideWorking(); if (oldProviderChange) oldProviderChange(e); };
  window.addEventListener('message', e => { if (e.origin === location.origin && e.source === parent && e.data?.type === 'ravix-project') hideWorking(); });

  let cachedCodex = [], cachedAntigravity = [], agyLoading = false;
  try { cachedCodex = JSON.parse(localStorage.getItem('ravix.chat.codex.models') || '[]'); cachedAntigravity = JSON.parse(localStorage.getItem('ravix.chat.antigravity.models') || '[]'); } catch {}
  efforts = function () {
    const provider = $('provider').value, model = $('model').value;
    const entry = (provider === 'codex' ? (status?.models?.length ? status.models : cachedCodex) : cachedAntigravity).find(x => x.id === model);
    const levels = provider === 'codex' ? (entry?.efforts || ['low','medium','high','xhigh','max']).map(x => typeof x === 'string' ? x : x.effort) : provider === 'antigravity' ? ['low','medium','high','xhigh','max'] : [];
    $('effort').replaceChildren(new Option('Provider default',''), ...levels.filter(Boolean).map(x => new Option(x[0].toUpperCase() + x.slice(1), x)));
    $('custom').hidden = model !== 'custom';
  };
  models = async function () {
    const provider = $('provider').value, old = $('model').value;
    const entries = provider === 'codex' ? (status?.models?.length ? status.models : cachedCodex) : provider === 'antigravity' ? cachedAntigravity : [];
    const first = provider === 'antigravity' ? new Option('Gemini 3.8 Flash (Low) · default','gemini-3.8-flash-low') : new Option('Provider default','');
    $('model').replaceChildren(first, ...entries.filter(x => provider !== 'antigravity' || x.id !== 'gemini-3.8-flash-low').map(x => new Option(x.name || x.id, x.id)), new Option('Custom model ID…','custom'));
    $('model').value = [...$('model').options].some(x => x.value === old) ? old : first.value;
    $('catalog').textContent = provider === 'codex' ? (entries.length ? 'Codex models ready' : 'Checking Codex models…') : provider === 'antigravity' ? (entries.length ? 'Cached models · checking live' : 'Gemini default · checking catalog…') : 'Claude provider default';
    efforts(); controls();
    if (provider === 'codex' && status?.models?.length) { cachedCodex = status.models; localStorage.setItem('ravix.chat.codex.models',JSON.stringify(cachedCodex)); }
    if (provider === 'antigravity' && !agyModels && !agyLoading) {
      agyLoading = true;
      try { const result = await api('models?provider=antigravity'); if ($('provider').value !== provider) return; if (result.models?.length) { agyModels = result; cachedAntigravity = result.models; localStorage.setItem('ravix.chat.antigravity.models',JSON.stringify(cachedAntigravity)); const selected = $('model').value; $('model').replaceChildren(first, ...cachedAntigravity.filter(x => x.id !== first.value).map(x => new Option(x.name || x.id, x.id)), new Option('Custom model ID…','custom')); $('model').value = [...$('model').options].some(x => x.value === selected) ? selected : first.value; $('catalog').textContent = 'Antigravity models ready'; efforts(); } else $('catalog').textContent = result.status || 'Catalog unavailable'; }
      catch (error) { $('catalog').textContent = 'Catalog unavailable: ' + error.message; }
      finally { agyLoading = false; }
    }
  };
  models();
  let _statusPollInterval = setInterval(async () => {
    if (!status?.providers?.some(x => x.status === 'checking')) { clearInterval(_statusPollInterval); return; }
    try { status = await api('status'); const selected = status.providers.find(x => x.id === $('provider').value); $('state').textContent = selected?.status || 'Unknown'; models(); controls(); } catch {}
  }, 1800);
})();
