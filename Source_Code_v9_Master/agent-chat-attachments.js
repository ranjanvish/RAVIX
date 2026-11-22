// RAVIX chat attachments: files stream to project storage; local paths remain linked.
(() => {
  const style = document.createElement('style');
  style.textContent = '#chat-files{display:flex;flex-wrap:wrap;gap:5px;max-height:90px;overflow:auto}#chat-files:empty,#upload-progress:empty{display:none}.file-chip{font-size:11px;border:1px solid #d0ded5;border-radius:12px;padding:4px 7px;background:#edf4ef;max-width:100%;overflow:hidden;text-overflow:ellipsis}.file-chip button{border:0;background:transparent;padding:0 0 0 6px}#upload-progress{font-size:11px;color:#24664a}#chat-path-row{display:flex;gap:5px;margin:5px 0}#chat-path-row[hidden]{display:none}#chat-path-row input{flex:1;min-width:0;margin:0}.drop-active footer{outline:3px dashed #397c59}';
  document.head.append(style);
  const footer = document.querySelector('footer'), row = footer.querySelector('.row');
  const fileList = document.createElement('div'); fileList.id = 'chat-files'; fileList.setAttribute('aria-label', 'Attached files');
  const progress = document.createElement('div'); progress.id = 'upload-progress'; progress.setAttribute('role', 'status');
  const pathRow = document.createElement('div'); pathRow.id = 'chat-path-row'; pathRow.hidden = true;
  const pathInput = document.createElement('input'); pathInput.placeholder = 'C:\\path\\to\\file'; pathInput.setAttribute('aria-label','Local file path');
  const addPath = document.createElement('button'); addPath.textContent = 'Add path'; pathRow.append(pathInput, addPath);
  const picker = document.createElement('input'); picker.type = 'file'; picker.multiple = true; picker.hidden = true;
  const attach = document.createElement('button'); attach.type = 'button'; attach.textContent = '＋ Files'; attach.title = 'Attach image, video or document';
  const pathToggle = document.createElement('button'); pathToggle.type = 'button'; pathToggle.textContent = '⌁ Path'; pathToggle.title = 'Paste a local file path';
  const clear = document.createElement('button'); clear.type = 'button'; clear.textContent = '🗑'; clear.title = 'Clear this project and agent chat'; clear.setAttribute('aria-label','Clear chat');
  const activity = document.createElement('button'); activity.type = 'button'; activity.textContent = '⋯'; activity.title = 'Show agent activity'; activity.setAttribute('aria-label','Show agent activity');
  document.querySelector('.toolbar').append(activity, clear);
  footer.insertBefore(fileList, $('prompt')); footer.insertBefore(progress, $('prompt')); footer.insertBefore(pathRow, $('prompt')); footer.append(picker);
  row.insertBefore(pathToggle, $('stop')); row.insertBefore(attach, pathToggle);
  let files = [], uploading = false;
  let showActivity = false;
  activity.onclick = () => { showActivity = !showActivity; activity.title = showActivity ? 'Hide agent activity' : 'Show agent activity'; activity.setAttribute('aria-label', activity.title); activity.setAttribute('aria-pressed', String(showActivity)); };
  clear.onclick = async () => {
    if (!pid) { progress.textContent = 'पहले saved project चुनें'; return; }
    if (active) { progress.textContent = 'Active turn को Stop करें या पूरा होने दें'; return; }
    if (!confirm('इस project के ' + $('provider').selectedOptions[0].text + ' chat messages और session साफ़ करें?')) return;
    try { await api('clear', { project_id: pid, provider: $('provider').value }); epoch++; cursor = 0; run = ''; pending = null; active = false; chunks.clear(); currentAgentMessage = null; currentToolDetails = null; $('messages').replaceChildren(); files = []; render(); progress.textContent = ''; $('prompt').value = ''; controls(); $('state').textContent = 'New chat ready'; }
    catch (e) { progress.textContent = e.message; }
  };
  const originalEvent = event;
  event = function (line) {
    let entry; try { entry = JSON.parse(line); } catch { originalEvent(line); return; }
    if (entry.type === 'ravix.user') {
      currentAgentMessage = null; currentToolDetails = null;
      const bubble = msg(entry.text || '', 'user');
      for (const path of entry.attachments || []) { const tag = document.createElement('div'); tag.className = 'chat-sent-file'; tag.textContent = '📎 ' + String(path).split(/[\\/]/).pop(); tag.title = path; bubble.append(tag); }
      return;
    }
    if (entry.type === 'ravix.state' || entry.event === 'init') return;
    if (entry.event === 'step_update' && entry.step_update?.step_type === 'tool' && !showActivity) return;
    const normal = ['ravix.delta', 'ravix.agent', 'ravix.approval', 'ravix.approval_resolved', 'item.completed', 'assistant', 'error', 'turn.failed'];
    if (normal.includes(entry.type) || (entry.event === 'step_update' && entry.step_update?.step_type === 'agent_response') || (entry.event === 'result' && (entry.result?.error || entry.result?.finished_reason === 'print_timeout'))) { originalEvent(line); return; }
    if (showActivity) originalEvent(line);
  };
  style.textContent += '.chat-sent-file{font-size:11px;color:#24664a;margin-top:5px;overflow-wrap:anywhere}';
  const previousControls = controls;
  controls = function () { previousControls(); if (uploading) $('send').disabled = true; };
  function render() { fileList.replaceChildren(); files.forEach((a, i) => {
    const chip = document.createElement('span'); chip.className = 'file-chip'; chip.title = a.path;
    chip.append(document.createTextNode(a.name + ' '));
    const remove = document.createElement('button'); remove.textContent = '×'; remove.title = 'Remove attachment';
    remove.onclick = () => { files.splice(i, 1); render(); }; chip.append(remove); fileList.append(chip);
  }); }
  function localPath(value) {
    const path = value.trim().replace(/^["']|["']$/g, '');
    if (!/^[A-Za-z]:[\\/]|^\\\\/.test(path)) throw Error('Absolute Windows file path paste करें');
    if (files.length >= 20) throw Error('एक message में अधिकतम 20 files');
    if (!files.some(x => x.path.toLowerCase() === path.toLowerCase())) files.push({ name: path.split(/[\\/]/).pop(), path });
    render();
  }
  function upload(file) { return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest(); xhr.open('POST', '/agent-chat/upload?project_id=' + encodeURIComponent(pid) + '&name=' + encodeURIComponent(file.name));
    xhr.setRequestHeader('X-Ravix-Chat', '1');
    xhr.timeout = 120000;
    xhr.upload.onprogress = e => { progress.textContent = e.lengthComputable ? 'Uploading ' + file.name + ': ' + e.loaded.toLocaleString() + ' / ' + e.total.toLocaleString() + ' bytes' : 'Uploading ' + file.name + ': ' + e.loaded.toLocaleString() + ' bytes'; };
    xhr.onload = () => { let data; try { data = JSON.parse(xhr.responseText); } catch {} if (xhr.status >= 200 && xhr.status < 300 && data?.path) resolve(data); else reject(Error(data?.error || 'Upload failed: ' + xhr.status)); };
    xhr.onerror = () => reject(Error('Upload connection failed'));
    xhr.ontimeout = () => reject(Error('Upload timed out after 2 minutes'));
    xhr.send(file);
  }); }
  async function addFiles(input) {
    if (!pid) { progress.textContent = 'पहले saved project चुनें'; return; }
    const incoming = Array.from(input || []);
    if (files.length + incoming.length > 20) { progress.textContent = 'एक message में अधिकतम 20 files'; return; }
    uploading = true; controls();
    try { for (const file of incoming) { const result = await upload(file); files.push({ name: result.name, path: result.path }); render(); } progress.textContent = incoming.length + ' file(s) attached'; }
    catch (e) { progress.textContent = e.message; }
    finally { uploading = false; controls(); }
  }
  attach.onclick = () => picker.click(); picker.onchange = e => { addFiles(e.target.files); picker.value = ''; };
  pathToggle.onclick = () => { pathRow.hidden = !pathRow.hidden; if (!pathRow.hidden) pathInput.focus(); };
  addPath.onclick = () => { try { localPath(pathInput.value); pathInput.value = ''; pathRow.hidden = true; progress.textContent = 'Local path attached'; } catch (e) { progress.textContent = e.message; } };
  for (const type of ['dragenter', 'dragover']) document.addEventListener(type, e => { if (e.dataTransfer?.types.includes('Files')) { e.preventDefault(); document.body.classList.add('drop-active'); } });
  for (const type of ['dragleave', 'drop']) document.addEventListener(type, e => { if (type === 'drop' && e.dataTransfer?.files?.length) { e.preventDefault(); addFiles(e.dataTransfer.files); } document.body.classList.remove('drop-active'); });
  let attachmentProject = pid;
  window.addEventListener('message', e => { if (e.origin !== location.origin || e.source !== parent || e.data?.type !== 'ravix-project') return; if (pid !== attachmentProject) { attachmentProject = pid; files = []; render(); progress.textContent = ''; } });
  $('send').onclick = async () => {
    let message = $('prompt').value.trim(); if (active || uploading || !pid) return;
    const candidate = message.replace(/^["']|["']$/g, '');
    if ((/^[A-Za-z]:[\\/]|^\\\\/.test(candidate)) && !message.includes('\n')) {
      try { localPath(candidate); message = 'Please inspect the attached file.'; } catch (e) { progress.textContent = e.message; return; }
    }
    if (!message && !files.length) return;
    const provider = $('provider').value, model = $('model').value === 'custom' ? $('custom').value.trim() : $('model').value;
    const payload = { project_id: pid, provider, model, effort: $('effort').value, message, attachments: files.map(x => x.path) };
    const signature = JSON.stringify(payload);
    if (!pending || pending.signature !== signature) pending = { signature, data: { ...payload, request_id: crypto.randomUUID() } };
    active = true; controls(); $('state').textContent = 'Sending…';
    try { const result = await api('send', pending.data); run = result.run; $('state').textContent = 'Agent started · waiting for response…'; pending = null; $('prompt').value = ''; files = []; render(); progress.textContent = ''; pathInput.value = ''; pathRow.hidden = true; picker.value = ''; await poll(); }
    catch (e) { $('state').textContent = e.message + ' · Retry keeps the same request receipt'; active = false; controls(); }
  };
})();
