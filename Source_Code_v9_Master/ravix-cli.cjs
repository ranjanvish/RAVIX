'use strict';
const fs = require('node:fs');
const path = require('node:path');

const installedHere = fs.existsSync(path.join(__dirname, 'RAVIX.exe'));
const data = process.env.RAVIX_DATA_DIR || (installedHere ? path.join(__dirname, 'Data') :
  path.join(process.env.LOCALAPPDATA, 'Programs', 'RAVIX', 'Data'));
const emit = value => process.stdout.write(JSON.stringify(value) + '\n');

function fileFor(kind, id) {
  if (!['draft', 'project', 'job'].includes(kind)) throw Error('Choose draft, project, or job.');
  if (kind === 'draft' && !id) return path.join(data, 'creator-current.json');
  if (!/^[a-f0-9]{32}$/.test(id || '')) throw Error('Supply a 32-character lowercase RAVIX ID.');
  if (kind === 'project') return path.join(data, 'workflows', id, 'revision.txt');
  if (kind === 'job') return path.join(data, 'workflow-jobs', id + '.result.json');
  throw Error('Choose draft, project, or job.');
}

// Watch the parent so the subscription survives atomic file replacement.
// An initial read catches updates committed before the subscription started.
function watch(kind, id) {
  const file = fileFor(kind, id);
  const directory = path.dirname(file);
  const name = path.basename(file).toLowerCase();
  let previous, watcher, recovery, retry, closed = false;
  function close() {
    closed = true;
    watcher?.close();
    clearInterval(recovery);
    clearTimeout(retry);
    process.removeListener('SIGINT', close);
  }
  function read() {
    if (closed) return;
    try {
      const raw = fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '').trim();
      if (raw === previous) return;
      if (kind === 'project' && !/^\d+$/.test(raw)) throw Error('Incomplete revision');
      const value = JSON.parse(raw);
      previous = raw;
      emit({kind, id, value});
      if (kind === 'job') {
        process.exitCode = value.ok === false ? 1 : 0;
        close();
      }
    } catch (error) {
      if (error.code === 'ENOENT') return;
      if (!retry) retry = setTimeout(() => { retry = null; read(); }, 100);
      if (!(error instanceof SyntaxError)) process.stderr.write(error.message + '\n');
    }
  }
  function subscribe() {
    if (!watcher) {
      watcher = fs.watch(directory, (event, changed) => {
        if (!changed || changed.toLowerCase() === name) read();
      });
      watcher.on('error', error => {
        process.stderr.write(error.message + '\n');
        watcher.close(); watcher = null;
      });
    }
    read();
  }
  if (kind === 'job' && !fs.existsSync(file) &&
      !fs.existsSync(path.join(directory, id + '.owner'))) throw Error('Unknown job ID.');
  recovery = setInterval(() => {
    try { subscribe(); } catch (error) { process.stderr.write(error.message + '\n'); }
  }, 5000);
  process.on('SIGINT', close);
  try { subscribe(); } catch (error) { close(); throw error; }
}

