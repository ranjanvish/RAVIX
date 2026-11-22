using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Web.Script.Serialization;
namespace RAVIX {
public static class RavixWorkflow {
 static readonly object Gate=new object();
 static readonly object VoiceGate=new object();
 static string Root { get { return AppDomain.CurrentDomain.BaseDirectory; } }
 static JavaScriptSerializer Serializer() { return new JavaScriptSerializer { MaxJsonLength=int.MaxValue }; }
 static string ReadVoiceFile(string path) {
  using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
  using(var reader=new StreamReader(stream,System.Text.Encoding.UTF8,true))return reader.ReadToEnd();
 }
 static object Run(string request,string result) {
  var p=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Python\Python313\python.exe"));
  p.Arguments="-X utf8 \""+Path.Combine(Root,"workflow_engine.py")+"\" \""+request+"\"";
  p.UseShellExecute=false;p.CreateNoWindow=true;p.RedirectStandardOutput=true;p.RedirectStandardError=true;
  using(var process=Process.Start(p)) {
   var err=new System.Text.StringBuilder(); process.ErrorDataReceived+=(sender,e)=>{if(e.Data!=null)err.AppendLine(e.Data);};process.BeginErrorReadLine();
   string output=process.StandardOutput.ReadToEnd();process.WaitForExit();
   object parsed;
   try { parsed=Serializer().DeserializeObject(output); } catch { parsed=new {ok=false,error=err.ToString(),output=output}; }
   File.WriteAllText(result,Serializer().Serialize(parsed)); return parsed;
  }
 }
 public static object Premiere(Dictionary<string,object> data) {
  lock(Gate) {
   string id=Convert.ToString(data["run_id"]),action=Convert.ToString(data["action"]);
   if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-f0-9]{32}$"))throw new ArgumentException("Invalid project");
   var outer=Handle(new Dictionary<string,object>{{"action","status"},{"run_id",id}}) as Dictionary<string,object>;
   if(outer==null || !outer.ContainsKey("result"))throw new InvalidOperationException("Project not available");
   var state=(Dictionary<string,object>)outer["result"];
   if(Convert.ToString(state["stage"])!="complete")throw new InvalidOperationException("Review the rendered preview before Premiere handoff");
   var scenes=(System.Collections.IList)state["scenes"];var paths=(System.Collections.IList)state["fitted_clips"];var size=(System.Collections.IList)state["size"];
   var inputs=(Dictionary<string,object>)state["inputs"];var clips=new List<object>();
   for(int i=0;i<scenes.Count;i++){
    var scene=(Dictionary<string,object>)scenes[i];var asset=(Dictionary<string,object>)((Dictionary<string,object>)state["assets"])[Convert.ToString(scene["id"])];
    bool still=asset.ContainsKey("still") && object.Equals(asset["still"],true) && asset.ContainsKey("width") && asset.ContainsKey("height");
    double scale=still?100*Math.Max(Convert.ToDouble(size[0])/Convert.ToDouble(asset["width"]),Convert.ToDouble(size[1])/Convert.ToDouble(asset["height"])):100;
    clips.Add(new {id=scene["id"],path=still?asset["path"]:paths[i],nativeStill=still,scale=scale,startFrame=scene["start_frame"],endFrame=scene["end_frame"]});
   }
   if(!state.ContainsKey("handoff_hashes"))throw new InvalidOperationException("Render this project again to verify handoff media");
   foreach(var entry in (Dictionary<string,object>)state["handoff_hashes"]) {
    using(var stream=File.OpenRead(entry.Key))using(var hash=System.Security.Cryptography.SHA256.Create()) {
     if(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant()!=Convert.ToString(entry.Value))throw new InvalidOperationException("Handoff media changed; render and review again");
    }
   }
   string planPath=Path.Combine(Root,"Data","workflows",id,"premiere-plan.json");
   string target=Serializer().Serialize(new {project=data["project"],sequence=data["sequence"],video=data["video_track"],audio=data["audio_track"],revision=state["revision"]});
   string sequenceId="";
   if(action=="premiere_apply") {
    if(!File.Exists(planPath))throw new InvalidOperationException("Run premiere_plan first");
    var plan=Serializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(planPath));
    if(Convert.ToString(plan["target"])!=target)throw new InvalidOperationException("Plan changed; run premiere_plan again");
    sequenceId=Convert.ToString(plan["sequenceId"]);
   }
   var supporting=new List<string>();
   if(state.ContainsKey("delivery")) {
    var delivery=(Dictionary<string,object>)state["delivery"];string deliveryFolder=Convert.ToString(delivery["folder"]);
    string captions=Convert.ToString(delivery["captions"]);if(File.Exists(captions))supporting.Add(captions);
    string sourceFolder=Path.Combine(deliveryFolder,"Source-materials");
    if(Directory.Exists(sourceFolder))foreach(string file in Directory.GetFiles(sourceFolder)) {
     string ext=Path.GetExtension(file).ToLowerInvariant();
     if(Array.IndexOf(new[]{".png",".jpg",".jpeg",".wav",".mp3",".mp4",".mov",".aif",".aiff"},ext)>=0)supporting.Add(file);
    }
   }
   var manifest=new {audioStems=state.ContainsKey("audio_stems")?state["audio_stems"]:new string[0],supporting=supporting,sequenceId=sequenceId,action=action=="premiere_plan"?"plan":"apply",project=data["project"],sequence=data["sequence"],videoTrack=data["video_track"],audioTrack=data["audio_track"],fps=state["fps"],width=size[0],height=size[1],audio=state["handoff_audio"],clips=clips};
   string folder=Path.Combine(Root,"Data","workflows",id),receipt=Path.Combine(folder,"premiere-receipt.json");
   if(action=="premiere_apply" && File.Exists(receipt))throw new InvalidOperationException("A Premiere application was already attempted. Inspect the saved receipt and timeline; automatic replay is blocked.");
   string expression=File.ReadAllText(Path.Combine(Root,"PremiereTimelineWorkflow","workflow_premiere.jsx")).Replace("__MANIFEST__",Serializer().Serialize(manifest));
   if(action=="premiere_apply")File.WriteAllText(receipt,"{\"status\":\"pending\"}");
   string raw=PremiereInstantSyncBridge.ExecuteJsxSynchronously(expression,"workflow_"+action,0,60000);
   if(action=="premiere_apply")File.WriteAllText(receipt,raw);
   var result=Serializer().Deserialize<Dictionary<string,object>>(raw);
   if(action=="premiere_plan") {
    if(File.Exists(planPath))File.Delete(planPath);
    object nested;
    if(result.ContainsKey("ok") && object.Equals(result["ok"],true) && result.TryGetValue("result",out nested)) {
     if(nested is string)nested=Serializer().DeserializeObject((string)nested);
     var detail=nested as Dictionary<string,object>;
     if(detail!=null && detail.ContainsKey("ok") && object.Equals(detail["ok"],true) && detail.ContainsKey("sequenceId"))
      File.WriteAllText(planPath,Serializer().Serialize(new {target=target,sequenceId=detail["sequenceId"]}));
    }
   }
   return result;
  }
 }
 public static void Preview(System.Net.HttpListenerRequest req,System.Net.HttpListenerResponse res) {
  string id=req.QueryString["run_id"]??"";
  if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-f0-9]{32}$")){res.StatusCode=400;res.Close();return;}
  string file=Path.Combine(Root,"Data","workflows",id,"preview.mp4");
  if(req.QueryString["kind"]=="style") {
   var status=Handle(new Dictionary<string,object>{{"action","status"},{"run_id",id}}) as Dictionary<string,object>;
   if(status==null || !status.ContainsKey("result")){res.StatusCode=404;res.Close();return;}
   var project=(Dictionary<string,object>)status["result"];
   if(!project.ContainsKey("style_blueprint")){res.StatusCode=404;res.Close();return;}
   file=Convert.ToString(((Dictionary<string,object>)project["style_blueprint"])["sample_path"]);
  }
  string kind=req.QueryString["kind"]??"";
  if(kind=="asset" || kind=="narration") {
   var outer=Handle(new Dictionary<string,object>{{"action","status"},{"run_id",id}}) as Dictionary<string,object>;
   if(outer==null || !outer.ContainsKey("result")){res.StatusCode=404;res.Close();return;}
   var state=(Dictionary<string,object>)outer["result"];
   if(kind=="narration")file=Convert.ToString(((Dictionary<string,object>)state["inputs"])["audio"]);
   else {
    int index;var scenes=(System.Collections.IList)state["scenes"];
    if(!int.TryParse(req.QueryString["index"],out index)||index<0||index>=scenes.Count||!state.ContainsKey("assets")){res.StatusCode=404;res.Close();return;}
    string scene=Convert.ToString(((Dictionary<string,object>)scenes[index])["id"]);
    var assets=(Dictionary<string,object>)state["assets"];
    if(!assets.ContainsKey(scene)){res.StatusCode=404;res.Close();return;}
    file=Convert.ToString(((Dictionary<string,object>)assets[scene])["path"]);
   }
  }
  if(kind=="director" || kind=="director_reference" || kind=="director_sheet" || kind=="director_compare") {
   var outer=Handle(new Dictionary<string,object>{{"action","status"},{"run_id",id}}) as Dictionary<string,object>;
   if(outer==null || !outer.ContainsKey("result")){res.StatusCode=404;res.Close();return;}
   var state=(Dictionary<string,object>)outer["result"];
   if(!state.ContainsKey("director")){res.StatusCode=404;res.Close();return;}
   var director=(Dictionary<string,object>)state["director"];
   int index=0;
   if(!int.TryParse(req.QueryString["index"]??"0",out index)||index<0){res.StatusCode=400;res.Close();return;}
   if(kind=="director") {
    if(!director.ContainsKey("render")){res.StatusCode=404;res.Close();return;}
    file=Convert.ToString(((Dictionary<string,object>)director["render"])["path"]);
   } else {
    string key=kind=="director_compare"?"comparison":"analysis";
    if(!director.ContainsKey(key)){res.StatusCode=404;res.Close();return;}
    var container=(Dictionary<string,object>)director[key];
    var items=(System.Collections.IList)container[kind=="director_compare"?"shots":"references"];
    if(index>=items.Count){res.StatusCode=404;res.Close();return;}
    var item=(Dictionary<string,object>)items[index];
    file=Convert.ToString(item[kind=="director_reference"?"path":"contact_sheet"]);
   }
  }
  if(!File.Exists(file)){res.StatusCode=404;res.Close();return;}
  using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)) {
   long first=0,last=stream.Length-1;string range=req.Headers["Range"];
   if(!string.IsNullOrEmpty(range)) {
    var match=System.Text.RegularExpressions.Regex.Match(range,@"^bytes=(\d+)-(\d*)$");
    if(!match.Success || !long.TryParse(match.Groups[1].Value,out first) || (match.Groups[2].Value.Length>0 && !long.TryParse(match.Groups[2].Value,out last)) || first>last || first>=stream.Length){res.StatusCode=416;res.Headers["Content-Range"]="bytes */"+stream.Length;res.Close();return;}
    last=Math.Min(last,stream.Length-1);res.StatusCode=206;res.Headers["Content-Range"]="bytes "+first+"-"+last+"/"+stream.Length;
   }
   string ext=Path.GetExtension(file).ToLowerInvariant();
   res.ContentType=ext==".png"?"image/png":(ext==".jpg"||ext==".jpeg")?"image/jpeg":ext==".webp"?"image/webp":ext==".webm"?"video/webm":ext==".wav"?"audio/wav":ext==".mp3"?"audio/mpeg":ext==".flac"?"audio/flac":ext==".m4a"?"audio/mp4":ext==".ogg"?"audio/ogg":"video/mp4";res.Headers["Accept-Ranges"]="bytes";res.Headers["Cache-Control"]="no-store";res.ContentLength64=last-first+1;
   stream.Position=first;byte[] buffer=new byte[65536];long left=last-first+1;
   while(left>0){int n=stream.Read(buffer,0,(int)Math.Min(buffer.Length,left));if(n==0)break;res.OutputStream.Write(buffer,0,n);left-=n;}
  }
  res.Close();
 }
 public static object Handle(Dictionary<string,object> data) {
  if (data == null) data = new Dictionary<string, object>();
  string action=data.ContainsKey("action")?Convert.ToString(data["action"]):"guide";
  if(action=="current" || action=="sync_draft") {
   lock(Gate) {
    string currentFile=Path.Combine(Root,"Data","creator-current.json");
    if(action=="current")return new {ok=true,result=File.Exists(currentFile)?Serializer().DeserializeObject(File.ReadAllText(currentFile)):null};
    if(!data.ContainsKey("data"))throw new ArgumentException("Draft data required");
    Directory.CreateDirectory(Path.GetDirectoryName(currentFile));
    string temp=currentFile+".tmp";File.WriteAllText(temp,Serializer().Serialize(data["data"]));
    if(File.Exists(currentFile))File.Replace(temp,currentFile,null);else File.Move(temp,currentFile);
    return new {ok=true,synced=true};
   }
  }
  if(action=="open_premiere") {
   string exe=PremiereEngine.PremiereExePath;
   if(!File.Exists(exe))throw new FileNotFoundException("Premiere Pro was not found on this computer",exe);
   string projectPath="";
   if(data.ContainsKey("run_id")) {
    var response=Handle(new Dictionary<string,object>{{"action","status"},{"run_id",data["run_id"]}}) as Dictionary<string,object>;
    if(response==null || !response.ContainsKey("result"))throw new InvalidOperationException("Project unavailable");
    var state=(Dictionary<string,object>)response["result"];
    var settings=(Dictionary<string,object>)state["project"];
    if(settings.ContainsKey("premiere_project"))projectPath=Convert.ToString(settings["premiere_project"]);
   }
   if(projectPath.Length>0 && (!File.Exists(projectPath)||!string.Equals(Path.GetExtension(projectPath),".prproj",StringComparison.OrdinalIgnoreCase)))throw new FileNotFoundException("Saved Premiere project is missing",projectPath);
   var info=new ProcessStartInfo(exe){UseShellExecute=true};
   if(projectPath.Length>0)info.Arguments="\""+projectPath+"\"";
   Process.Start(info);
   return new {ok=true,project=projectPath,message=projectPath.Length>0?"Opening saved Premiere project":"Opening Premiere Pro"};
  }
  if(action=="open_styles") {
   string library=Path.Combine(Root,"Visual Styles");Directory.CreateDirectory(library);
   Process.Start(new ProcessStartInfo("explorer.exe","\""+library+"\""){UseShellExecute=true});
   return new {ok=true,path=library};
  }
  if(action=="browse") {
   object selected=null;Exception failure=null;
   var thread=new Thread(delegate(){try {
    using(var owner=new System.Windows.Forms.Form()) {
    owner.TopMost=true;owner.ShowInTaskbar=false;owner.StartPosition=System.Windows.Forms.FormStartPosition.CenterScreen;owner.Size=new System.Drawing.Size(1,1);owner.Opacity=0;owner.Show();owner.Activate();
    string kind=data.ContainsKey("kind")?Convert.ToString(data["kind"]):"files";
    if(kind=="folder") {using(var dialog=new System.Windows.Forms.FolderBrowserDialog()){dialog.Description="Choose RAVIX media or output folder";if(dialog.ShowDialog(owner)==System.Windows.Forms.DialogResult.OK)selected=new[]{dialog.SelectedPath};}}
    else {using(var dialog=new System.Windows.Forms.OpenFileDialog()){dialog.AutoUpgradeEnabled=false;dialog.InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)+@"\Downloads";dialog.RestoreDirectory=true;dialog.Title="Attach files to RAVIX";dialog.Multiselect=true;dialog.CheckFileExists=true;if(dialog.ShowDialog(owner)==System.Windows.Forms.DialogResult.OK)selected=dialog.FileNames;}}
   }
   }catch(Exception ex){failure=ex;}});
   thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
   if(failure!=null)throw failure;return new {ok=true,paths=selected??new string[0]};
  }
  if(action=="open_output") {
   var result=Handle(new Dictionary<string,object>{{"action","status"},{"run_id",data["run_id"]}}) as Dictionary<string,object>;
   if(result==null || !result.ContainsKey("result"))throw new InvalidOperationException("Project unavailable");
   var state=(Dictionary<string,object>)result["result"];
   if(!state.ContainsKey("delivery"))throw new InvalidOperationException("No exported delivery yet");
   string outputDirectory=Convert.ToString(((Dictionary<string,object>)state["delivery"])["folder"]);
   if(!Directory.Exists(outputDirectory))throw new FileNotFoundException("Output folder unavailable");
   Process.Start(new ProcessStartInfo("explorer.exe","\""+outputDirectory+"\""){UseShellExecute=true});return new {ok=true,folder=outputDirectory};
  }
  if(action=="premiere_plan"||action=="premiere_apply")return Premiere(data);
  if(action=="voice_timing_status") {
   object value; var args=data.TryGetValue("data",out value)?value as Dictionary<string,object>:null;
   string id=args!=null && args.ContainsKey("task_id")?Convert.ToString(args["task_id"]):"";
   if(!System.Text.RegularExpressions.Regex.IsMatch(id??"",@"^[a-zA-Z0-9_-]{1,100}$"))throw new ArgumentException("Invalid timing task ID");
   string voiceData=Environment.GetEnvironmentVariable("RAVIX_VOICE_DATA");
   if(string.IsNullOrWhiteSpace(voiceData))voiceData=Path.Combine(Root,"Data","VoiceTiming");
   string voiceFolder=Path.Combine(voiceData,id),statusPath=Path.Combine(voiceFolder,"status.json");
   if(!File.Exists(statusPath))return new {ok=true,result=new {task_id=id,state="queued",stage="Waiting for worker",completed_stages=0,total_stages=5}};
   var state=Serializer().Deserialize<Dictionary<string,object>>(ReadVoiceFile(statusPath));
   if(state.ContainsKey("state") && Convert.ToString(state["state"])=="complete")state["words"]=Serializer().DeserializeObject(ReadVoiceFile(Path.Combine(voiceFolder,"words.json")));
   return new {ok=true,result=state};
  }
  string folder=Path.Combine(Root,"Data","workflow-jobs");Directory.CreateDirectory(folder);
  if(action=="job") {
   string id=Convert.ToString(data["job_id"]);
   if(!System.Text.RegularExpressions.Regex.IsMatch(id??"",@"^[a-f0-9]{32}$"))throw new ArgumentException("Invalid job ID");
   string result=Path.Combine(folder,id+".result.json");
   if(File.Exists(result))return Serializer().DeserializeObject(File.ReadAllText(result));
   string pidPath=Path.Combine(folder,id+".owner");
   if(!File.Exists(pidPath))return new {ok=false,error="Unknown job"};
   bool alive=false;try{alive=!Process.GetProcessById(int.Parse(File.ReadAllText(pidPath))).HasExited;}catch{}
   return new {ok=alive,status=alive?"running":"interrupted",job_id=id,message=alive?"Poll this job":"Inspect project status before resuming"};
  }
  string json=Serializer().Serialize(data);
  string job=Guid.NewGuid().ToString("N"),requestPath=Path.Combine(folder,job+".request.json"),resultPath=Path.Combine(folder,job+".result.json");
  File.WriteAllText(requestPath,json);
  if(action=="director_guide"||action=="director_packs"||action=="guide"||action=="list"||action=="status"||action=="next"||action=="scene_profile"||action=="styles"||action=="save_style"||action=="learn")return Run(requestPath,resultPath);
  File.WriteAllText(Path.Combine(folder,job+".owner"),Process.GetCurrentProcess().Id.ToString());
  ThreadPool.QueueUserWorkItem(delegate(object ignored){try{if(action=="voice_timing_analyze"){lock(VoiceGate){Run(requestPath,resultPath);}}else{lock(Gate){Run(requestPath,resultPath);}}}catch(Exception ex){File.WriteAllText(resultPath,Serializer().Serialize(new{ok=false,error=ex.Message}));}});
  return new {ok=true,status="queued",job_id=job};
 }
}
}
