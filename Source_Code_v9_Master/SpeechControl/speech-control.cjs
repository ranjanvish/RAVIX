'use strict';
const fs = require('node:fs');
const path = require('node:path');
const { spawn } = require('node:child_process');
const base = 'http://127.0.0.1:17842';
const server = path.join(__dirname, '..', 'Google-Speech-Generation', 'RAVIX-Speech-Assistant', 'bridge', 'server.py');
async function request(route, body) {
  const response = await fetch(base + route, body ? {method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)} : {});
  const value = await response.json();
  if (!response.ok) throw Error(value.error || ('HTTP '+response.status));
  return value;
}
async function ensure() {
  try { let x=await request('/status'); if(x.ok) return; } catch {}
  if(!fs.existsSync(server)) throw Error('Speech bridge is not installed: '+server);
  const process = spawn('pythonw.exe', [server], {windowsHide:true, detached:true, stdio:'ignore'});
  process.on('error',()=>{}); process.unref();
  for(let i=0;i<30;i++){ await new Promise(r=>setTimeout(r,200)); try { let x=await request('/status'); if(x.ok) return; } catch {} }
  throw Error('Speech bridge did not start; confirm Python is installed and port 17842 is free.');
}
async function main(args) {
  const command=args[0] || 'help';
  if(command==='help'||command==='--help') {console.log('RAVIX Speech\n  speech status\n  speech job <id>\n  speech enqueue <action> [payload.json]\n  speech generate <screenplay.json>\nActions: scan, setup_screenplay, run, get_audio, download, generate_screenplay. Review job state before retrying.');return;}
  await ensure(); let result;
  if(command==='status') result=await request('/status');
  else if(command==='job') {if(!/^[a-f0-9]{32}$/.test(args[1]||'')) throw Error('Expected a 32-character job ID'); result=await request('/job/'+args[1]);}
  else if(command==='enqueue'||command==='generate') {
    const action=command==='generate'?'generate_screenplay':args[1];
    if(!['scan','setup_screenplay','run','get_audio','download','generate_screenplay'].includes(action)) throw Error('Unsupported speech action');
    const file=command==='generate'?args[1]:args[2];
    if(command==='generate'&&!file) throw Error('Supply a screenplay JSON file');
    const payload=file?JSON.parse(fs.readFileSync(path.resolve(file),'utf8').replace(/^\uFEFF/,'')):{};
    if(!payload || typeof payload!=='object' || Array.isArray(payload)) throw Error('Payload must be a JSON object');
    result=await request('/enqueue',{action,payload});
  } else throw Error('Use speech --help');
  console.log(JSON.stringify(result)); if(!result.ok) process.exitCode=1;
}
module.exports={main};