async function main(args) {
  // JSON is a global output option, not a positional command argument.
  if (['run', 'watch', 'reference'].includes(args[0])) args = args.filter(arg => arg !== '--json');
  if (args[0] === 'doctor' || args[0] === 'agents' || args[0] === 'job' || args[0] === 'tools' || args[0] === 'video') {
    const result = await require('./ravix-orchestration-cli.cjs').execute(args);
    emit(result); if (result.ok === false) process.exitCode = 1; return;
  }
  if (args[0] === 'reference') {
    const action = args[1] || 'current';
    if (!['current','list','status','create','analyze','observe','skill','brief'].includes(action)) throw Error('Use reference current|list|status|create|analyze|observe|skill|brief');
    const request = {action:'reference_'+action,request_id:require('node:crypto').randomUUID()};
    if (action==='create') {
      if (!args[2]) throw Error('Supply the reference media path.');
      const mediaPath = path.resolve(args[2]);
      if (!fs.statSync(mediaPath).isFile()) throw Error('Reference media path must be a file.');
      request.data={path:mediaPath};
    }
    else if (!['current','list'].includes(action)) { if(!args[2])throw Error('Supply the reference study ID'); request.run_id=args[2]; }
    if(action==='observe') {
      if (!args[3]) throw Error('Supply the observations JSON file.');
      request.data=JSON.parse(fs.readFileSync(args[3],'utf8').replace(/^\uFEFF/,''));
    }
    if(action==='brief')request.data={intent:args[3]||'skill'};
    const response=await fetch('http://127.0.0.1:17841/workflow',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(request),signal:AbortSignal.timeout(30000)});
    if(!response.ok)throw Error('RAVIX HTTP '+response.status);
    const receipt=await response.json();emit(receipt);
    if(receipt.ok===false)process.exitCode=1;else if(receipt.job_id)watch('job',receipt.job_id);
    return;
  }
  if (args[0] === 'silence') { const p=require('node:child_process').spawnSync('python.exe',['-X','utf8',require('node:path').join(__dirname,'AutoEditor','control.py'),...args.slice(1)],{stdio:'inherit',windowsHide:true}); if(p.error)throw p.error;process.exitCode=p.status===null?1:p.status;return; }
  if (args[0] === 'bitrate') { const p=require('node:child_process').spawnSync('python.exe',['-X','utf8',require('node:path').join(__dirname,'VideoBitrate','control.py'),...args.slice(1)],{stdio:'inherit',windowsHide:true}); if(p.error)throw p.error;process.exitCode=p.status===null?1:p.status;return; }
  if (args[0] === 'metadata') { const p=require('node:child_process').spawnSync('python.exe',['-X','utf8',require('node:path').join(__dirname,'MetadataCleaner','control.py'),...args.slice(1)],{stdio:'inherit',windowsHide:true}); if(p.error)throw p.error;process.exitCode=p.status===null?1:p.status;return; }
  if (args[0] === 'speech') return require('./SpeechControl/speech-control.cjs').main(args.slice(1));
  if (args[0] === 'flow') return require('./FlowControl/flow-control.cjs').main(args.slice(1));
  if (args[0] === 'watch') return watch(args[1], args[2]);
  if (args[0] === 'run' && args.length === 2) {
    const request = JSON.parse(fs.readFileSync(args[1], 'utf8').replace(/^\uFEFF/, ''));
    const response = await fetch('http://127.0.0.1:17841/workflow', {
      method: 'POST', headers: {'Content-Type':'application/json'}, body: JSON.stringify(request), signal: AbortSignal.timeout(30000)
    });
    if (!response.ok) throw Error('RAVIX HTTP ' + response.status);
    const receipt = await response.json();
    emit(receipt);
    if (receipt.ok === false) process.exitCode = 1;
    else if (receipt.job_id && ['queued','running'].includes(receipt.status)) watch('job', receipt.job_id);
    return;
  }
  if (args.length && !['--help','-h'].includes(args[0])) throw Error('Use --help for available commands.');
  console.log('RAVIX CLI\n  doctor --json\n  agents list|status --json\n  job status <run_id> --json\n  video verify <path> --json\n  tools list|inspect <tool_id> --json\n  reference current|list\n  reference create <media-path>\n  reference status|analyze|skill <study-id>\n  reference observe <study-id> <observations.json>\n  reference brief <study-id> skill|recreate|motion\n  flow --help          (Google Flow categories and live controls)\n  speech --help        (Google Speech Generation bridge)\n  watch draft\n  watch project <run_id>  (saved revision)\n  watch job <job_id>      (final result)\n  run <request.json>      (submit once, print receipt and result)\nCtrl+C stops watching.');
}
main(process.argv.slice(2)).catch(error => { if (process.argv.includes('--json')) emit({ok:false,error:{code:error.code||'TOOL_EXECUTION_FAILED',message:error.message}}); else console.error(error.message); process.exitCode = 1; });
