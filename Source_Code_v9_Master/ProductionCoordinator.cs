using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace RAVIX
{
    // Starts visual generation before doing voiceover alignment on a separate worker.
    public static class ProductionCoordinator
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Dictionary<string, object>> Runs = new Dictionary<string, Dictionary<string, object>>();
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static object Start(Dictionary<string, object> data)
        {
            string script = Value(data, "script");
            if (string.IsNullOrWhiteSpace(script)) throw new ArgumentException("script is required");
            if (script.Length > 30000) throw new ArgumentException("script exceeds 30000 characters");
            string project = SafeName(Value(data, "project_name"));
            if (string.IsNullOrEmpty(project)) project = "Production";
            string mediaType = Value(data, "media_type") == "video" ? "video" : "image";
            string voiceover = Value(data, "voiceover_path");
            List<string> scenes = SplitVisualBeats(script);
            if (scenes.Count == 0) throw new ArgumentException("No scene text found");
            if (scenes.Count > 100) throw new ArgumentException("Limit is 100 scenes per production");
            string id = Guid.NewGuid().ToString("N");
            Dictionary<string, object> state = new Dictionary<string, object> {
                { "ok", true }, { "production_id", id }, { "project_name", project },
                { "scene_count", scenes.Count }, { "scenes", scenes },
                { "visual_status", "queueing" }, { "audio_status", string.IsNullOrEmpty(voiceover) ? "not_provided" : "pending" },
                { "skipped_scenes", new List<string>() }
            };
            lock (Gate) Runs[id] = state;
            if (string.Equals(Value(data, "preview_only"), "true", StringComparison.OrdinalIgnoreCase))
            {
                lock (Gate) { state["visual_status"] = "preview_only"; state["audio_status"] = "preview_only"; }
                return Snapshot(id);
            }
            List<object> visualJobs = new List<object>();
            if (scenes.Count >= 3 || FlowHudAndZipBridge.DirectModeRateLimited)
            {
                visualJobs.Add(Json.DeserializeObject(HubServer.HttpPost("http://127.0.0.1:17841/enqueue", Json.Serialize(new {
                    prompts = scenes, mode = "agent", media_type = mediaType, project_name = project, scene_id = "batch_" + id.Substring(0, 8)
                }))));
            }
            else
            {
                for (int i = 0; i < scenes.Count; i++)
                    visualJobs.Add(Json.DeserializeObject(HubServer.HttpPost("http://127.0.0.1:17841/enqueue", Json.Serialize(new {
                        prompt = scenes[i], mode = "direct", media_type = mediaType, project_name = project, scene_id = "Scene " + (i + 1)
                    }))));
            }
            lock (Gate) { state["visual_jobs"] = visualJobs; state["visual_status"] = "queued"; }
            if (!string.IsNullOrEmpty(voiceover))
                ThreadPool.QueueUserWorkItem(delegate { AlignAudio(id, script, scenes, project, voiceover); });
            return Snapshot(id);
        }

        public static object Snapshot(string id)
        {
            Dictionary<string, object> copy;
            lock (Gate)
            {
                Dictionary<string, object> value;
                if (!Runs.TryGetValue(id ?? "", out value)) return new { ok = false, error = "Unknown production_id" };
                copy = new Dictionary<string, object>(value);
            }
            List<string> skipped = new List<string>();
            List<object> jobs = copy.ContainsKey("visual_jobs") ? copy["visual_jobs"] as List<object> : null;
            if (jobs != null)
                foreach (object item in jobs)
                {
                    Dictionary<string, object> job = item as Dictionary<string, object>;
                    if (job == null || !job.ContainsKey("run_id")) continue;
                    try
                    {
                        Dictionary<string, object> status = Json.Deserialize<Dictionary<string, object>>(HubServer.HttpGet("http://127.0.0.1:17841/job_status?run_id=" + Uri.EscapeDataString(Convert.ToString(job["run_id"]))));
                        object raw;
                        if (status != null && status.TryGetValue("skippedScenes", out raw) && raw is object[])
                            foreach (object scene in (object[])raw)
                                if (scene != null && !skipped.Contains(Convert.ToString(scene))) skipped.Add(Convert.ToString(scene));
                    }
                    catch { }
                }
            copy["skipped_scenes"] = skipped;
            return copy;
        }

        private static List<string> SplitVisualBeats(string script)
        {
            List<string> beats = new List<string>();
            foreach (string part in Regex.Split(script.Trim(), @"(?<=[।.!?])\s+|\r?\n+"))
            {
                foreach (string clause in Regex.Split(part, @"(?<=,)\s+(?=\S)"))
                {
                    string clean = Regex.Replace(clause, @"\s+", " ").Trim();
                    if (clean.Length == 0) continue;
                    Match subject = Regex.Match(clean, @"^(.+?\b(?:लड़की|लड़का|व्यक्ति|woman|man|girl|boy))\s+(.+)$", RegexOptions.IgnoreCase);
                    if (subject.Success && WordCount(subject.Groups[1].Value) >= 2 && WordCount(subject.Groups[2].Value) >= 3)
                    {
                        beats.Add("Scene " + (beats.Count + 1) + " " + subject.Groups[1].Value);
                        beats.Add("Scene " + (beats.Count + 1) + " " + subject.Groups[2].Value);
                    }
                    else beats.Add("Scene " + (beats.Count + 1) + " " + clean);
                }
            }
            return beats;
        }

        private static void AlignAudio(string id, string script, List<string> scenes, string project, string voiceover)
        {
            try
            {
                lock (Gate) Runs[id]["audio_status"] = "aligning";
                string audio = Path.GetFullPath(voiceover);
                if (!File.Exists(audio)) throw new FileNotFoundException("Voiceover file not found", audio);
                string projectDir = Path.Combine(HubServer.SaveFolder, project);
                Directory.CreateDirectory(projectDir);
                string ffprobe = Path.Combine(AiEngineManager.GlobalModelsRoot, @"WhisperX-Fast\runtime\Scripts\ffprobe.exe");
                if (!File.Exists(ffprobe)) ffprobe = "ffprobe.exe";
                string durationText = Execute(ffprobe, "-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 " + Quote(audio), 15000);
                double duration = double.Parse(durationText.Trim(), CultureInfo.InvariantCulture);
                if (duration <= 0) throw new InvalidDataException("Voiceover duration is invalid");
                string lines = Path.Combine(projectDir, "VO_alignment_" + id + ".tsv");
                string words = Path.Combine(projectDir, "WORDS_" + id + ".tsv");
                string wordJson = Path.Combine(projectDir, "words_timeline_" + id + ".json");
                File.WriteAllText(lines, "id\tstart\tdur\ttext\r\n1\t0\t" + duration.ToString(CultureInfo.InvariantCulture) + "\t" + Regex.Replace(script, @"\s+", " ") + "\r\n", new UTF8Encoding(false));
                string python = Path.Combine(AiEngineManager.GlobalModelsRoot, @"WhisperX-Fast\runtime\Scripts\python.exe");
                if (!File.Exists(python)) python = "python.exe";
                string alignScript = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"VideoTools\visual\align.py");
                if (!File.Exists(alignScript)) throw new FileNotFoundException("Word alignment script missing", alignScript);
                Execute(python, Quote(alignScript) + " --vo " + Quote(audio) + " --lines " + Quote(lines) + " --out " + Quote(words) + " --json " + Quote(wordJson) + " --model small", 600000);
                object[] aligned = Json.DeserializeObject(File.ReadAllText(wordJson, Encoding.UTF8)) as object[];
                if (aligned == null || aligned.Length == 0) throw new InvalidDataException("Word alignment produced no timestamps");
                List<object> sceneTiming = new List<object>();
                int totalWords = scenes.Sum(x => WordCount(x));
                int usedWords = 0;
                for (int i = 0; i < scenes.Count; i++)
                {
                    int first = Math.Min(aligned.Length - 1, (int)Math.Round((double)usedWords * aligned.Length / totalWords));
                    usedWords += WordCount(scenes[i]);
                    int last = Math.Max(first, Math.Min(aligned.Length - 1, (int)Math.Round((double)usedWords * aligned.Length / totalWords) - 1));
                    Dictionary<string, object> startWord = aligned[first] as Dictionary<string, object>;
                    Dictionary<string, object> endWord = aligned[last] as Dictionary<string, object>;
                    double start = Convert.ToDouble(startWord["start"], CultureInfo.InvariantCulture);
                    double end = Convert.ToDouble(endWord["end"], CultureInfo.InvariantCulture);
                    double length = Math.Max(0, end - start);
                    int[] clips = { 4, 6, 8, 10 };
                    int clip = clips.OrderBy(x => Math.Abs(x - length)).First();
                    sceneTiming.Add(new { scene = "Scene " + (i + 1), start, end, clip_seconds = clip });
                }
                string timeline = Path.Combine(projectDir, "scene_timeline_" + id + ".json");
                File.WriteAllText(timeline, Json.Serialize(sceneTiming), new UTF8Encoding(false));
                lock (Gate) { Runs[id]["audio_status"] = "aligned"; Runs[id]["word_timestamps"] = wordJson; Runs[id]["scene_timeline"] = timeline; Runs[id]["scene_timing"] = sceneTiming; }
            }
            catch (Exception error)
            {
                lock (Gate) { Runs[id]["audio_status"] = "failed"; Runs[id]["audio_error"] = error.Message; }
            }
        }

        private static int WordCount(string text) { return Math.Max(1, Regex.Split(text.Trim(), @"\s+").Length - 2); }
        private static string Value(Dictionary<string, object> data, string key) { return data != null && data.ContainsKey(key) && data[key] != null ? Convert.ToString(data[key]) : ""; }
        private static string SafeName(string text) { return Regex.Replace(text ?? "", @"[^\w -]", "_").Trim().TrimEnd('.'); }
        private static string Quote(string text) { if (text.Contains("\"")) throw new ArgumentException("Path contains a quote"); return "\"" + text + "\""; }
        private static string Execute(string file, string args, int timeout)
        {
            ProcessStartInfo info = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process process = new Process { StartInfo = info })
            {
                StringBuilder stdout = new StringBuilder(), stderr = new StringBuilder();
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) stdout.AppendLine(e.Data); };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) stderr.AppendLine(e.Data); };
                process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
                if (!process.WaitForExit(timeout)) { process.Kill(); process.WaitForExit(); throw new TimeoutException("Audio alignment timed out"); }
                process.WaitForExit();
                string output = stdout.ToString(), errors = stderr.ToString();
                if (process.ExitCode != 0) throw new InvalidOperationException(errors.Length > 300 ? errors.Substring(errors.Length - 300) : errors);
                return output;
            }
        }
    }
}
