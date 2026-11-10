(function(){
var m=__MANIFEST__;
try {
 var seq=app.project.activeSequence;
 if(!seq)return JSON.stringify({ok:false,error:'NO_ACTIVE_SEQUENCE'});
 if(app.project.name!==m.project || seq.name!==m.sequence)return JSON.stringify({ok:false,error:'PROJECT_OR_SEQUENCE_MISMATCH'});
 if(m.action==='apply' && String(seq.sequenceID)!==String(m.sequenceId))return JSON.stringify({ok:false,error:'PLANNED_SEQUENCE_CHANGED'});
 var settings=seq.getSettings(),fps=254016000000/parseFloat(settings.videoFrameRate.ticks);
 if(Math.abs(fps-m.fps)>0.00001)return JSON.stringify({ok:false,error:'FPS_MISMATCH'});
 if(settings.videoFrameWidth!==m.width || settings.videoFrameHeight!==m.height)return JSON.stringify({ok:false,error:'FRAME_SIZE_MISMATCH'});
 var vt=m.videoTrack,at=m.audioTrack;
 if(vt<0||vt>=seq.videoTracks.numTracks||at<0||at>=seq.audioTracks.numTracks)return JSON.stringify({ok:false,error:'TARGET_TRACK_MISSING'});
 if(seq.videoTracks[vt].clips.numItems||seq.audioTracks[at].clips.numItems)return JSON.stringify({ok:false,error:'TARGET_TRACK_OCCUPIED'});
 for(var ai=0;ai<(m.audioStems||[]).length;ai++){if(at+1+ai>=seq.audioTracks.numTracks)return JSON.stringify({ok:false,error:'ADDITIONAL_AUDIO_TRACK_REQUIRED'});if(seq.audioTracks[at+1+ai].clips.numItems)return JSON.stringify({ok:false,error:'SOUNDTRACK_TRACK_OCCUPIED'});if(!(new File(m.audioStems[ai])).exists)return JSON.stringify({ok:false,error:'SOUNDTRACK_MISSING'});}
 for(var k=0;k<m.clips.length;k++)if(!(new File(m.clips[k].path)).exists)return JSON.stringify({ok:false,error:'CLIP_FILE_MISSING'});
 if(!(new File(m.audio)).exists)return JSON.stringify({ok:false,error:'AUDIO_MISSING'});
 if(m.action==='plan')return JSON.stringify({ok:true,sequenceId:seq.sequenceID,clips:m.clips.length,videoTrack:vt,audioTrack:at,fps:fps});
 function find(folder,path){for(var i=0;i<folder.children.numItems;i++){var item=folder.children[i];if(item.type===ProjectItemType.BIN){var child=find(item,path);if(child)return child;}else{try{if(item.getMediaPath().replace(/\\/g,'/').toLowerCase()===path.replace(/\\/g,'/').toLowerCase())return item;}catch(e){}}}return null;}
 var imported=[];
 for(var j=0;j<m.clips.length;j++){
  var c=m.clips[j];app.project.importFiles([c.path],true,app.project.rootItem,false);var pi=find(app.project.rootItem,c.path);if(!pi)throw Error('IMPORT_FAILED');
  var t=new Time();t.seconds=c.startFrame/fps;seq.videoTracks[vt].overwriteClip(pi,t.ticks);
  var track=seq.videoTracks[vt],placed=null;for(var z=0;z<track.clips.numItems;z++){if(Math.abs(track.clips[z].start.seconds-c.startFrame/fps)<0.5/fps)placed=track.clips[z];}
  if(!placed)throw Error('PLACEMENT_NOT_FOUND');var end=new Time();end.seconds=c.endFrame/fps;placed.end=end;
  if(c.nativeStill){var motion=PremiereGodV7.getMotionControls(placed);if(!motion||!motion.scaleProp)throw Error('NATIVE_STILL_SCALE_UNAVAILABLE');motion.scaleProp.setTimeVarying(false);motion.scaleProp.setValue(c.scale,true);if(Math.abs(motion.scaleProp.getValue()-c.scale)>0.01)throw Error('NATIVE_STILL_SCALE_FAILED');}
  if(Math.abs(placed.start.seconds-c.startFrame/fps)>0.5/fps||Math.abs(placed.end.seconds-c.endFrame/fps)>0.5/fps)throw Error('BOUNDARY_VERIFICATION_FAILED');
  imported.push({scene:c.id,start:placed.start.seconds,end:placed.end.seconds});
 }
 app.project.importFiles([m.audio],true,app.project.rootItem,false);var audio=find(app.project.rootItem,m.audio);if(!audio)throw Error('AUDIO_IMPORT_FAILED');seq.audioTracks[at].overwriteClip(audio,'0');
 if(seq.videoTracks[vt].clips.numItems!==m.clips.length||seq.audioTracks[at].clips.numItems!==1)throw Error('CLIP_COUNT_MISMATCH');
 for(var ai=0;ai<(m.audioStems||[]).length;ai++){var ap=m.audioStems[ai];app.project.importFiles([ap],true,app.project.rootItem,false);var item=find(app.project.rootItem,ap);if(!item)throw Error('SOUNDTRACK_IMPORT_FAILED');seq.audioTracks[at+1+ai].overwriteClip(item,'0');if(seq.audioTracks[at+1+ai].clips.numItems!==1)throw Error('SOUNDTRACK_PLACEMENT_FAILED');}
 var importedSources=[];for(var si=0;si<(m.supporting||[]).length;si++){var sp=m.supporting[si];if((new File(sp)).exists && !find(app.project.rootItem,sp)){app.project.importFiles([sp],true,app.project.rootItem,false);}importedSources.push({path:sp,imported:!!find(app.project.rootItem,sp)});}
 app.project.save();return JSON.stringify({ok:true,sequenceId:seq.sequenceID,placed:imported,audio:true,supporting:importedSources});
}catch(e){return JSON.stringify({ok:false,error:e.toString(),partial:true,message:'Inspect timeline before any retry.'});}
})()
