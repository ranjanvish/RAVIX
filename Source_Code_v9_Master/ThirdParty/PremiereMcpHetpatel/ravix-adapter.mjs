import { PremiereProBridge } from './dist/bridge/index.js';
import { PremiereProTools } from './dist/tools/index.js';
import readline from 'node:readline';
class RavixBridge extends PremiereProBridge {
  async ensureHost(){const response=await fetch('http://127.0.0.1:17841/premiere_self_test');const data=await response.json();return data.ok?{ready:true,success:true,status:'connected'}:{ready:false,success:false,status:'offline',error:'RAVIX Studio panel unavailable'};}
  async executeScript(script,timeoutMs,callerAuthored=false){
    if(timeoutMs && timeoutMs>55000) throw new Error('Requested timeout exceeds the RAVIX bridge limit; action not sent');
    const full=this.buildExecutableScript(script,callerAuthored);
    const response=await fetch('http://127.0.0.1:17841/premiere_live_command',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({command:'hetpatel-adapter',script:'eval('+JSON.stringify(full)+')'})});
    if(!response.ok)throw new Error('RAVIX hub HTTP '+response.status);
    const envelope=await response.json();
    if(!envelope.ok)throw new Error(envelope.error || envelope.status || 'RAVIX bridge error');
    if(envelope.result===undefined)throw new Error('RAVIX bridge returned no result');
    return envelope.result;
  }
}
const bridge=new RavixBridge();
const tools=new PremiereProTools(bridge);
const blocked=new Set(['execute_extendscript','evaluate_expression','clone_sequence','duplicate_sequence','save_project_as','multiple_undo','undo','redo','set_clip_volume','add_transition_to_clip','batch_add_transitions']);
async function run(req){
 if(req.action==='catalog')return {ok:true,tools:tools.getAvailableTools().map(t=>({name:t.name,description:t.description})),blocked:[...blocked]};
 if(req.action!=='call'||typeof req.name!=='string'||!req.args||typeof req.args!=='object'||Array.isArray(req.args))return {ok:false,error:'Invalid request'};
 if(blocked.has(req.name)||req.name==='invoke_tool')return {ok:false,error:'Command unavailable through RAVIX adapter'};
 if(req.name==='add_transition'){
  const {clipId1,clipId2,transitionName,duration}=req.args;
  if(typeof clipId1!=='string'||typeof clipId2!=='string'||typeof transitionName!=='string'||!Number.isFinite(duration)||duration<=0||duration>60)return {ok:false,error:'Two clip IDs, transition name and duration are required'};
  const script=`var s=app.project&&app.project.activeSequence;if(!s)return JSON.stringify({ok:false,error:'NO_ACTIVE_SEQUENCE'});var a=${JSON.stringify(clipId1)},b=${JSON.stringify(clipId2)},found=null;for(var t=0;t<s.videoTracks.numTracks;t++){var c=s.videoTracks[t].clips;for(var i=0;i<c.numItems-1;i++){if(String(c[i].nodeId)===a&&String(c[i+1].nodeId)===b){if(found)return JSON.stringify({ok:false,error:'AMBIGUOUS_CLIPS'});found={track:t,index:i,left:c[i],right:c[i+1]};}}}if(!found)return JSON.stringify({ok:false,error:'ADJACENT_VIDEO_CLIPS_NOT_FOUND'});var frame=Number(s.timebase)/254016000000;if(Math.abs(Number(found.left.end.seconds)-Number(found.right.start.seconds))>frame/2)return JSON.stringify({ok:false,error:'CLIPS_NOT_AT_SAME_CUT'});return RavixUpstreamPremiere.invoke('applyTransition',['video',found.track,found.index,${JSON.stringify(transitionName)},${JSON.stringify(duration)},'end']);`;
  try{const result=await bridge.executeScript(script);return {ok:!!result?.ok,result:{success:!!result?.ok,source:'RAVIX verified transition route',details:result}};}catch(e){return {ok:false,error:String(e)}}
 }
 const numericControls={set_clip_scale:['value','amount','scale'],set_clip_rotation:['value','amount','rotation'],set_clip_opacity:['value','amount','opacity'],set_clip_pan:['value','amount'],set_anti_alias_quality:['value','amount']};
 if(numericControls[req.name] && !numericControls[req.name].some(k=>typeof req.args[k]==='number' && Number.isFinite(req.args[k])))return {ok:false,error:'A finite numeric control value is required; no edit was sent'};
 if(['set_clip_position','set_clip_anchor_point'].includes(req.name) && !(Array.isArray(req.args.value)&&req.args.value.length===2&&req.args.value.every(Number.isFinite)) && !(Number.isFinite(req.args.x)&&Number.isFinite(req.args.y)))return {ok:false,error:'Both position coordinates are required; no edit was sent'};
 const result=await tools.executeTool(req.name,req.args);
 return {ok:!(result && (result.success===false || result.ok===false)),result};
}
for await (const line of readline.createInterface({input:process.stdin,crlfDelay:Infinity})){try{console.log(JSON.stringify(await run(JSON.parse(line))))}catch(e){console.log(JSON.stringify({ok:false,error:String(e)}))}}
