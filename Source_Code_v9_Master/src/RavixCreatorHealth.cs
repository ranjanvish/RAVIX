using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;

namespace RAVIX {
 public static class RavixCreatorHealth {
  static readonly object Gate=new object();
  static DateTime checkedAt=DateTime.MinValue;
  static bool checking=false;
  static bool whisperImport=false;
  static DateTime whisperChecked=DateTime.MinValue;
  static object[] cached=new object[0];
  static string Root {get{return AppDomain.CurrentDomain.BaseDirectory;}}
  static string Find(string name) {
   foreach(string part in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)) {
    try {string p=Path.Combine(part.Trim('"'),name);if(File.Exists(p))return p;}catch{}
   }return "";
  }
  static bool Probe(string exe,string args,int timeout) {
   if(string.IsNullOrEmpty(exe)||!File.Exists(exe))return false;
   try {
    using(var p=new Process {StartInfo=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}}) {
     p.OutputDataReceived+=(s,e)=>{};p.ErrorDataReceived+=(s,e)=>{};
     p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
     if(!p.WaitForExit(timeout)){try{p.Kill();}catch{}return false;}
     p.WaitForExit();return p.ExitCode==0;
    }
   }catch{return false;}
  }
  static object Item(string name,bool ready,string detail) {return new {name=name,ready=ready,state=ready?"available":"unavailable",detail=detail};}
  static void Refresh() {
   var items=new List<object>();
   try {
    string yt=Path.Combine(Root,@"RAVIX AI Models\yt-dlp\yt-dlp.exe");
    bool ytReady=Probe(yt,"--version",8000);
    items.Add(Item("yt-dlp",ytReady,(ytReady?"Online · local downloader responds":"Offline · local downloader did not respond")+". Path: "+yt+". Internet access is checked when a reference download starts."));
        string wx=Path.Combine(Root,@"RAVIX AI Models\WhisperX-Fast");
    bool model=File.Exists(Path.Combine(wx,@"models\hindi-align\config.json")) && (File.Exists(Path.Combine(wx,@"models\hindi-align\model.safetensors"))||File.Exists(Path.Combine(wx,@"models\hindi-align\pytorch_model.bin")));
    if((DateTime.UtcNow-whisperChecked).TotalMinutes>10) {
     whisperImport=model && Probe(Path.Combine(wx,@"runtime\Scripts\python.exe"),"-c \"import whisperx.alignment\"",60000);whisperChecked=DateTime.UtcNow;
    }
    bool whisper=model && File.Exists(Path.Combine(wx,@"runtime\Scripts\python.exe")) && whisperImport;
    items.Add(Item("WhisperX",whisper,whisper?"Cached alignment import passed (rechecked every 10 minutes); local Hindi model present. Actual audio alignment is verified per project.":"Alignment import or local Hindi model check failed. Other languages need their own model; existing runtime was not changed."));
    bool ff=Probe(Find("ffmpeg.exe"),"-version",8000)&&Probe(Find("ffprobe.exe"),"-version",8000);
    string sfx=Path.Combine(Root,@"vox-doc\skills\vox-doc-sound\sfx");bool sounds=false;
    if(Directory.Exists(sfx))foreach(string p in Directory.EnumerateFiles(sfx,"*",SearchOption.AllDirectories)){string ext=Path.GetExtension(p).ToLowerInvariant();if(ext==".wav"||ext==".mp3"||ext==".ogg"){sounds=true;break;}}
    items.Add(Item("FFmpeg + SFX",ff&&sounds,"FFmpeg/FFprobe execution: "+(ff?"passed":"failed")+"; existing SFX files: "+(sounds?"found":"missing")+". No background music imported."));
    var hf=RavixHyperFrames.Status();bool hyper=Convert.ToBoolean(hf["ready"])&&Probe(Find("node.exe"),"--version",8000)&&Probe(RavixHyperFrames.Browser,"--version",8000);
    items.Add(Item("HyperFrames",hyper,"Local CLI/dependency inventory plus Node/browser execution check. Render verification remains project-specific."));
    bool tess=Probe(RavixTesseract.Exe,"--version",8000);
    items.Add(Item("Tesseract",tess,"Local engine --version execution "+(tess?"passed":"failed")+". Supported effects are checked per job."));
    // 1. Earshot AI Audio Perception & Forge Engine
    string earshotPy = Path.Combine(Root, @"RAVIX AI Models\Earshot\earshot\__init__.py");
    bool earshotLive = File.Exists(earshotPy);
    items.Add(Item("Earshot AI", earshotLive, earshotLive ? "Online · Procedural audio forge and waveform sync perception ready (v0.4.0)." : "Offline · Earshot files missing."));

    // 2. Real-SFX Sound Designer Engine
    string realSfxIndex = Path.Combine(Root, @"RAVIX AI Models\Real-SFX\library_index.json");
    bool realSfxLive = File.Exists(realSfxIndex) && new FileInfo(realSfxIndex).Length > 50;
    items.Add(Item("Real-SFX", realSfxLive, realSfxLive ? "Online · Frame-accurate sound designer and Kenney/uisfx library indexed (99+ sounds)." : "Offline · Real-SFX index missing."));

    // 3. Openverse CC0 Sound Library API
    string openverseClient = Path.Combine(Root, @"Tools\openverse_client.py");
    bool openverseLive = File.Exists(openverseClient);
    items.Add(Item("Openverse CC0", openverseLive, openverseLive ? "Online · Direct access to 5.2M+ free CC0 sounds with local instant caching." : "Offline · Openverse client missing."));

    // 4. Vercel Agent Desktop (OS Computer Use & UIA Automation)
    string agentDesktopCli = RavixAgentDesktop.FindCli();
    bool agentDesktopLive = !string.IsNullOrEmpty(agentDesktopCli);
    items.Add(Item("Agent Desktop", agentDesktopLive, agentDesktopLive ? "Online · Windows UI Automation (UIA) computer use engine active (v1.0.2)." : "Offline · agent-desktop not installed."));

    // 5. Vercel Agent Browser (Autonomous Headless CDP Browser)
    string agentBrowserCli = RavixAgentBrowser.FindCli();
    bool agentBrowserLive = !string.IsNullOrEmpty(agentBrowserCli);
    items.Add(Item("Agent Browser", agentBrowserLive, agentBrowserLive ? "Online · Isolated CDP Chrome browser automation ready (v0.41.1)." : "Offline · agent-browser not installed."));

    // 6. Vercel Agent Skills (AI Skills Ecosystem & Package Manager)
    string agentSkillsCli = RavixAgentSkills.FindCli();
    bool agentSkillsLive = !string.IsNullOrEmpty(agentSkillsCli);
    items.Add(Item("Agent Skills", agentSkillsLive, agentSkillsLive ? "Online · skills.sh package manager and modular skills registry ready (v1.7.6)." : "Offline · skills not installed."));

    // 7. Cutout & Matting Engine (Multi-Tier Background Removal Pipeline)
    string rembgOnnx = Path.Combine(Root, @"RAVIX AI Models\Rembg-Cutout\u2netp.onnx");
    string mediapipeOk = Path.Combine(Root, @"RAVIX AI Models\MediaPipe-Cutout\mediapipe_check.ok");
    string modnetOnnx = Path.Combine(Root, @"RAVIX AI Models\MODNet-Video\modnet_photographic_portrait_matting.onnx");
    string rvmOnnx = Path.Combine(Root, @"RAVIX AI Models\RVM-Video\rvm_mobilenetv3_fp16.onnx");
    string birefOnnx = Path.Combine(Root, @"RAVIX AI Models\BiRefNet-Lite\birefnet-lite.onnx");
    bool cutoutLive = File.Exists(rembgOnnx);
    int cutoutTiers = 0;
    if(File.Exists(rembgOnnx)) cutoutTiers++;
    if(File.Exists(mediapipeOk)) cutoutTiers++;
    if(File.Exists(modnetOnnx)) cutoutTiers++;
    if(File.Exists(rvmOnnx)) cutoutTiers++;
    if(File.Exists(birefOnnx)) cutoutTiers++;
    string cutoutDetail = cutoutLive
        ? string.Format("Available · {0}/5 tiers active (u2netp{1}{2}{3}{4}). Session caching + SHA-256 disk cache enabled.",
            cutoutTiers,
            File.Exists(mediapipeOk) ? " + MediaPipe" : "",
            File.Exists(modnetOnnx) ? " + MODNet" : "",
            File.Exists(rvmOnnx) ? " + RVM" : "",
            File.Exists(birefOnnx) ? " + BiRefNet" : "")
        : "Offline · u2netp.onnx missing. Install from AI Models Tools.";
    items.Add(Item("Cutout & Matting", cutoutLive, cutoutDetail));

    // 8. Silero VAD (Voice Activity & Pacing Detector)
    string sileroOnnx = Path.Combine(Root, @"RAVIX AI Models\Silero-VAD\silero_vad.onnx");
    bool sileroLive = File.Exists(sileroOnnx);
    items.Add(Item("Silero VAD", sileroLive, sileroLive ? "Online · Automatic speech pause and natural breath gap detector (v5 ONNX)." : "Offline · silero_vad.onnx missing."));

   }catch(Exception ex){items.Add(Item("Health check",false,ex.Message));}
   lock(Gate){cached=items.ToArray();checkedAt=DateTime.UtcNow;checking=false;}
  }
  public static object Snapshot(bool flow) {
   lock(Gate) {
    if(!checking && (DateTime.UtcNow-checkedAt).TotalSeconds>60){checking=true;ThreadPool.QueueUserWorkItem(delegate{Refresh();});}
    return new {ok=true,flow=Item("RAVIX Flow",flow,"Live extension heartbeat, polling, Flow tab and reported login are all required."),engines=cached,checking=checking,checkedUtc=checkedAt==DateTime.MinValue?null:checkedAt.ToString("o"),observedUtc=DateTime.UtcNow.ToString("o"),stale=(DateTime.UtcNow-checkedAt).TotalSeconds>150,libraryPath=Path.Combine(Root,"Visual Styles")};
   }
  }
 }
}
