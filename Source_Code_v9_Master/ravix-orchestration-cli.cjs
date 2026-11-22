'use strict';
// Read-only orchestration diagnostics: these commands use the existing RAVIX hub.
const http = require('node:http');
const path = require('node:path');
const {spawn} = require('node:child_process');
const readline = require('node:readline');
const fs = require('node:fs');
function request(path, timeoutMs = 5000) {
  return new Promise((resolve, reject) => {
    const req = http.get({hostname:'127.0.0.1',port:17841,path,timeout:timeoutMs}, res => {
      let body=''; res.setEncoding('utf8');
      res.on('data', chunk => { body += chunk; if (body.length > 2_000_000) req.destroy(new Error('Response exceeds limit')); });
      res.on('end', () => { try { if(res.statusCode!==200) throw new Error('HTTP '+res.statusCode); resolve(JSON.parse(body)); } catch(e) { reject(e); } });
    });
    req.on('timeout', () => req.destroy(new Error('RAVIX hub request timed out')));
    req.on('error', reject);
  });
}
function discoverTools(timeoutMs=10000) {
  return new Promise((resolve,reject)=>{
    const exe=path.join(process.env.LOCALAPPDATA||'', 'Programs','RAVIX','RAVIX.exe');
    const child=spawn(exe,['--mcp-host','RAVIX CLI'],{stdio:['pipe','pipe','pipe'],windowsHide:true,shell:false});
    let done=false, errors='';
    const finish=(error,value)=>{if(done)return;done=true;clearTimeout(timer);child.stdin.destroy();child.kill();error?reject(error):resolve(value);};
    const timer=setTimeout(()=>finish(Object.assign(new Error('MCP discovery timed out'),{code:'MCP_CONNECTION_FAILED'})),timeoutMs);
    child.on('error',e=>finish(Object.assign(e,{code:'MCP_CONNECTION_FAILED'})));
    child.on('exit',code=>{if(!done)finish(Object.assign(new Error('MCP host exited '+code+(errors?': '+errors.slice(0,300):'')),{code:'MCP_CONNECTION_FAILED'}));});
    child.stderr.setEncoding('utf8');child.stderr.on('data',chunk=>{errors=(errors+chunk).slice(-1000)});
    const lines=readline.createInterface({input:child.stdout});
    lines.on('line',line=>{let m;try{m=JSON.parse(line)}catch{return}if(m.id===1){if(m.error)return finish(Object.assign(new Error(m.error.message||'MCP initialize failed'),{code:'MCP_CONNECTION_FAILED'}));child.stdin.write(JSON.stringify({jsonrpc:'2.0',method:'notifications/initialized'})+'\n');child.stdin.write(JSON.stringify({jsonrpc:'2.0',id:2,method:'tools/list',params:{}})+'\n');}else if(m.id===2){if(m.error)return finish(Object.assign(new Error(m.error.message||'MCP tools/list failed'),{code:'MCP_CONNECTION_FAILED'}));if(!Array.isArray(m.result?.tools))return finish(Object.assign(new Error('Invalid MCP tools/list response'),{code:'INVALID_OUTPUT'}));finish(null,m.result.tools);}});
    child.stdin.write(JSON.stringify({jsonrpc:'2.0',id:1,method:'initialize',params:{protocolVersion:'2024-11-05',capabilities:{},clientInfo:{name:'RAVIX CLI',version:'1.0.0'}}})+'\n');
  });
}
function verifyVideo(filename, timeoutMs=30000) {
  if (!filename || filename.startsWith('-') || filename.includes('\0')) return Promise.reject(Object.assign(new Error('Provide a video file path'),{code:'INVALID_INPUT'}));
  const file=path.resolve(filename);let st;
  try {st=fs.statSync(file);} catch(e) {return Promise.reject(Object.assign(new Error('Video file is unavailable'),{code:'INVALID_INPUT'}));}
  if(!st.isFile() || !st.size) return Promise.reject(Object.assign(new Error('Video path must be a nonempty file'),{code:'INVALID_INPUT'}));
  return new Promise((resolve,reject)=>{
    const child=spawn('ffprobe',['-v','error','-show_format','-show_streams','-of','json',file],{shell:false,windowsHide:true});
    let stdout='',stderr='',done=false;const finish=(e,v)=>{if(done)return;done=true;clearTimeout(timer);if(e){child.kill();reject(e)}else resolve(v)};
    const timer=setTimeout(()=>finish(Object.assign(new Error('ffprobe timed out'),{code:'TOOL_TIMEOUT'})),timeoutMs);
    child.on('error',e=>finish(Object.assign(new Error('ffprobe unavailable: '+e.message),{code:'TOOL_NOT_FOUND'})));
    child.stdout.setEncoding('utf8');child.stdout.on('data',x=>{stdout+=x;if(stdout.length>2000000)finish(Object.assign(new Error('ffprobe output too large'),{code:'INVALID_OUTPUT'}))});
    child.stderr.setEncoding('utf8');child.stderr.on('data',x=>{stderr=(stderr+x).slice(-4000)});
    child.on('close',code=>{if(done)return;if(code!==0)return finish(Object.assign(new Error('ffprobe failed: '+stderr.trim()),{code:'INVALID_OUTPUT'}));try{const info=JSON.parse(stdout);const streams=Array.isArray(info.streams)?info.streams:[];const video=streams.filter(x=>x.codec_type==='video');const audio=streams.filter(x=>x.codec_type==='audio');const duration=Number(info.format?.duration);if(!video.length||!Number.isFinite(duration)||duration<=0 || !String(info.format?.format_name||'').split(',').includes('mp4'))throw Error('Expected an MP4 with a video stream and valid duration');finish(null,{ok:true,path:file,bytes:st.size,format:info.format?.format_name||null,duration_seconds:duration,video:video.map(x=>({codec:x.codec_name,width:x.width,height:x.height})),audio:audio.map(x=>({codec:x.codec_name,channels:x.channels}))});}catch(e){finish(Object.assign(new Error(e.message),{code:'INVALID_OUTPUT'}))}});
  });
}
function reportedProviders(value) {
  return (Array.isArray(value?.providers)?value.providers:[]).map(p=>p.id==='antigravity' && p.status==='signed_in'
    ? {...p,status:'unverified',live:false,detail:'Installed; authentication has not been independently verified'} : p);
}
async function execute(args, get=request, listTools=discoverTools) {
  const parts=args.filter(v=>v!=='--json');
  if (parts[0]==='doctor' && parts.length===1) {
    const checks=await Promise.allSettled([get('/status'),get('/agent-chat/status')]);
    const hub=checks[0].status==='fulfilled'?checks[0].value:null;
    const agents=checks[1].status==='fulfilled'?checks[1].value:null;
    return {ok:!!hub && hub.ready===true && !!agents, statusSource:'hub_reported', hub:hub ? {ready:hub.ready===true,version:hub.hubVersion||null,extensionConnected:hub.extensionConnected===true} : null, providers:reportedProviders(agents), errors:checks.filter(x=>x.status==='rejected').map(x=>({code:'PROVIDER_UNAVAILABLE',message:x.reason.message}))};
  }
  if (parts[0]==='agents' && ['list','status'].includes(parts[1]) && parts.length===2) {
    const result=await get('/agent-chat/status');
    return {ok:true,providers:reportedProviders(result)};
  }
  if(parts[0]==='video' && parts[1]==='verify' && parts.length===3) return verifyVideo(parts[2]);
  if(parts[0]==='tools' && ['list','inspect'].includes(parts[1])) {
    if ((parts[1]==='list' && parts.length!==2) || (parts[1]==='inspect' && (parts.length!==3 || !/^[A-Za-z0-9_.-]{1,128}$/.test(parts[2])))) throw Object.assign(new Error('Use tools list or tools inspect TOOL_ID'),{code:'INVALID_INPUT'});
    const tools=await listTools();
    if(parts[1]==='list') return {ok:true,source:'ravix_mcp',tools};
    const tool=tools.find(t=>t.name===parts[2]);
    if(!tool) throw Object.assign(new Error('Tool not found: '+parts[2]),{code:'TOOL_NOT_FOUND'});
    return {ok:true,source:'ravix_mcp',tool};
  }
  if(parts[0]==='job' && parts[1]==='status' && parts.length===3) {
    if(!/^[a-zA-Z0-9_-]{1,100}$/.test(parts[2])) throw Object.assign(new Error('Invalid job identifier'),{code:'INVALID_INPUT'});
    return await get('/job_status?run_id='+encodeURIComponent(parts[2]));
  }
  throw Object.assign(new Error('Supported: doctor; agents list|status; job status RUN_ID'),{code:'INVALID_INPUT'});
}
module.exports={execute,request,discoverTools,verifyVideo};
