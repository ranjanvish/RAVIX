using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace RAVIX
{
    // The only workflow entry point for rebuilding an editable Premiere timeline.
    // A manifest is the contract between the rendering agent, RAVIX, and RAVIX Studio.
    public static class RavixPremiereTimelineWorkflow
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private const double TicksPerSecond = 254016000000.0;

        private static string Str(Dictionary<string, object> d, string key, string fallback)
        {
            return d.ContainsKey(key) && d[key] != null ? Convert.ToString(d[key], CultureInfo.InvariantCulture) : fallback;
        }
        private static double Num(Dictionary<string, object> d, string key, double fallback)
        {
            return d.ContainsKey(key) && d[key] != null ? Convert.ToDouble(d[key], CultureInfo.InvariantCulture) : fallback;
        }
        private static Dictionary<string, object> Error(string code, string detail)
        {
            return new Dictionary<string, object> { { "ok", false }, { "error", code }, { "detail", detail } };
        }
        private static string RequiredFile(Dictionary<string, object> d, string key, bool optional)
        {
            string value = Str(d, key, "");
            if (optional && value.Length == 0) return "";
            if (!Path.IsPathRooted(value) || !File.Exists(value))
                throw new InvalidOperationException("MISSING_FILE:" + key + ":" + value);
            return Path.GetFullPath(value);
        }
        private static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }
        private static Dictionary<string, object> Bridge(string action, string expression)
        {
            string raw = PremiereInstantSyncBridge.ExecuteJsxSynchronously(expression, action, 0, 8000);
            Dictionary<string, object> outer = Json.Deserialize<Dictionary<string, object>>(raw);
            if (outer == null || !outer.ContainsKey("ok") || !Convert.ToBoolean(outer["ok"]))
                throw new InvalidOperationException("PREMIERE_BRIDGE:" + raw);
            Dictionary<string, object> result = outer.ContainsKey("result") ? outer["result"] as Dictionary<string, object> : null;
            if (result == null || !result.ContainsKey("ok") || !Convert.ToBoolean(result["ok"]))
                throw new InvalidOperationException("PREMIERE_ACTION:" + Json.Serialize(result));
            return result;
        }
        private static Dictionary<string, object> Probe(string path)
        {
            var p = new ProcessStartInfo("ffprobe", "-v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,avg_frame_rate,nb_frames,duration -of json \"" + path + "\"");
            p.UseShellExecute = false;
            p.CreateNoWindow = true;
            p.RedirectStandardOutput = true;
            p.RedirectStandardError = true;
            using (Process process = Process.Start(p))
            {
                if (!process.WaitForExit(10000)) { process.Kill(); throw new InvalidOperationException("FFPROBE_TIMEOUT"); }
                string output = process.StandardOutput.ReadToEnd();
                if (process.ExitCode != 0) throw new InvalidOperationException("FFPROBE_FAILED:" + process.StandardError.ReadToEnd());
                Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(output);
                ArrayList streams = data["streams"] as ArrayList;
                if (streams == null || streams.Count == 0) throw new InvalidOperationException("VIDEO_STREAM_MISSING");
                return (Dictionary<string, object>)streams[0];
            }
        }
        private static double Rate(string rational)
        {
            string[] parts = rational.Split('/');
            double numerator = double.Parse(parts[0], CultureInfo.InvariantCulture);
            double denominator = parts.Length > 1 ? double.Parse(parts[1], CultureInfo.InvariantCulture) : 1;
            if (denominator == 0) throw new InvalidOperationException("INVALID_VIDEO_RATE");
            return numerator / denominator;
        }
        private static string JsString(object value) { return Json.Serialize(value); }

        private static string ReadStateScript()
        {
            return "(function(){try{var s=app.project.activeSequence;if(!s)return JSON.stringify({ok:false,error:'NO_ACTIVE_SEQUENCE'});" +
                "var q=s.getSettings(),t=[],a=[],media=[];for(var i=0;i<s.videoTracks.numTracks;i++){var x=s.videoTracks[i],names=[];for(var j=0;j<x.clips.numItems;j++)names.push(x.clips[j].name);t.push(names);}" +
                "for(var k=0;k<s.audioTracks.numTracks;k++){var y=s.audioTracks[k],an=[];for(var h=0;h<y.clips.numItems;h++)an.push(y.clips[h].name);a.push(an);}" +
                "function walk(f){for(var n=0;n<f.children.numItems;n++){var z=f.children[n];if(z.type===ProjectItemType.BIN)walk(z);else media.push(z.name);}}walk(app.project.rootItem);" +
                "return JSON.stringify({ok:true,project:app.project.name,sequence:s.name,sequenceId:s.sequenceID,width:q.videoFrameWidth,height:q.videoFrameHeight,fps:254016000000/parseFloat(q.videoFrameRate.ticks),videoTracks:t,audioTracks:a,media:media});" +
                "}catch(e){return JSON.stringify({ok:false,error:e.toString()});}})()";
        }

        public static Dictionary<string, object> Handle(Dictionary<string, object> args)
        {
            try
            {
                if (args == null) return Error("MISSING_ARGUMENTS", "manifest_path required");
                string mode = Str(args, "mode", "plan").ToLowerInvariant();
                if (mode == "guide")
                {
                    string pointer = Path.Combine(VersionManager.BaseDir, "master-source.txt");
                    string source = File.Exists(pointer) ? File.ReadAllText(pointer).Trim() : "";
                    string folder = Path.Combine(source, "PremiereTimelineWorkflow");
                    string readme = Path.Combine(folder, "README.md"), schema = Path.Combine(folder, "manifest.schema.json");
                    if (!File.Exists(readme) || !File.Exists(schema)) return Error("WORKFLOW_GUIDE_MISSING", folder);
                    return new Dictionary<string, object> { { "ok", true }, { "workflow", "premiere_same_edit_timeline" },
                        { "folder", folder }, { "instructions", File.ReadAllText(readme, Encoding.UTF8) },
                        { "manifestSchema", Json.DeserializeObject(File.ReadAllText(schema, Encoding.UTF8)) } };
                }
                if (mode != "plan" && mode != "apply") return Error("INVALID_MODE", "Use guide, plan or apply");
                string manifestPath = RequiredFile(args, "manifest_path", false);
                Dictionary<string, object> m = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(manifestPath, Encoding.UTF8));
                if (m == null || Num(m, "schemaVersion", 0) != 1) return Error("SCHEMA_VERSION", "Expected schemaVersion 1");
                string video = RequiredFile(m, "referenceVideo", false);
                string audio = RequiredFile(m, "audioFile", true);
                string captions = RequiredFile(m, "captionSrt", true);
                Dictionary<string, object> probe = Probe(video);
                double fps = Rate(Str(probe, "r_frame_rate", "0/1"));
                double avg = Rate(Str(probe, "avg_frame_rate", "0/1"));
                if (fps < 1 || fps > 120 || Math.Abs(avg - fps) > .01)
                    return Error("VARIABLE_OR_UNSUPPORTED_FPS", "Reference video must have a constant frame rate from 1 to 120 fps");
                int width = (int)Num(probe, "width", 0), height = (int)Num(probe, "height", 0);
                int frameCount = (int)Num(probe, "nb_frames", 0);
                if (width < 16 || height < 16 || frameCount < 1) return Error("VIDEO_METADATA_INCOMPLETE", "ffprobe must report width, height, and frame count");
                ArrayList scenes = m.ContainsKey("scenes") ? m["scenes"] as ArrayList : null;
                if (scenes == null || scenes.Count < 1 || scenes.Count > 200) return Error("SCENES_INVALID", "Expected 1-200 scenes");
                List<Dictionary<string, object>> prepared = new List<Dictionary<string, object>>();
                int cursor = 0;
                foreach (object obj in scenes)
                {
                    Dictionary<string, object> scene = obj as Dictionary<string, object>;
                    if (scene == null) return Error("SCENE_INVALID", "Every scene must be an object");
                    string file = RequiredFile(scene, "file", false);
                    int start = (int)Num(scene, "startFrame", -1), end = (int)Num(scene, "endFrame", -1);
                    if (start != cursor || end <= start) return Error("SCENE_TIMING", "Scene frames must be contiguous, start at zero, and have positive duration");
                    cursor = end;
                    int imageWidth, imageHeight;
                    using (Image image = Image.FromFile(file)) { imageWidth = image.Width; imageHeight = image.Height; }
                    double scale = Num(scene, "zoomStart", Math.Max((double)width / imageWidth, (double)height / imageHeight) * 100);
                    double zoomEnd = Num(scene, "zoomEnd", scale * Num(scene, "zoomFactor", 1.08));
                    int span = end - start;
                    if (scale <= 0 || zoomEnd <= 0 || Num(scene, "fadeInFrames", 0) < 0 || Num(scene, "fadeOutFrames", 0) < 0 ||
                        Num(scene, "fadeInFrames", 0) + Num(scene, "fadeOutFrames", 0) > span)
                        return Error("SCENE_EFFECT_INVALID", "Zoom scales must be positive and fades must fit the scene");
                    prepared.Add(new Dictionary<string, object> {
                        { "file", file }, { "name", Path.GetFileName(file) }, { "startFrame", start }, { "endFrame", end },
                        { "startScale", scale }, { "endScale", zoomEnd },
                        { "saturation", Num(scene, "saturation", 105) }, { "contrast", Num(scene, "contrast", 2) },
                        { "fadeInFrames", Num(scene, "fadeInFrames", 0) }, { "fadeOutFrames", Num(scene, "fadeOutFrames", 0) }
                    });
                }
                if (cursor != frameCount) return Error("SCENE_TOTAL_MISMATCH", "Scenes end at frame " + cursor + " but video has " + frameCount + " frames");
                Dictionary<string, object> state = Bridge("timeline_workflow_plan", ReadStateScript());
                if (Str(state, "project", "") != Str(m, "projectName", "") || Str(state, "sequence", "") != Str(m, "sequenceName", ""))
                    return Error("WRONG_ACTIVE_PROJECT_OR_SEQUENCE", "Open the exact project and sequence named in the manifest");
                ArrayList tracks = state["videoTracks"] as ArrayList;
                int target = (int)Num(m, "targetVideoTrack", -1);
                if (target < 0)
                {
                    for (int i = 0; i < tracks.Count; i++)
                    {
                        ArrayList clips = tracks[i] as ArrayList;
                        bool matches = clips != null && clips.Count == prepared.Count;
                        if (matches) for (int j = 0; j < clips.Count; j++)
                            if (Convert.ToString(clips[j]) != Convert.ToString(prepared[j]["name"])) { matches = false; break; }
                        if (matches) { target = i; break; }
                    }
                    if (target < 0) for (int i = 0; i < tracks.Count; i++)
                    {
                        ArrayList clips = tracks[i] as ArrayList;
                        if (clips != null && clips.Count == 0) { target = i; break; }
                    }
                }
                if (target < 0 || target >= tracks.Count) return Error("NO_TARGET_VIDEO_TRACK", "Set targetVideoTrack to an existing empty track or add a track in Premiere");
                ArrayList targetClips = tracks[target] as ArrayList;
                if (targetClips != null && targetClips.Count > 0)
                {
                    if (targetClips.Count != prepared.Count) return Error("TARGET_TRACK_NOT_EMPTY", "Target track contains unrelated or partial clips; review it before applying");
                    for (int i = 0; i < targetClips.Count; i++)
                        if (Convert.ToString(targetClips[i]) != Convert.ToString(prepared[i]["name"]))
                            return Error("TARGET_TRACK_CONFLICT", "Target track has a different clip at scene " + (i + 1));
                }
                bool existingScenes = targetClips != null && targetClips.Count == prepared.Count;
                if (existingScenes) Bridge("timeline_workflow_verify_existing", BuildVerifyScript(prepared, target, fps));
                var plan = new Dictionary<string, object> {
                    { "ok", true }, { "workflow", "premiere_same_edit_timeline" }, { "manifestPath", manifestPath },
                    { "referenceVideo", video }, { "fps", fps }, { "width", width }, { "height", height },
                    { "frames", frameCount }, { "scenes", prepared.Count }, { "targetVideoTrack", target },
                    { "existingScenes", existingScenes }, { "activeFps", state["fps"] },
                    { "activeWidth", state["width"] }, { "activeHeight", state["height"] },
                    { "audioFile", audio }, { "captionSrt", captions }, { "mode", mode }
                };
                if (mode == "plan") return plan;
                string receiptPath = manifestPath + ".ravix-receipt.json";
                if (File.Exists(receiptPath))
                {
                    Dictionary<string, object> receipt = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(receiptPath));
                    if (Str(receipt, "state", "") == "complete" && Str(receipt, "manifestHash", "") == Sha256(manifestPath))
                    {
                        if (!existingScenes || Math.Abs(Convert.ToDouble(state["fps"], CultureInfo.InvariantCulture) - fps) > .01 ||
                            Convert.ToInt32(state["width"]) != width || Convert.ToInt32(state["height"]) != height)
                            return Error("RECEIPT_TIMELINE_MISMATCH", "Receipt exists but current sequence does not match its verified format and scenes");
                        plan["alreadyApplied"] = true;
                        return plan;
                    }
                    return Error("INCOMPLETE_OR_CHANGED_RECEIPT", "Review the current timeline and receipt before rerunning; captions could duplicate");
                }
                if (captions.Length > 0)
                {
                    ArrayList media = state["media"] as ArrayList;
                    foreach (object item in media)
                        if (Convert.ToString(item) == Path.GetFileName(captions))
                            return Error("CAPTION_STATE_UNKNOWN", "SRT already imported; do not create a duplicate caption track");
                }
                string format = "(function(){try{var s=app.project.activeSequence,x=s.getSettings(),t=new Time();t.ticks=String(Math.round(254016000000/" + fps.ToString("R", CultureInfo.InvariantCulture) + "));" +
                    "x.videoFrameRate=t;x.videoFrameWidth=" + width + ";x.videoFrameHeight=" + height + ";x.previewFrameWidth=" + width + ";x.previewFrameHeight=" + height + ";" +
                    "var f=" + fps.ToString("R", CultureInfo.InvariantCulture) + ";x.videoDisplayFormat=Math.abs(f-30)<.01?104:Math.abs(f-25)<.01?101:Math.abs(f-24)<.01?100:Math.abs(f-23.976)<.02?110:Math.abs(f-29.97)<.02?103:Math.abs(f-50)<.01?105:Math.abs(f-59.94)<.02?107:Math.abs(f-60)<.01?108:x.videoDisplayFormat;" +
                    "var changed=s.setSettings(x),y=s.getSettings(),actual=254016000000/parseFloat(y.videoFrameRate.ticks);return JSON.stringify({ok:changed===true&&Math.abs(actual-f)<.01&&y.videoFrameWidth===" + width + "&&y.videoFrameHeight===" + height + ",fps:actual,width:y.videoFrameWidth,height:y.videoFrameHeight});" +
                    "}catch(e){return JSON.stringify({ok:false,error:e.toString()});}})()";
                Bridge("timeline_workflow_format", format);
                if (!existingScenes)
                {
                    for (int offset = 0; offset < prepared.Count; offset += 4)
                    {
                        List<Dictionary<string, object>> chunk = prepared.GetRange(offset, Math.Min(4, prepared.Count - offset));
                        Bridge("timeline_workflow_scenes_" + offset, BuildSceneScript(chunk, target, fps));
                    }
                }
                Bridge("timeline_workflow_verify_result", BuildVerifyScript(prepared, target, fps));
                Bridge("timeline_workflow_audio", BuildAudioScript(audio, target, frameCount / fps));
                // Caption creation is last. A pending receipt blocks automatic replay if CEP fails mid-call.
                if (captions.Length > 0)
                {
                    File.WriteAllText(receiptPath, Json.Serialize(new { state = "caption_pending", manifestHash = Sha256(manifestPath) }));
                    Bridge("timeline_workflow_captions", BuildCaptionsScript(captions));
                }
                Bridge("timeline_workflow_finish", BuildFinishScript(Str(m, "replaceFlattenedClipName", ""), target, prepared, fps));
                File.WriteAllText(receiptPath, Json.Serialize(new { state = "complete", manifestHash = Sha256(manifestPath), project = Str(m, "projectName", ""), sequence = Str(m, "sequenceName", ""), completedUtc = DateTime.UtcNow.ToString("o") }));
                plan["applied"] = true;
                plan["receiptPath"] = receiptPath;
                return plan;
            }
            catch (Exception ex) { return Error("WORKFLOW_FAILED", ex.Message); }
        }

        private static string BuildSceneScript(List<Dictionary<string, object>> scenes, int track, double fps)
        {
            return "(function(){try{var ops=" + JsString(scenes) + ",track=" + track + ",fps=" + fps.ToString("R", CultureInfo.InvariantCulture) + ",out=[],seq=app.project.activeSequence;" +
                "for(var i=0;i<ops.length;i++){var o=ops[i],start=o.startFrame/fps,end=o.endFrame/fps,dur=end-start;" +
                "var ins=JSON.parse(PremiereGodV7.safeInsertMediaItem({filePath:o.file,binName:'RAVIX Scenes',startSec:start,durationSec:dur,minTrackIndex:track,fitInGapOnTrack:track}));" +
                "if(!ins.ok||ins.track!=='V'+(track+1))return JSON.stringify({ok:false,stage:'insert',scene:o.name,result:ins});" +
                "var cl=null,tr=seq.videoTracks[track];for(var j=0;j<tr.clips.numItems;j++)if(tr.clips[j].name===o.name&&Math.abs(parseFloat(tr.clips[j].start.ticks)/254016000000-start)<1/fps)cl=tr.clips[j];" +
                "if(!cl)return JSON.stringify({ok:false,stage:'locate',scene:o.name});cl.end=String(Math.round(end*254016000000));" +
                "var z=JSON.parse(PremiereGodV7.transformAndAnimateClip({trackIndex:track,clipName:o.name,preset:'slow_zoom_in',startScale:o.startScale,endScale:o.endScale}));if(!z.ok)return JSON.stringify({ok:false,stage:'zoom',scene:o.name,result:z});" +
                "var e=JSON.parse(PremiereGodV7.applyAndConfigureEffect({trackIndex:track,clipName:o.name,effectName:'Lumetri Color',params:{}}));if(!e.ok)return JSON.stringify({ok:false,stage:'color',scene:o.name,result:e});" +
                "var lum=null;for(var c=0;c<cl.components.numItems;c++)if(cl.components[c].displayName==='Lumetri Color')lum=cl.components[c];if(!lum)return JSON.stringify({ok:false,stage:'lumetri',scene:o.name});" +
                "var sat=null,con=null;for(var p=0;p<lum.properties.numItems;p++){var prop=lum.properties[p];if(prop.displayName==='Saturation'&&sat===null)sat=prop;if(prop.displayName==='Contrast'&&con===null)con=prop;}" +
                "if(!sat||!con)return JSON.stringify({ok:false,stage:'color_properties',scene:o.name});sat.setValue(o.saturation,true);con.setValue(o.contrast,true);" +
                "if(o.fadeInFrames>0||o.fadeOutFrames>0){var op=PremiereGodV7.getMotionControls(cl).opacityProp;if(!op)return JSON.stringify({ok:false,stage:'opacity',scene:o.name});op.setTimeVarying(true);" +
                "var base=parseFloat(cl.inPoint.ticks),total=o.endFrame-o.startFrame;function key(frame,value){var t=String(Math.round(base+frame*254016000000/fps));op.addKey(t);op.setValueAtKey(t,value,true);}" +
                "if(o.fadeInFrames>0){key(0,0);key(o.fadeInFrames,100);}if(o.fadeOutFrames>0){key(total-o.fadeOutFrames,100);key(total,0);}}" +
                "out.push({name:o.name,start:start,end:end});}return JSON.stringify({ok:true,placed:out});" +
                "}catch(ex){return JSON.stringify({ok:false,error:ex.toString()});}})()";
        }
        private static string BuildAudioScript(string audio, int videoTrack, double duration)
        {
            if (audio.Length == 0) return "JSON.stringify({ok:true,skipped:true})";
            return "(function(){try{var seq=app.project.activeSequence,n=" + JsString(Path.GetFileName(audio)) + ",p=" + JsString(audio) + ",a=seq.audioTracks[0];" +
                "for(var i=0;i<a.clips.numItems;i++){var c=a.clips[i],path='';try{path=c.projectItem.getMediaPath();}catch(ignore){}if(c.name===n&&parseFloat(c.start.ticks)===0&&path.toLowerCase()===p.toLowerCase())return JSON.stringify({ok:true,existing:true});}" +
                "if(a.clips.numItems>0)return JSON.stringify({ok:false,error:'A1_AUDIO_CONFLICT'});" +
                "return PremiereGodV7.safeInsertMediaItem({filePath:p,isAudio:true,startSec:0,durationSec:" + duration.ToString("R", CultureInfo.InvariantCulture) + ",fitInGapOnTrack:0,minTrackIndex:0});" +
                "}catch(e){return JSON.stringify({ok:false,error:e.toString()});}})()";
        }
        private static string BuildCaptionsScript(string captions)
        {
            return "(function(){try{var p=" + JsString(captions) + ",item=PremiereGodV7.findProjectItemByNameOrPath('',p,'RAVIX Captions');" +
                "if(!item)return JSON.stringify({ok:false,error:'SRT_IMPORT_FAILED'});var added=app.project.activeSequence.createCaptionTrack(item,0,Sequence.CAPTION_FORMAT_SUBTITLE);" +
                "return JSON.stringify({ok:added===true,captionFile:item.name});}catch(e){return JSON.stringify({ok:false,error:e.toString()});}})()";
        }
        private static string BuildVerifyScript(List<Dictionary<string, object>> scenes, int target, double fps)
        {
            return "(function(){try{var s=app.project.activeSequence,t=s.videoTracks[" + target + "],expected=" + JsString(scenes) + ",fps=" + fps.ToString("R", CultureInfo.InvariantCulture) + ";" +
                "if(t.clips.numItems!==expected.length)return JSON.stringify({ok:false,error:'SCENE_COUNT_MISMATCH',found:t.clips.numItems});" +
                "for(var i=0;i<expected.length;i++){var c=t.clips[i],e=expected[i],path='';try{path=c.projectItem.getMediaPath();}catch(ignore){}" +
                "if(c.name!==e.name||Math.abs(parseFloat(c.start.ticks)/254016000000-e.startFrame/fps)>1/(fps*2)||Math.abs(parseFloat(c.end.ticks)/254016000000-e.endFrame/fps)>1/(fps*2)||path.toLowerCase()!==e.file.toLowerCase())" +
                "return JSON.stringify({ok:false,error:'SCENE_VERIFICATION_FAILED',index:i+1,name:c.name,path:path});" +
                "var motion=PremiereGodV7.getMotionControls(c);if(!motion||!motion.scaleProp||motion.scaleProp.getKeys().length<2)return JSON.stringify({ok:false,error:'ZOOM_KEYS_MISSING',index:i+1});" +
                "if((e.fadeInFrames>0||e.fadeOutFrames>0)&&(!motion.opacityProp||motion.opacityProp.getKeys().length<2))return JSON.stringify({ok:false,error:'FADE_KEYS_MISSING',index:i+1});" +
                "var lum=null,sat=null,con=null;for(var j=0;j<c.components.numItems;j++)if(c.components[j].displayName==='Lumetri Color')lum=c.components[j];if(!lum)return JSON.stringify({ok:false,error:'LUMETRI_MISSING',index:i+1});" +
                "for(var k=0;k<lum.properties.numItems;k++){var prop=lum.properties[k];if(prop.displayName==='Saturation'&&sat===null)sat=prop;if(prop.displayName==='Contrast'&&con===null)con=prop;}" +
                "if(!sat||!con||Math.abs(sat.getValue()-e.saturation)>.1||Math.abs(con.getValue()-e.contrast)>.1)return JSON.stringify({ok:false,error:'COLOR_MISMATCH',index:i+1});}" +
                "return JSON.stringify({ok:true,scenes:t.clips.numItems});}catch(e){return JSON.stringify({ok:false,error:e.toString()});}})()";
        }
        private static string BuildFinishScript(string flattened, int target, List<Dictionary<string, object>> scenes, double fps)
        {
            return "(function(){try{var s=app.project.activeSequence,t=s.videoTracks[" + target + "],expected=" + JsString(scenes) + ",fps=" + fps.ToString("R", CultureInfo.InvariantCulture) + ";" +
                "if(t.clips.numItems!==expected.length)return JSON.stringify({ok:false,error:'SCENE_COUNT_MISMATCH',found:t.clips.numItems});" +
                "for(var i=0;i<expected.length;i++){var c=t.clips[i],e=expected[i];if(c.name!==e.name||Math.abs(parseFloat(c.start.ticks)/254016000000-e.startFrame/fps)>1/(fps*2)||Math.abs(parseFloat(c.end.ticks)/254016000000-e.endFrame/fps)>1/(fps*2))return JSON.stringify({ok:false,error:'SCENE_VERIFICATION_FAILED',index:i+1});}" +
                "var old=" + JsString(flattened) + ",removed=0;if(old){for(var j=0;j<s.videoTracks.numTracks;j++){if(j===" + target + ")continue;var tr=s.videoTracks[j];for(var k=tr.clips.numItems-1;k>=0;k--)if(tr.clips[k].name===old){tr.clips[k].remove(false,false);removed++;}}}" +
                "var saved=app.project.save();return JSON.stringify({ok:saved===true||saved===0,sceneCount:t.clips.numItems,removedFlattened:removed,project:app.project.name,sequence:s.name,fps:254016000000/parseFloat(s.getSettings().videoFrameRate.ticks)});" +
                "}catch(e){return JSON.stringify({ok:false,error:e.toString()});}})()";
        }
    }
}
