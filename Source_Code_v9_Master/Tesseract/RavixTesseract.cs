using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace RAVIX {
 public static class RavixTesseract {
  public const string Version = "0.4.0";
  public static string Root { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Tesseract"); } }
  public static string Exe { get { return Path.Combine(Root,@"Engine\public-cli\0.4.0-x86_64\bin\tsrct.exe"); } }
  static readonly object Gate=new object();
  static bool busy;
  static string current="", message="Not checked in this session";
  static JavaScriptSerializer J() { return new JavaScriptSerializer { MaxJsonLength=16000000 }; }
  static string S(Dictionary<string,object> d,string k) { return d.ContainsKey(k)?Convert.ToString(d[k]):""; }
  static object Read(string file) { try { return J().DeserializeObject(File.ReadAllText(file)); } catch { return null; } }
  static void Save(string file,object data) { Directory.CreateDirectory(Path.GetDirectoryName(file)); string tmp=file+".tmp"; File.WriteAllText(tmp,J().Serialize(data),new UTF8Encoding(false)); if(File.Exists(file)) File.Delete(file); File.Move(tmp,file); }
  static object Job(string id) {
   if(!Regex.IsMatch(id,@"^[a-zA-Z0-9_-]{1,80}$"))throw new ArgumentException("Invalid job_id");
   lock(Gate) {
    string file=Path.Combine(Root,"jobs",id+".json");var job=Read(file) as Dictionary<string,object>;
    if(job==null)return new {ok=false,error="Unknown job"};
    if(S(job,"state")=="running" && (!busy || current!=id)) {job["state"]="interrupted";job["ok"]=false;job["error"]="RAVIX restarted during this job. Inspect outputs before retrying with a new request_id.";Save(file,job);}
    return job;
   }
  }
  public static object Status() {
   lock(Gate) return new { version=Version, installed=File.Exists(Exe), executable=Exe, root=Root, busy=busy, job_id=current, message=message,
    verification=Read(Path.Combine(Root,"verification.json")), last_job=Read(Path.Combine(Root,"last-job.json")),
    extra_ai_models_required=false, mode="Local / private use", guide=Path.Combine(Root,"README.md") };
  }
  public static object Handle(Dictionary<string,object> d) {
   string action=S(d,"action");
   if(action=="" || action=="status") return Status();
   if(action=="guide") return new { ok=true, guide=File.ReadAllText(Path.Combine(Root,"README.md")), manifest=Path.Combine(Root,"manifest.example.json"), docs=Path.Combine(Root,"reference","skills"), status=Status() };
   if(action=="job") return Job(S(d,"job_id"));
   if(!new[]{"install","verify","command","build","plan"}.Contains(action)) throw new ArgumentException("Unsupported Tesseract action");
   string request=S(d,"request_id");
   if(!Regex.IsMatch(request,@"^[a-zA-Z0-9_-]{1,80}$")) throw new ArgumentException("A unique request_id (letters, numbers, underscore, hyphen) is required. Reuse it only to recover the same request.");
   string signature=J().Serialize(d.Where(x=>x.Key!="agent_name").OrderBy(x=>x.Key).ToDictionary(x=>x.Key,x=>x.Value));
   lock(Gate) {
    string receipt=Path.Combine(Root,"jobs",request+".json");
    var existing=Read(receipt) as Dictionary<string,object>;
    if(existing!=null) {
     if(S(existing,"signature")!=signature) throw new ArgumentException("request_id already used for different parameters");
     if(S(existing,"state")=="running" && (!busy || current!=request)) { existing["state"]="interrupted"; existing["ok"]=false; existing["error"]="RAVIX restarted during this job. Inspect outputs before retrying with a new request_id."; Save(receipt,existing); }
     return existing;
    }
    if(busy) return new {ok=false,state="busy",job_id=current,error="Another Tesseract job is active. Poll that job; do not resubmit generation."};
    Save(receipt,new {ok=true,state="running",job_id=request,action=action,signature=signature,started_utc=DateTime.UtcNow.ToString("o")});
    busy=true; current=request; message=action+" started";
    ThreadPool.QueueUserWorkItem(delegate { Work(d,action,request,signature); });
    return new {ok=true,state="running",job_id=request};
   }
  }
  // Standard Windows argv quoting; never invoke a command shell.
  static string Arg(string s) {
   var b=new StringBuilder("\""); int slash=0;
   foreach(char c in s) { if(c=='\\') {slash++;continue;} if(c=='"') {b.Append('\\',slash*2+1);b.Append(c);} else {b.Append('\\',slash);b.Append(c);} slash=0; }
   b.Append('\\',slash*2);b.Append('"');return b.ToString();
  }
  static string Run(string exe,IEnumerable<string> args,string cwd,string log,int timeout) {
   var info=new ProcessStartInfo(exe,string.Join(" ",args.Select(Arg))) { UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=cwd,RedirectStandardOutput=true,RedirectStandardError=true };
   var tail=new StringBuilder(); object logGate=new object();
   using(var writer=new StreamWriter(log,true,new UTF8Encoding(false))) using(var p=new Process {StartInfo=info}) {
    DataReceivedEventHandler collect=delegate(object sender,DataReceivedEventArgs e) { if(e.Data==null)return; lock(logGate) { writer.WriteLine(e.Data);writer.Flush();tail.AppendLine(e.Data);if(tail.Length>16000)tail.Remove(0,tail.Length-16000); } };
    p.OutputDataReceived+=collect;p.ErrorDataReceived+=collect;p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
    if(!p.WaitForExit(timeout)) {try{p.Kill();p.WaitForExit();}catch{} throw new TimeoutException("Timed out. Inspect job log and project before retrying.");}
    p.WaitForExit();if(p.ExitCode!=0)throw new InvalidOperationException("Exit "+p.ExitCode+": "+tail);
   }
   return tail.ToString();
  }
  static void Work(Dictionary<string,object>d,string action,string id,string signature) {
   string log=Path.Combine(Root,"jobs",id+".log"); string result=""; bool ok=false; string error="";
   try {
    if(action=="install") {
     result=Run(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe"),new[]{"-NoProfile","-ExecutionPolicy","Bypass","-File",Path.Combine(Root,"Install-Engine.ps1")},Root,log,1800000);
    } else if(!File.Exists(Exe)) throw new FileNotFoundException("Tesseract engine missing. Use Download in AI Models Tools.");
    if(action=="verify" || action=="install") {
     Save(Path.Combine(Root,"verification.json"),new {ok=false,state="checking",checked_utc=DateTime.UtcNow.ToString("o")});
     string version=Run(Exe,new[]{"--version"},Root,log,15000);
     if(!version.Contains(Version))throw new InvalidOperationException("Unexpected runtime version: "+version);
     string test=Path.Combine(Root,"checks",id);Directory.CreateDirectory(test);
     string project=Path.Combine(test,"check.tsrct"),actions=Path.Combine(test,"actions.json"),preview=Path.Combine(test,"preview.png"),video=Path.Combine(test,"check.mp4");
     Run(Exe,new[]{"project","create","--project",project},Root,log,30000);
     File.WriteAllText(actions,"[{\"type\":\"createFxRectLayer\",\"compositionId\":\"main\",\"layerId\":1,\"name\":\"Render check\",\"activeRange\":{\"start\":0,\"duration\":3000},\"transform\":{\"anchorPoint\":[0,0],\"position\":[0,0],\"scale\":[100,100],\"rotation\":0,\"opacity\":100},\"rect\":{\"size\":[1080,1920],\"fillColor\":[0.06,0.25,0.8,1]}}]");
     Run(Exe,new[]{"project","apply","--project",project,"--actions",actions},Root,log,30000);
     Run(Exe,new[]{"preview","--project",project,"--time","1","--output",preview},Root,log,120000);
     Run(Exe,new[]{"export","--project",project,"--resolution","720p","--fps","24","--duration-ms","1000","--output",video},Root,log,180000);
     if(!File.Exists(preview)||new FileInfo(preview).Length<100 || !File.Exists(video)||new FileInfo(video).Length<100)throw new InvalidDataException("Renderer returned without valid output files");
     Save(Path.Combine(Root,"verification.json"),new {ok=true,state="render_test_passed",version=version.Trim(),checked_utc=DateTime.UtcNow.ToString("o"),preview=preview,video=video,scope="Synthetic picture preview and video encode. Production audio, fonts and effects need project checks."});
     result="CLI, GPU preview and video encode passed. "+video;
    } else if(action=="command") {
     object raw; if(!d.TryGetValue("args",out raw) || !(raw is System.Collections.IList)) throw new ArgumentException("args must be an array of CLI arguments");
     string[] argv=((System.Collections.IList)raw).Cast<object>().Select(Convert.ToString).ToArray();
     if(argv.Length==0 || !new[]{"project","preview","filmstrip","export","--version","--help","help"}.Contains(argv[0]))throw new ArgumentException("Unsupported CLI command");
     string cwd=S(d,"working_directory");if(!Path.IsPathRooted(cwd)||!Directory.Exists(cwd))throw new ArgumentException("working_directory must be an existing absolute directory");
     result=Run(Exe,argv,cwd,log,3600000);
    } else if(action=="build" || action=="plan") {
     string manifest=S(d,"manifest_path");if(!Path.IsPathRooted(manifest)||!File.Exists(manifest))throw new ArgumentException("manifest_path must be an existing absolute file");
     string python=Path.Combine(AiEngineManager.GlobalModelsRoot,@"WhisperX-Fast\runtime\Scripts\python.exe"); if(!File.Exists(python))python="python.exe";
     result=Run(python,new[]{Path.Combine(Root,"pipeline.py"),action,"--manifest",manifest,"--engine",Exe},Path.GetDirectoryName(manifest),log,3600000);
    }
    ok=true;
   } catch(Exception e) {error=e.Message;if(action=="install"||action=="verify")Save(Path.Combine(Root,"verification.json"),new {ok=false,state="failed",error=error,checked_utc=DateTime.UtcNow.ToString("o")});}
   finally {
    lock(Gate) {
     var receipt=new {ok=ok,state=ok?"completed":"failed",job_id=id,action=action,signature=signature,finished_utc=DateTime.UtcNow.ToString("o"),log=log,result=result,error=error};
     try {Save(Path.Combine(Root,"jobs",id+".json"),receipt);Save(Path.Combine(Root,"last-job.json"),receipt);message=ok?action+" completed":error;}
     catch(Exception e) {message="Job finished but receipt could not be saved: "+e.Message;}
     finally {busy=false;}
    }
   }
  }
 }
}
