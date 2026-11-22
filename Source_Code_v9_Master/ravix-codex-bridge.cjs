'use strict';
const {spawn}=require('child_process'),readline=require('readline');
let child,seq=0,done=false;const pending=new Map(),approvals=new Map();
const emit=x=>process.stdout.write(JSON.stringify(x)+'\n');
function send(x){child.stdin.write(JSON.stringify(x)+'\n');}
function rpc(method,params){return new Promise((resolve,reject)=>{const id=++seq;pending.set(id,{resolve,reject});send({id,method,params});});}
function finish(code){if(done)return;done=true;child?.kill();process.exitCode=code;process.stdin.destroy();}
async function start(x){
 child=spawn(x.exe,['app-server'],{cwd:x.cwd,windowsHide:true,stdio:['pipe','pipe','pipe']});
 child.on('error',e=>{emit({type:'error',message:e.message});finish(1)});
 child.stderr.on('data',b=>emit({type:'ravix.diagnostic',text:b.toString().slice(0,3000)}));
 child.on('exit',code=>{if(!done){emit({type:'error',message:'Codex server exited: '+code});finish(1)}});
 readline.createInterface({input:child.stdout}).on('line',line=>{let m;try{m=JSON.parse(line)}catch{return;}
 if(m.id!==undefined&&!m.method){const p=pending.get(m.id);if(p){pending.delete(m.id);m.error?p.reject(Error(m.error.message)):p.resolve(m.result)}return;}
 if(m.id!==undefined&&m.method){const p=m.params||{},tool=(p.message||'').match(/run tool "([^"]+)"/);const permitted=new Set(['flow_status','flow_guide','flow_hud_state','flow_agent_status','flow_get_job']);if(m.method==='mcpServer/elicitation/request'&&p.serverName==='flow_connector_agent'&&p._meta?.codex_approval_kind==='mcp_tool_call'&&p.mode==='form'&&tool&&permitted.has(tool[1])&&Object.keys(p.requestedSchema?.properties||{}).length===0){send({id:m.id,result:{action:'accept',content:{}}});emit({type:'ravix.activity',message:'Authorized RAVIX connection/status check: '+tool[1]});return;}approvals.set(String(m.id),m);emit({type:'ravix.approval',id:String(m.id),method:m.method,params:m.params});return;}
 const p=m.params||{};
 if(m.method==='item/agentMessage/delta')emit({type:'ravix.delta',item_id:p.itemId,text:p.delta});
 else if(m.method==='item/completed'){const item=p.item||{};if(item.type==='agentMessage')emit({type:'item.completed',item:{type:'agent_message',id:item.id,text:item.text}});else emit({type:'ravix.activity',item});}
 else if(m.method==='turn/completed'){if(p.turn?.error?.message)emit({type:'error',message:p.turn.error.message});emit({type:'ravix.turn',turn:p.turn});finish(p.turn?.status==='completed'?0:1);}
 else if(m.method==='error')emit({type:'error',message:p.error?.message||JSON.stringify(p)});
 else if(m.method==='serverRequest/resolved')emit({type:'ravix.approval_resolved',id:String(p.requestId)});
 });
 await rpc('initialize',{clientInfo:{name:'ravix_video_creator',version:'1.0.0'},capabilities:{experimentalApi:true}});send({method:'initialized',params:{}});
 const params={cwd:x.cwd,approvalPolicy:'on-request',approvalsReviewer:'user',sandbox:'workspace-write',...(x.model?{model:x.model}:{})};
 const t=await rpc(x.resume?'thread/resume':'thread/start',x.resume?{...params,threadId:x.resume,excludeTurns:true}:params);
 emit({type:'thread.started',thread_id:t.thread.id});await rpc('turn/start',{threadId:t.thread.id,input:[{type:'text',text:x.prompt}],...(x.effort?{effort:x.effort}:{})});
}
readline.createInterface({input:process.stdin}).on('line',line=>{let x;try{x=JSON.parse(line)}catch{return;}
 if(x.type==='start'&&!child)start(x).catch(e=>{emit({type:'error',message:e.message});finish(1)});
 else if(x.type==='approval'){const m=approvals.get(String(x.id));if(!m)return;send({id:m.id,result:x.result});approvals.delete(String(x.id));emit({type:'ravix.approval_resolved',id:String(x.id)});}
}).on('close',()=>finish(0));
