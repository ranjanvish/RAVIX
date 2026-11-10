using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace RAVIX {
 public static class RavixHyperFramesAgent {
  public static object Handle(Dictionary<string,object> data) {
   string root=AppDomain.CurrentDomain.BaseDirectory;
   string folder=Path.Combine(root,"Data","hyperframes","http");Directory.CreateDirectory(folder);
   string request=Path.Combine(folder,Guid.NewGuid().ToString("N")+".json");
   var json=new JavaScriptSerializer {MaxJsonLength=8000000};
   File.WriteAllText(request,json.Serialize(data));
   try {
    var info=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Python\Python313\python.exe"));
    info.Arguments="-X utf8 \""+Path.Combine(root,"hyperframes_engine.py")+"\" \""+request+"\"";
    info.UseShellExecute=false;info.CreateNoWindow=true;info.RedirectStandardOutput=true;info.RedirectStandardError=true;
    using(var p=Process.Start(info)) {
     var error=new System.Text.StringBuilder();p.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)error.AppendLine(e.Data);};p.BeginErrorReadLine();
     string output=p.StandardOutput.ReadToEnd();p.WaitForExit();
     if(p.ExitCode!=0)return new {ok=false,error=error.ToString()};
     return json.DeserializeObject(output);
    }
   } finally {if(File.Exists(request))File.Delete(request);}
  }
 }
}
