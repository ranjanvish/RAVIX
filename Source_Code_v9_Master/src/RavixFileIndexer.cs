using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;


namespace RavixSuite.Cortex
{
    public static class RavixFileIndexer
    {
        // Watched Root Directories -> Active FileSystemWatcher
        private static readonly ConcurrentDictionary<string, FileSystemWatcher> _watchers =
            new ConcurrentDictionary<string, FileSystemWatcher>(StringComparer.OrdinalIgnoreCase);


        // Fast Lookup of All Indexed Assets by Full Disk Path
        private static readonly ConcurrentDictionary<string, RavixIndexedAsset> _masterFileTable =
            new ConcurrentDictionary<string, RavixIndexedAsset>(StringComparer.OrdinalIgnoreCase);


        // Debounce Tracker to prevent duplicate FileSystemWatcher events within 300ms
        private static readonly ConcurrentDictionary<string, long> _eventDebounceTicks =
            new ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase);


        // Supported Production Media Extensions
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Video
            ".mp4", ".mov", ".mkv", ".avi", ".webm", ".m4v", ".ts", ".mxf",
            // Audio (SFX, Music, Voiceover)
            ".wav", ".mp3", ".aac", ".m4a", ".ogg", ".flac", ".aiff",
            // Images & Graphics
            ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".tif", ".tiff", ".psd", ".svg",
            // Premiere Pro & Motion Templates / Color LUTs
            ".prproj", ".mogrt", ".cube", ".3dl", ".prfpset"
        };


        // Ignored System / Junk Directories during Deep Crawl
        private static readonly HashSet<string> IgnoredFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "$recycle.bin", "system volume information", "windows", "program files", "program files (x86)",
            "programdata", "appdata", "node_modules", ".git", ".vs", "obj", "bin", "temp", "cache",
            "adobe premiere pro auto-save", "adobe premiere pro preview files", "media cache files"
        };


        private static long _totalFilesIndexed = 0L;
        private static long _lastScanDurationMs = 0L;
        private static bool _isCrawling = false;
        private static bool _isStarted = false;
        private static readonly object _startLock = new object();


        // =====================================================================
        // 1. INITIALIZATION & DEFAULT WATCH ROOTS SETUP
        // =====================================================================


        public static void StartEngine()
        {
            if (_isStarted)
            {
                return;
            }


            lock (_startLock)
            {
                if (_isStarted)
                {
                    return;
                }


                RavixOmniCortex.InitializeCore();


                List<string> defaultRoots = GetCanonicalWatchDirectories();
                for (int i = 0; i < defaultRoots.Count; i++)
                {
                    RegisterWatchDirectory(defaultRoots[i]);
                }


                // Trigger non-blocking background crawl across all registered roots
                TriggerFullBackgroundRescan();


                _isStarted = true;
            }
        }


        public static List<string> GetCanonicalWatchDirectories()
        {
            List<string> roots = new List<string>();


            try
            {
                string myDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrEmpty(myDocs))
                {
                    string ravixOutputs = Path.Combine(myDocs, "RAVIX Outputs");
                    if (!Directory.Exists(ravixOutputs))
                    {
                        Directory.CreateDirectory(ravixOutputs);
                    }
                    roots.Add(ravixOutputs);
                }


                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(userProfile))
                {
                    string downloads = Path.Combine(userProfile, "Downloads");
                    if (Directory.Exists(downloads))
                    {
                        roots.Add(downloads);
                    }
                }


                string myVideos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                if (!string.IsNullOrEmpty(myVideos) && Directory.Exists(myVideos))
                {
                    roots.Add(myVideos);
                }


                string myMusic = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                if (!string.IsNullOrEmpty(myMusic) && Directory.Exists(myMusic))
                {
                    roots.Add(myMusic);
                }


                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop))
                {
                    roots.Add(desktop);
                }


                // Check common secondary creator asset folders on C:, D:, E:
                string[] candidateAssetFolders = new string[]
                {
                    @"C:\Assets", @"C:\SFX", @"C:\VideoAssets",
                    @"D:\Assets", @"D:\SFX", @"D:\RAVIX Outputs", @"D:\Videos", @"D:\Editing",
                    @"E:\Assets", @"E:\SFX", @"E:\Editing"
                };


                for (int i = 0; i < candidateAssetFolders.Length; i++)
                {
                    if (Directory.Exists(candidateAssetFolders[i]))
                    {
                        roots.Add(candidateAssetFolders[i]);
                    }
                }
            }
            catch
            {
                // Ignore environment resolution errors on restricted accounts
            }


            return roots;
        }


        // =====================================================================
        // 2. REAL-TIME 0ms FILESYSTEMWATCHER ENGINE
        // =====================================================================


        public static bool RegisterWatchDirectory(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                return false;
            }


            string normalizedRoot = Path.GetFullPath(folderPath);
            if (_watchers.ContainsKey(normalizedRoot))
            {
                return true;
            }


            try
            {
                FileSystemWatcher watcher = new FileSystemWatcher(normalizedRoot);
                watcher.IncludeSubdirectories = true;
                watcher.InternalBufferSize = 65536; // 64KB buffer for burst downloads
                watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime;


                watcher.Created += OnFileCreatedOrChanged;
                watcher.Changed += OnFileCreatedOrChanged;
                watcher.Renamed += OnFileRenamed;
                watcher.Deleted += OnFileDeleted;
                watcher.Error += OnWatcherError;


                watcher.EnableRaisingEvents = true;
                _watchers[normalizedRoot] = watcher;
                return true;
            }
            catch
            {
                return false;
            }
        }


        private static void OnFileCreatedOrChanged(object sender, FileSystemEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.FullPath))
            {
                return;
            }


            if (ShouldIgnoreTempOrSystemFile(e.FullPath))
            {
                return;
            }


            // Debounce rapid duplicate events within 300ms
            long nowTicks = DateTime.UtcNow.Ticks;
            long prevTicks;
            if (_eventDebounceTicks.TryGetValue(e.FullPath, out prevTicks))
            {
                if ((nowTicks - prevTicks) < TimeSpan.FromMilliseconds(300).Ticks)
                {
                    return;
                }
            }
            _eventDebounceTicks[e.FullPath] = nowTicks;


            ThreadPool.QueueUserWorkItem(_ =>
            {
                // Wait briefly if browser is still flushing final bytes
                Thread.Sleep(80);
                IndexSingleFileFromDisk(e.FullPath, true);
            });
        }


        private static void OnFileRenamed(object sender, RenamedEventArgs e)
        {
            if (e == null)
            {
                return;
            }


            if (!string.IsNullOrWhiteSpace(e.OldFullPath))
            {
                RemoveFileFromIndex(e.OldFullPath);
            }


            if (!string.IsNullOrWhiteSpace(e.FullPath) && !ShouldIgnoreTempOrSystemFile(e.FullPath))
            {
                // Chrome/Brave downloads start as .crdownload and rename to .mp4/.png upon completion!
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    IndexSingleFileFromDisk(e.FullPath, true);
                });
            }
        }


        private static void OnFileDeleted(object sender, FileSystemEventArgs e)
        {
            if (e != null && !string.IsNullOrWhiteSpace(e.FullPath))
            {
                RemoveFileFromIndex(e.FullPath);
            }
        }


        private static void OnWatcherError(object sender, ErrorEventArgs e)
        {
            // Self-healing watcher recovery
            FileSystemWatcher brokenWatcher = sender as FileSystemWatcher;
            if (brokenWatcher != null)
            {
                try
                {
                    brokenWatcher.EnableRaisingEvents = false;
                    brokenWatcher.EnableRaisingEvents = true;
                }
                catch
                {
                    // Ignore if folder was unmounted
                }
            }
        }


        private static bool ShouldIgnoreTempOrSystemFile(string fullPath)
        {
            string ext = Path.GetExtension(fullPath);
            if (string.IsNullOrEmpty(ext))
            {
                return true;
            }


            // Ignore incomplete browser downloads & temp files
            if (string.Equals(ext, ".crdownload", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ext, ".tmp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ext, ".part", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ext, ".opdownload", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }


            return !SupportedExtensions.Contains(ext);
        }


        // =====================================================================
        // 3. NON-BLOCKING STACK-BASED FAST DIRECTORY CRAWLER
        // =====================================================================


        public static void TriggerFullBackgroundRescan()
        {
            if (_isCrawling)
            {
                return;
            }


            Thread crawlThread = new Thread(ExecuteSafeStackCrawl);
            crawlThread.IsBackground = true;
            crawlThread.Priority = ThreadPriority.BelowNormal;
            crawlThread.Name = "RavixRamFileCrawler";
            crawlThread.Start();
        }


        private static void ExecuteSafeStackCrawl()
        {
            _isCrawling = true;
            Stopwatch sw = Stopwatch.StartNew();


            try
            {
                Stack<string> dirStack = new Stack<string>(256);
                foreach (string root in _watchers.Keys)
                {
                    if (Directory.Exists(root))
                    {
                        dirStack.Push(root);
                    }
                }


                while (dirStack.Count > 0)
                {
                    string currentDir = dirStack.Pop();


                    // 1. Index matching files in currentDir
                    string[] files = null;
                    try
                    {
                        files = Directory.GetFiles(currentDir);
                    }
                    catch
                    {
                        continue;
                    }


                    if (files != null)
                    {
                        for (int i = 0; i < files.Length; i++)
                        {
                            string fPath = files[i];
                            if (!ShouldIgnoreTempOrSystemFile(fPath))
                            {
                                IndexSingleFileFromDisk(fPath, false);
                            }
                        }
                    }


                    // 2. Push non-ignored subdirectories onto stack
                    string[] subDirs = null;
                    try
                    {
                        subDirs = Directory.GetDirectories(currentDir);
                    }
                    catch
                    {
                        continue;
                    }


                    if (subDirs != null)
                    {
                        for (int i = 0; i < subDirs.Length; i++)
                        {
                            string sub = subDirs[i];
                            string folderName = Path.GetFileName(sub);
                            if (!string.IsNullOrEmpty(folderName) && !IgnoredFolderNames.Contains(folderName) && !folderName.StartsWith(".", StringComparison.Ordinal))
                            {
                                dirStack.Push(sub);
                            }
                        }
                    }
                }
            }
            finally
            {
                sw.Stop();
                Interlocked.Exchange(ref _lastScanDurationMs, sw.ElapsedMilliseconds);
                _isCrawling = false;
            }
        }


        // =====================================================================
        // 4. SINGLE FILE CLASSIFICATION, TAG EXTRACTION & RAM REGISTRATION
        // =====================================================================


        public static RavixIndexedAsset IndexSingleFileFromDisk(string fullPath, bool isLiveEvent)
        {
            if (string.IsNullOrWhiteSpace(fullPath))
            {
                return null;
            }


            try
            {
                FileInfo fi = new FileInfo(fullPath);
                if (!fi.Exists || fi.Length == 0)
                {
                    return null;
                }


                string ext = fi.Extension.ToLowerInvariant();
                if (!SupportedExtensions.Contains(ext))
                {
                    return null;
                }


                RavixIndexedAsset asset = new RavixIndexedAsset();
                asset.AssetId = "FILE_" + Math.Abs(fullPath.ToLowerInvariant().GetHashCode()).ToString(CultureInfo.InvariantCulture);
                asset.FileName = fi.Name;
                asset.NormalizedName = Path.GetFileNameWithoutExtension(fi.Name).ToLowerInvariant();
                asset.FullDiskPath = fi.FullName;
                asset.Extension = ext;
                asset.FileSizeBytes = fi.Length;
                asset.CreatedUtc = fi.CreationTimeUtc;
                asset.LastModifiedUtc = fi.LastWriteTimeUtc;


                // Determine Origin & Category
                bool isFromRavixOutputs = fullPath.IndexOf("RAVIX Outputs", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isFromFlowName = fi.Name.IndexOf("flow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      fi.Name.IndexOf("veo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      fi.Name.IndexOf("imagen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      fi.Name.IndexOf("ravix_", StringComparison.OrdinalIgnoreCase) >= 0;


                asset.SourceOrigin = (isFromRavixOutputs || isFromFlowName) ? "RAVIX_FLOW" : "DISK_WATCHER";
                asset.Category = ClassifyAssetCategory(ext, fi.Name, fi.DirectoryName ?? string.Empty);
                asset.DimensionsOrAspect = InferAspectRatioFromName(fi.Name, fi.DirectoryName ?? string.Empty);
                asset.SemanticTags = GenerateSemanticTagsForFile(fi.Name, fi.DirectoryName ?? string.Empty, asset.Category, asset.SourceOrigin);


                bool isNewEntry = !_masterFileTable.ContainsKey(fi.FullName);
                _masterFileTable[fi.FullName] = asset;
                if (isNewEntry)
                {
                    Interlocked.Increment(ref _totalFilesIndexed);
                }


                // Register into RavixOmniCortex RAM Inverted Index
                RavixOmniCortex.IndexAsset(asset);


                // Auto-Promote to Magic Variables if freshly created/downloaded!
                if (isLiveEvent || (DateTime.UtcNow - asset.LastModifiedUtc).TotalMinutes <= 10)
                {
                    if (asset.Category == RavixAssetCategory.Video || asset.Category == RavixAssetCategory.Image)
                    {
                        string currentLatest = RavixOmniCortex.GetMagicVariable("@latest_flow_asset");
                        if (string.IsNullOrEmpty(currentLatest) || isLiveEvent || asset.SourceOrigin == "RAVIX_FLOW")
                        {
                            RavixOmniCortex.SetMagicVariable("@latest_flow_asset", asset.FullDiskPath);
                        }
                    }
                    else if (asset.Category == RavixAssetCategory.AudioVoiceover ||
                             asset.Category == RavixAssetCategory.AudioMusic ||
                             asset.Category == RavixAssetCategory.AudioSfx)
                    {
                        if (isLiveEvent)
                        {
                            RavixOmniCortex.SetMagicVariable("@latest_audio", asset.FullDiskPath);
                        }
                    }
                }


                return asset;
            }
            catch
            {
                return null;
            }
        }


        public static void RemoveFileFromIndex(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath))
            {
                return;
            }


            RavixIndexedAsset removed;
            if (_masterFileTable.TryRemove(fullPath, out removed))
            {
                Interlocked.Decrement(ref _totalFilesIndexed);
                RavixOmniCortex.RemoveIndexedAsset(fullPath);
            }
        }


        // =====================================================================
        // 5. PREMIERE PRO BIN ITEM SYNC RECEIVER (CALLED BY PART 8 CEP BRIDGE)
        // =====================================================================


        public static void RegisterPremiereBinItem(string clipName, string binPath, string mediaDiskPath, double durationSec, string dimensions)
        {
            string keyPath = !string.IsNullOrWhiteSpace(mediaDiskPath)
                ? mediaDiskPath
                : ("PREMIERE_BIN://" + (binPath ?? "Root") + "/" + (clipName ?? "Clip"));


            RavixIndexedAsset asset;
            if (!_masterFileTable.TryGetValue(keyPath, out asset))
            {
                asset = new RavixIndexedAsset();
                asset.AssetId = "BIN_" + Math.Abs(keyPath.GetHashCode()).ToString(CultureInfo.InvariantCulture);
                asset.FileName = clipName ?? Path.GetFileName(keyPath);
                asset.NormalizedName = Path.GetFileNameWithoutExtension(asset.FileName).ToLowerInvariant();
                asset.FullDiskPath = keyPath;
                asset.Extension = Path.GetExtension(asset.FileName).ToLowerInvariant();
                asset.Category = ClassifyAssetCategory(asset.Extension, asset.FileName, binPath ?? string.Empty);
                _masterFileTable[keyPath] = asset;
                Interlocked.Increment(ref _totalFilesIndexed);
            }


            asset.PremiereBinPath = string.IsNullOrWhiteSpace(binPath) ? "Root" : binPath;
            asset.SourceOrigin = "PREMIERE_BIN";
            if (durationSec > 0)
            {
                asset.DurationSeconds = durationSec;
            }
            if (!string.IsNullOrWhiteSpace(dimensions))
            {
                asset.DimensionsOrAspect = dimensions;
            }


            asset.SemanticTags = GenerateSemanticTagsForFile(asset.FileName, asset.PremiereBinPath, asset.Category, "PREMIERE_BIN");
            RavixOmniCortex.IndexAsset(asset);
        }


        // =====================================================================
        // 6. SMART HEURISTIC CLASSIFIER & SEMANTIC TAG GENERATOR
        // =====================================================================


        private static RavixAssetCategory ClassifyAssetCategory(string ext, string fileName, string folderName)
        {
            string combined = (fileName + " " + folderName).ToLowerInvariant();


            if (ext == ".mp4" || ext == ".mov" || ext == ".mkv" || ext == ".avi" || ext == ".webm" || ext == ".m4v" || ext == ".mxf")
            {
                return RavixAssetCategory.Video;
            }


            if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".webp" || ext == ".bmp" || ext == ".gif" || ext == ".psd" || ext == ".svg")
            {
                return RavixAssetCategory.Image;
            }


            if (ext == ".wav" || ext == ".mp3" || ext == ".aac" || ext == ".m4a" || ext == ".ogg" || ext == ".flac" || ext == ".aiff")
            {
                if (combined.Contains("sfx") || combined.Contains("whoosh") || combined.Contains("swish") ||
                    combined.Contains("boom") || combined.Contains("hit") || combined.Contains("impact") ||
                    combined.Contains("riser") || combined.Contains("glitch") || combined.Contains("bell") ||
                    combined.Contains("shankh") || combined.Contains("pop") || combined.Contains("click") ||
                    combined.Contains("shutter") || combined.Contains("thud") || combined.Contains("sound effect"))
                {
                    return RavixAssetCategory.AudioSfx;
                }


                if (combined.Contains("vo_") || combined.Contains("voice") || combined.Contains("narration") ||
                    combined.Contains("speech") || combined.Contains("tts") || combined.Contains("elevenlabs") ||
                    combined.Contains("dialogue") || combined.Contains("podcast"))
                {
                    return RavixAssetCategory.AudioVoiceover;
                }


                return RavixAssetCategory.AudioMusic;
            }


            if (ext == ".prproj")
            {
                return RavixAssetCategory.PremiereProject;
            }


            if (ext == ".mogrt")
            {
                return RavixAssetCategory.MogrtTemplate;
            }


            if (ext == ".cube" || ext == ".3dl" || ext == ".prfpset")
            {
                return RavixAssetCategory.LutPreset;
            }


            return RavixAssetCategory.Unknown;
        }


        private static string InferAspectRatioFromName(string fileName, string folderName)
        {
            string combined = (fileName + " " + folderName).ToLowerInvariant();
            if (combined.Contains("9x16") || combined.Contains("9_16") || combined.Contains("1080x1920") ||
                combined.Contains("vertical") || combined.Contains("short") || combined.Contains("reel"))
            {
                return "9:16";
            }
            if (combined.Contains("4x5") || combined.Contains("4_5") || combined.Contains("1080x1350") ||
                combined.Contains("devotional") || combined.Contains("portrait"))
            {
                return "4:5";
            }
            if (combined.Contains("1x1") || combined.Contains("1080x1080") || combined.Contains("square"))
            {
                return "1:1";
            }
            if (combined.Contains("4k") || combined.Contains("3840x2160"))
            {
                return "4K (16:9)";
            }
            return "16:9";
        }


        private static string[] GenerateSemanticTagsForFile(string fileName, string dirPath, RavixAssetCategory category, string origin)
        {
            List<string> tags = new List<string>();


            switch (category)
            {
                case RavixAssetCategory.Video:
                    tags.Add("video"); tags.Add("footage"); tags.Add("clip"); tags.Add("b_roll");
                    break;
                case RavixAssetCategory.Image:
                    tags.Add("image"); tags.Add("photo"); tags.Add("picture"); tags.Add("graphic");
                    break;
                case RavixAssetCategory.AudioSfx:
                    tags.Add("sfx"); tags.Add("sound"); tags.Add("audio"); tags.Add("effect");
                    break;
                case RavixAssetCategory.AudioMusic:
                    tags.Add("music"); tags.Add("bgm"); tags.Add("song"); tags.Add("audio");
                    break;
                case RavixAssetCategory.AudioVoiceover:
                    tags.Add("voiceover"); tags.Add("voice"); tags.Add("narration"); tags.Add("audio");
                    break;
                case RavixAssetCategory.MogrtTemplate:
                    tags.Add("mogrt"); tags.Add("template"); tags.Add("title"); tags.Add("caption");
                    break;
                case RavixAssetCategory.LutPreset:
                    tags.Add("lut"); tags.Add("color"); tags.Add("preset"); tags.Add("grade");
                    break;
            }


            if (string.Equals(origin, "RAVIX_FLOW", StringComparison.OrdinalIgnoreCase))
            {
                tags.Add("flow");
                tags.Add("ai");
                tags.Add("generated");
            }
            else if (string.Equals(origin, "PREMIERE_BIN", StringComparison.OrdinalIgnoreCase))
            {
                tags.Add("bin");
                tags.Add("premiere");
            }


            if (!string.IsNullOrEmpty(dirPath))
            {
                string parentFolder = Path.GetFileName(dirPath);
                if (!string.IsNullOrEmpty(parentFolder))
                {
                    tags.Add(parentFolder.ToLowerInvariant());
                }
            }


            return tags.ToArray();
        }


        // =====================================================================
        // 7. SUB-MILLISECOND "/ravix_locate" ASSET SEARCH ENGINE
        // =====================================================================


        public static string LocateAssetsJson(string rawQuery, string categoryFilter, int maxResults)
        {
            StartEngine();
            Stopwatch sw = Stopwatch.StartNew();


            if (maxResults <= 0)
            {
                maxResults = 15;
            }


            List<RavixScoredAssetMatch> finalMatches = new List<RavixScoredAssetMatch>();


            // If query is empty or "recent" / "latest", return the newest files sorted by LastModifiedUtc
            bool isRecentQuery = string.IsNullOrWhiteSpace(rawQuery) ||
                                 string.Equals(rawQuery.Trim(), "recent", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(rawQuery.Trim(), "latest", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(rawQuery.Trim(), "all", StringComparison.OrdinalIgnoreCase);


            if (isRecentQuery)
            {
                List<RavixIndexedAsset> allAssets = new List<RavixIndexedAsset>(_masterFileTable.Values);
                allAssets.Sort((a, b) => b.LastModifiedUtc.CompareTo(a.LastModifiedUtc));


                for (int i = 0; i < allAssets.Count && finalMatches.Count < maxResults; i++)
                {
                    RavixIndexedAsset a = allAssets[i];
                    if (MatchesCategoryFilter(a.Category, categoryFilter))
                    {
                        RavixScoredAssetMatch m = new RavixScoredAssetMatch();
                        m.Asset = a;
                        m.RelevanceScore = 100.0;
                        m.MatchReason = "most_recent";
                        finalMatches.Add(m);
                    }
                }
            }
            else
            {
                // Execute primary RAM Inverted Index search via RavixOmniCortex
                RavixOmniSearchResponse omni = RavixOmniCortex.ExecuteOmniQuery(rawQuery, maxResults * 2);
                for (int i = 0; i < omni.MatchedAssets.Count && finalMatches.Count < maxResults; i++)
                {
                    RavixScoredAssetMatch cand = omni.MatchedAssets[i];
                    if (MatchesCategoryFilter(cand.Asset.Category, categoryFilter))
                    {
                        finalMatches.Add(cand);
                    }
                }


                // Fallback Substring Scan across _masterFileTable if token match had fewer than 3 hits
                if (finalMatches.Count < 3)
                {
                    string cleanSub = rawQuery.Trim().ToLowerInvariant();
                    foreach (RavixIndexedAsset asset in _masterFileTable.Values)
                    {
                        if (!MatchesCategoryFilter(asset.Category, categoryFilter))
                        {
                            continue;
                        }


                        if (asset.NormalizedName.Contains(cleanSub))
                        {
                            bool alreadyAdded = false;
                            for (int j = 0; j < finalMatches.Count; j++)
                            {
                                if (string.Equals(finalMatches[j].Asset.FullDiskPath, asset.FullDiskPath, StringComparison.OrdinalIgnoreCase))
                                {
                                    alreadyAdded = true;
                                    break;
                                }
                            }


                            if (!alreadyAdded)
                            {
                                RavixScoredAssetMatch subMatch = new RavixScoredAssetMatch();
                                subMatch.Asset = asset;
                                subMatch.RelevanceScore = 75.0;
                                subMatch.MatchReason = "substring_filename_hit";
                                finalMatches.Add(subMatch);
                                if (finalMatches.Count >= maxResults)
                                {
                                    break;
                                }
                            }
                        }
                    }
                }
            }


            sw.Stop();


            StringBuilder sb = new StringBuilder(2048);
            sb.Append("{");
            sb.Append("\"status\":\"OK\",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"query\":\"{0}\",", RavixFastJson.Escape(rawQuery ?? "recent"));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"execution_time_ms\":{0:0.000},", sw.Elapsed.TotalMilliseconds);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"total_indexed_files\":{0},", Interlocked.Read(ref _totalFilesIndexed));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"watched_roots_count\":{0},", _watchers.Count);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"latest_flow_asset\":\"{0}\",", RavixFastJson.Escape(RavixOmniCortex.GetMagicVariable("@latest_flow_asset")));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"results_count\":{0},", finalMatches.Count);
            sb.Append("\"assets\":[");


            for (int i = 0; i < finalMatches.Count; i++)
            {
                RavixScoredAssetMatch m = finalMatches[i];
                RavixIndexedAsset a = m.Asset;
                if (i > 0)
                {
                    sb.Append(",");
                }
                sb.Append("{");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"asset_id\":\"{0}\",", RavixFastJson.Escape(a.AssetId));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"file_name\":\"{0}\",", RavixFastJson.Escape(a.FileName));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"full_path\":\"{0}\",", RavixFastJson.Escape(a.FullDiskPath));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"premiere_bin\":\"{0}\",", RavixFastJson.Escape(a.PremiereBinPath));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"category\":\"{0}\",", RavixFastJson.Escape(a.Category.ToString()));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"aspect_or_dim\":\"{0}\",", RavixFastJson.Escape(a.DimensionsOrAspect));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"size_bytes\":{0},", a.FileSizeBytes);
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"origin\":\"{0}\",", RavixFastJson.Escape(a.SourceOrigin));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"modified_utc\":\"{0}\",", a.LastModifiedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"score\":{0:0.0}", m.RelevanceScore);
                sb.Append("}");
            }


            sb.Append("]}");
            return sb.ToString();
        }


        private static bool MatchesCategoryFilter(RavixAssetCategory category, string filter)
        {
            if (string.IsNullOrWhiteSpace(filter) || string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }


            string f = filter.Trim().ToLowerInvariant();
            if (f == "video" && category == RavixAssetCategory.Video) return true;
            if (f == "image" && category == RavixAssetCategory.Image) return true;
            if (f == "sfx" && category == RavixAssetCategory.AudioSfx) return true;
            if (f == "music" && category == RavixAssetCategory.AudioMusic) return true;
            if (f == "voice" && category == RavixAssetCategory.AudioVoiceover) return true;
            if (f == "audio" && (category == RavixAssetCategory.AudioSfx || category == RavixAssetCategory.AudioMusic || category == RavixAssetCategory.AudioVoiceover)) return true;


            return string.Equals(category.ToString(), filter, StringComparison.OrdinalIgnoreCase);
        }
    }
}
