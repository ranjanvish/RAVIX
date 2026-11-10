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
    // =========================================================================
    // 1. CANONICAL ENUMS (3-TIER ARCHITECTURE & ASSET CLASSIFICATION)
    // =========================================================================


    public enum RavixTargetSystem
    {
        RavixHub = 0,       // Main Desktop App & Local HTTP Hub (RAVIX.exe : 17841)
        RavixStudio = 1,    // Adobe Premiere Pro CEP Extension (com.ravix.studio)
        RavixFlow = 2,      // RAVIX Flow browser extension
        TriCoreCombo = 3    // Multi-System Chained Execution (Flow -> Hub -> Studio)
    }


    public enum RavixAssetCategory
    {
        Unknown = 0,
        Video = 1,
        AudioSfx = 2,
        AudioMusic = 3,
        AudioVoiceover = 4,
        Image = 5,
        PremiereProject = 6,
        PremiereBinClip = 7,
        MogrtTemplate = 8,
        LutPreset = 9
    }


    // =========================================================================
    // 2. CORE DATA MODELS (BLUEPRINTS, ASSETS, RECIPES & RESPONSES)
    // =========================================================================


    public sealed class RavixIntentBlueprint
    {
        public string IntentId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public RavixTargetSystem TargetSystem { get; set; }
        public string HttpMethod { get; set; }
        public string ExactEndpoint { get; set; }
        public string ReadyPayloadJson { get; set; }
        public string[] TriggerKeywords { get; set; }
        public string[] RequiredVariables { get; set; }
        public int BasePriorityWeight { get; set; }
        public bool RequiresActiveSequence { get; set; }


        public RavixIntentBlueprint()
        {
            IntentId = string.Empty;
            Title = string.Empty;
            Description = string.Empty;
            TargetSystem = RavixTargetSystem.RavixStudio;
            HttpMethod = "POST";
            ExactEndpoint = "http://127.0.0.1:17841/premiere_instant";
            ReadyPayloadJson = "{}";
            TriggerKeywords = new string[0];
            RequiredVariables = new string[0];
            BasePriorityWeight = 100;
            RequiresActiveSequence = true;
        }
    }


    public sealed class RavixIndexedAsset
    {
        public string AssetId { get; set; }
        public string FileName { get; set; }
        public string NormalizedName { get; set; }
        public string FullDiskPath { get; set; }
        public string PremiereBinPath { get; set; }
        public string Extension { get; set; }
        public RavixAssetCategory Category { get; set; }
        public long FileSizeBytes { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime LastModifiedUtc { get; set; }
        public string DimensionsOrAspect { get; set; }
        public double DurationSeconds { get; set; }
        public string SourceOrigin { get; set; } // e.g., "RAVIX_FLOW", "DISK_WATCHER", "PREMIERE_BIN"
        public string[] SemanticTags { get; set; }


        public RavixIndexedAsset()
        {
            AssetId = string.Empty;
            FileName = string.Empty;
            NormalizedName = string.Empty;
            FullDiskPath = string.Empty;
            PremiereBinPath = string.Empty;
            Extension = string.Empty;
            Category = RavixAssetCategory.Unknown;
            FileSizeBytes = 0L;
            CreatedUtc = DateTime.UtcNow;
            LastModifiedUtc = DateTime.UtcNow;
            DimensionsOrAspect = "Unknown";
            DurationSeconds = 0.0;
            SourceOrigin = "DISK_WATCHER";
            SemanticTags = new string[0];
        }
    }


    public sealed class RavixSmartRecipeStep
    {
        public int StepOrder { get; set; }
        public string StepName { get; set; }
        public RavixTargetSystem TargetSystem { get; set; }
        public string Endpoint { get; set; }
        public string PayloadTemplate { get; set; }


        public RavixSmartRecipeStep()
        {
            StepOrder = 1;
            StepName = string.Empty;
            TargetSystem = RavixTargetSystem.RavixStudio;
            Endpoint = "http://127.0.0.1:17841/premiere_instant";
            PayloadTemplate = "{}";
        }
    }


    public sealed class RavixSmartRecipe
    {
        public string RecipeId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string[] TriggerKeywords { get; set; }
        public List<RavixSmartRecipeStep> Steps { get; set; }


        public RavixSmartRecipe()
        {
            RecipeId = string.Empty;
            Title = string.Empty;
            Description = string.Empty;
            TriggerKeywords = new string[0];
            Steps = new List<RavixSmartRecipeStep>();
        }
    }


    public sealed class RavixScoredIntentMatch
    {
        public RavixIntentBlueprint Blueprint { get; set; }
        public double ConfidenceScore { get; set; } // 0.0 to 100.0
        public List<string> MatchedTokens { get; set; }
        public string ResolvedPayloadJson { get; set; }


        public RavixScoredIntentMatch()
        {
            ConfidenceScore = 0.0;
            MatchedTokens = new List<string>();
            ResolvedPayloadJson = "{}";
        }
    }


    public sealed class RavixScoredAssetMatch
    {
        public RavixIndexedAsset Asset { get; set; }
        public double RelevanceScore { get; set; }
        public string MatchReason { get; set; }


        public RavixScoredAssetMatch()
        {
            RelevanceScore = 0.0;
            MatchReason = "exact_token";
        }
    }


    public sealed class RavixOmniSearchResponse
    {
        public string RawQuery { get; set; }
        public string NormalizedQuery { get; set; }
        public double ExecutionTimeMs { get; set; }
        public string Status { get; set; }
        public RavixScoredIntentMatch TopIntent { get; set; }
        public List<RavixScoredIntentMatch> AlternativeIntents { get; set; }
        public List<RavixScoredAssetMatch> MatchedAssets { get; set; }
        public RavixSmartRecipe MatchedRecipe { get; set; }
        public List<string> ShadowWarnings { get; set; }
        public Dictionary<string, string> ActiveMagicVariables { get; set; }
        public string LiveTimelineSummary { get; set; }


        public RavixOmniSearchResponse()
        {
            RawQuery = string.Empty;
            NormalizedQuery = string.Empty;
            ExecutionTimeMs = 0.0;
            Status = "OK";
            AlternativeIntents = new List<RavixScoredIntentMatch>();
            MatchedAssets = new List<RavixScoredAssetMatch>();
            ShadowWarnings = new List<string>();
            ActiveMagicVariables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            LiveTimelineSummary = "Sequence: Active | Bridge: Synchronous 0ms Ready";
        }
    }


    // =========================================================================
    // 3. BILINGUAL HINGLISH + ENGLISH TOKENIZER & PHONETIC STEMMER
    // =========================================================================


    public static class RavixTokenizer
    {
        private static readonly HashSet<string> StopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "a", "an", "in", "on", "of", "for", "to", "with", "and", "or", "is", "are",
            "please", "can", "you", "me", "my", "this", "that", "it", "do", "make", "kar", "karo",
            "kardo", "karna", "hai", "ho", "aur", "ek", "ko", "se", "mein", "par", "pe", "abhi",
            "jaldi", "fatak", "bhai", "yaar", "thoda", "bahut", "वाला", "वाली", "का", "की", "के",
            "में", "पर", "को", "से", "और", "करो", "कर", "दो", "भाई"
        };


        // Normalizes Hinglish phonetic variations to canonical English/Hinglish tokens
        private static readonly Dictionary<string, string> HinglishCanonicalMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "daalo", "insert" },
            { "dalo", "insert" },
            { "daal", "insert" },
            { "lagao", "apply" },
            { "laga", "apply" },
            { "hatao", "remove" },
            { "hata", "remove" },
            { "kaato", "cut" },
            { "kato", "cut" },
            { "chhota", "trim" },
            { "bada", "scale" },
            { "awaaz", "audio" },
            { "awaj", "audio" },
            { "sound", "audio" },
            { "gaana", "music" },
            { "gana", "music" },
            { "bgm", "music" },
            { "dhundho", "locate" },
            { "dhundo", "locate" },
            { "khojo", "locate" },
            { "kahan", "locate" },
            { "banao", "generate" },
            { "bana", "generate" },
            { "photo", "image" },
            { "pic", "image" },
            { "tasveer", "image" },
            { "upar", "top" },
            { "uppar", "top" },
            { "neeche", "bottom" },
            { "niche", "bottom" },
            { "beech", "center" },
            { "khali", "gap" },
            { "jodo", "merge" },
            { "chipkao", "snap" },
            { "dhundhla", "blur" },
            { "chamkao", "glow" },
            { "broll", "b_roll" },
            { "b-roll", "b_roll" },
            { "9:16", "ratio_9_16" },
            { "16:9", "ratio_16_9" },
            { "1:1", "ratio_1_1" },
            { "4:5", "ratio_4_5" },
            { "shorts", "ratio_9_16" },
            { "reels", "ratio_9_16" },
            { "reel", "ratio_9_16" },
            { "tiktok", "ratio_9_16" },
            { "youtube", "ratio_16_9" }
        };


        public static List<string> TokenizeAndNormalize(string rawInput)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                return result;
            }


            string lower = rawInput.Trim().ToLowerInvariant();


            // Preserve critical aspect ratio tokens before splitting punctuation
            lower = lower.Replace("9:16", " ratio_9_16 ")
                         .Replace("16:9", " ratio_16_9 ")
                         .Replace("1:1", " ratio_1_1 ")
                         .Replace("4:5", " ratio_4_5 ")
                         .Replace("b-roll", " b_roll ")
                         .Replace("voice-over", " voiceover ");


            StringBuilder currentToken = new StringBuilder(32);
            for (int i = 0; i < lower.Length; i++)
            {
                char c = lower[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '@')
                {
                    currentToken.Append(c);
                }
                else
                {
                    FlushToken(currentToken, result);
                }
            }
            FlushToken(currentToken, result);


            return result;
        }


        private static void FlushToken(StringBuilder sb, List<string> output)
        {
            if (sb.Length == 0)
            {
                return;
            }


            string raw = sb.ToString();
            sb.Clear();


            if (raw.Length == 1 && !char.IsDigit(raw[0]))
            {
                return;
            }


            if (StopWords.Contains(raw))
            {
                return;
            }


            string canonical;
            if (HinglishCanonicalMap.TryGetValue(raw, out canonical))
            {
                raw = canonical;
            }
            else
            {
                raw = StemToken(raw);
            }


            if (!output.Contains(raw))
            {
                output.Add(raw);
            }
        }


        public static string StemToken(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length <= 3 || token[0] == '@')
            {
                return token;
            }


            // Fast deterministic English suffix stripping
            if (token.EndsWith("ing", StringComparison.Ordinal) && token.Length > 5)
            {
                return token.Substring(0, token.Length - 3);
            }
            if (token.EndsWith("ed", StringComparison.Ordinal) && token.Length > 4)
            {
                return token.Substring(0, token.Length - 2);
            }
            if (token.EndsWith("es", StringComparison.Ordinal) && token.Length > 4 && !token.EndsWith("ies", StringComparison.Ordinal))
            {
                return token.Substring(0, token.Length - 2);
            }
            if (token.EndsWith("s", StringComparison.Ordinal) && !token.EndsWith("ss", StringComparison.Ordinal) && token.Length > 4)
            {
                return token.Substring(0, token.Length - 1);
            }


            return token;
        }
    }


    // =========================================================================
    // 4. IN-MEMORY PREFIX TRIE FOR <0.2ms AUTOCOMPLETE & PREFIX MATCHING
    // =========================================================================


    public sealed class RavixTrieNode
    {
        public readonly Dictionary<char, RavixTrieNode> Children = new Dictionary<char, RavixTrieNode>();
        public readonly HashSet<string>CompleteTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }


    public sealed class RavixPrefixTrie
    {
        private readonly RavixTrieNode _root = new RavixTrieNode();
        private readonly ReaderWriterLockSlim _lock = new ReaderWriterLockSlim();


        public void InsertToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return;
            }


            string normalized = token.Trim().ToLowerInvariant();
            _lock.EnterWriteLock();
            try
            {
                RavixTrieNode current = _root;
                for (int i = 0; i < normalized.Length; i++)
                {
                    char c = normalized[i];
                    RavixTrieNode next;
                    if (!current.Children.TryGetValue(c, out next))
                    {
                        next = new RavixTrieNode();
                        current.Children[c] = next;
                    }
                    current = next;
                    // Store token reference on prefix nodes of length >= 2 for instant prefix lookup
                    if (i >= 1)
                    {
                        current.CompleteTokens.Add(normalized);
                    }
                }
                current.CompleteTokens.Add(normalized);
            }
            finally
            {
                _lock.ExitWriteLock();
            }
        }


        public List<string> FindTokensByPrefix(string prefix, int maxResults)
        {
            List<string> matches = new List<string>();
            if (string.IsNullOrWhiteSpace(prefix) || prefix.Length < 2)
            {
                return matches;
            }


            string norm = prefix.Trim().ToLowerInvariant();
            _lock.EnterReadLock();
            try
            {
                RavixTrieNode current = _root;
                for (int i = 0; i < norm.Length; i++)
                {
                    RavixTrieNode next;
                    if (!current.Children.TryGetValue(norm[i], out next))
                    {
                        return matches;
                    }
                    current = next;
                }


                foreach (string token in current.CompleteTokens)
                {
                    matches.Add(token);
                    if (matches.Count >= maxResults)
                    {
                        break;
                    }
                }
            }
            finally
            {
                _lock.ExitReadLock();
            }


            return matches;
        }
    }


    // =========================================================================
    // 5. ZERO-ALLOCATION FUZZY LEVENSHTEIN & SIMILARITY SCORER
    // =========================================================================


    public static class RavixFuzzyMatcher
    {
        public static int ComputeEditDistance(string source, string target)
        {
            if (string.IsNullOrEmpty(source))
            {
                return string.IsNullOrEmpty(target) ? 0 : target.Length;
            }
            if (string.IsNullOrEmpty(target))
            {
                return source.Length;
            }


            int n = source.Length;
            int m = target.Length;


            // Reject wildly different lengths immediately for <0.1ms speed
            if (Math.Abs(n - m) > 3)
            {
                return 99;
            }


            int[] prevRow = new int[m + 1];
            int[] currRow = new int[m + 1];


            for (int j = 0; j <= m; j++)
            {
                prevRow[j] = j;
            }


            for (int i = 1; i <= n; i++)
            {
                currRow[0] = i;
                char sc = source[i - 1];


                for (int j = 1; j <= m; j++)
                {
                    int cost = (sc == target[j - 1]) ? 0 : 1;
                    int deletion = prevRow[j] + 1;
                    int insertion = currRow[j - 1] + 1;
                    int substitution = prevRow[j - 1] + cost;


                    int min = deletion < insertion ? deletion : insertion;
                    if (substitution < min)
                    {
                        min = substitution;
                    }
                    currRow[j] = min;
                }


                int[] temp = prevRow;
                prevRow = currRow;
                currRow = temp;
            }


            return prevRow[m];
        }


        public static double ComputeTokenSimilarity(string tokenA, string tokenB)
        {
            if (string.Equals(tokenA, tokenB, StringComparison.OrdinalIgnoreCase))
            {
                return 1.0;
            }


            int maxLen = Math.Max(tokenA.Length, tokenB.Length);
            if (maxLen == 0)
            {
                return 1.0;
            }


            int distance = ComputeEditDistance(tokenA.ToLowerInvariant(), tokenB.ToLowerInvariant());
            if (distance > 2)
            {
                return 0.0;
            }


            return 1.0 - ((double)distance / (double)maxLen);
        }
    }


    // =========================================================================
    // 6. FAST DETERMINISTIC JSON SERIALIZER (ZERO NUGET DEPENDENCY)
    // =========================================================================


    public static class RavixFastJson
    {
        public static string Escape(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }


            StringBuilder sb = new StringBuilder(input.Length + 16);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '\"': sb.Append("\\\""); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32)
                        {
                            sb.AppendFormat(CultureInfo.InvariantCulture, "\\u{0:x4}", (int)c);
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.ToString();
        }


        public static string SerializeOmniResponse(RavixOmniSearchResponse resp)
        {
            StringBuilder sb = new StringBuilder(2048);
            sb.Append("{");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"status\":\"{0}\",", Escape(resp.Status));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"raw_query\":\"{0}\",", Escape(resp.RawQuery));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"normalized_query\":\"{0}\",", Escape(resp.NormalizedQuery));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"execution_time_ms\":{0:0.000},", resp.ExecutionTimeMs);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"live_context\":\"{0}\",", Escape(resp.LiveTimelineSummary));


            // Top Intent Match
            if (resp.TopIntent != null && resp.TopIntent.Blueprint != null)
            {
                RavixIntentBlueprint bp = resp.TopIntent.Blueprint;
                sb.Append("\"top_intent\":{");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"intent_id\":\"{0}\",", Escape(bp.IntentId));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"title\":\"{0}\",", Escape(bp.Title));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"match_confidence\":\"{0:0.0}%\",", resp.TopIntent.ConfidenceScore);
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"target_system\":\"{0}\",", Escape(bp.TargetSystem.ToString()));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"http_method\":\"{0}\",", Escape(bp.HttpMethod));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"exact_endpoint\":\"{0}\",", Escape(bp.ExactEndpoint));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"ready_payload\":{0}", string.IsNullOrWhiteSpace(resp.TopIntent.ResolvedPayloadJson) ? "{}" : resp.TopIntent.ResolvedPayloadJson);
                sb.Append("},");
            }
            else
            {
                sb.Append("\"top_intent\":null,");
            }


            // Matched Recipe
            if (resp.MatchedRecipe != null)
            {
                sb.Append("\"matched_recipe\":{");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"recipe_id\":\"{0}\",", Escape(resp.MatchedRecipe.RecipeId));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"title\":\"{0}\",", Escape(resp.MatchedRecipe.Title));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"description\":\"{0}\",", Escape(resp.MatchedRecipe.Description));
                sb.Append("\"steps\":[");
                for (int i = 0; i < resp.MatchedRecipe.Steps.Count; i++)
                {
                    RavixSmartRecipeStep step = resp.MatchedRecipe.Steps[i];
                    if (i > 0) sb.Append(",");
                    sb.Append("{");
                    sb.AppendFormat(CultureInfo.InvariantCulture, "\"step\":{0},", step.StepOrder);
                    sb.AppendFormat(CultureInfo.InvariantCulture, "\"name\":\"{0}\",", Escape(step.StepName));
                    sb.AppendFormat(CultureInfo.InvariantCulture, "\"target\":\"{0}\",", Escape(step.TargetSystem.ToString()));
                    sb.AppendFormat(CultureInfo.InvariantCulture, "\"endpoint\":\"{0}\",", Escape(step.Endpoint));
                    sb.AppendFormat(CultureInfo.InvariantCulture, "\"payload\":{0}", string.IsNullOrWhiteSpace(step.PayloadTemplate) ? "{}" : step.PayloadTemplate);
                    sb.Append("}");
                }
                sb.Append("]},");
            }
            else
            {
                sb.Append("\"matched_recipe\":null,");
            }


            // Matched Files & Assets
            sb.Append("\"matched_assets\":[");
            for (int i = 0; i < resp.MatchedAssets.Count; i++)
            {
                RavixScoredAssetMatch am = resp.MatchedAssets[i];
                if (i > 0) sb.Append(",");
                sb.Append("{");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"file_name\":\"{0}\",", Escape(am.Asset.FileName));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"full_path\":\"{0}\",", Escape(am.Asset.FullDiskPath));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"premiere_bin\":\"{0}\",", Escape(am.Asset.PremiereBinPath));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"category\":\"{0}\",", Escape(am.Asset.Category.ToString()));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"origin\":\"{0}\",", Escape(am.Asset.SourceOrigin));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"score\":{0:0.0}", am.RelevanceScore);
                sb.Append("}");
            }
            sb.Append("],");


            // Proactive Shadow Warnings
            sb.Append("\"shadow_warnings\":[");
            for (int i = 0; i < resp.ShadowWarnings.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"{0}\"", Escape(resp.ShadowWarnings[i]));
            }
            sb.Append("],");


            // Active Magic Variables
            sb.Append("\"magic_variables\":{");
            int varIdx = 0;
            foreach (KeyValuePair<string, string> kvp in resp.ActiveMagicVariables)
            {
                if (varIdx > 0) sb.Append(",");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"{0}\":\"{1}\"", Escape(kvp.Key), Escape(kvp.Value));
                varIdx++;
            }
            sb.Append("}");


            sb.Append("}");
            return sb.ToString();
        }
    }


    // =========================================================================
    // 7. RAVIX OMNISCIENT CORTEX SINGLETON (THE SUB-MILLISECOND RAM ENGINE)
    // =========================================================================


    public static class RavixOmniCortex
    {
        // Primary Storage Dictionaries
        private static readonly ConcurrentDictionary<string, RavixIntentBlueprint> _intentsById =
            new ConcurrentDictionary<string, RavixIntentBlueprint>(StringComparer.OrdinalIgnoreCase);


        private static readonly ConcurrentDictionary<string, RavixIndexedAsset> _assetsByPath =
            new ConcurrentDictionary<string, RavixIndexedAsset>(StringComparer.OrdinalIgnoreCase);


        private static readonly ConcurrentDictionary<string, RavixSmartRecipe> _recipesById =
            new ConcurrentDictionary<string, RavixSmartRecipe>(StringComparer.OrdinalIgnoreCase);


        // Inverted Indices: Token -> Set of IDs/Paths
        private static readonly ConcurrentDictionary<string, ConcurrentBag<string>> _intentPhraseIndex =
            new ConcurrentDictionary<string, ConcurrentBag<string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, ConcurrentBag<string>> _intentInvertedIndex =
            new ConcurrentDictionary<string, ConcurrentBag<string>>(StringComparer.OrdinalIgnoreCase);


        private static readonly ConcurrentDictionary<string, ConcurrentBag<string>> _assetInvertedIndex =
            new ConcurrentDictionary<string, ConcurrentBag<string>>(StringComparer.OrdinalIgnoreCase);


        private static readonly ConcurrentDictionary<string, ConcurrentBag<string>> _recipeInvertedIndex =
            new ConcurrentDictionary<string, ConcurrentBag<string>>(StringComparer.OrdinalIgnoreCase);


        // Prefix Trie for <0.2ms instant partial word completion
        private static readonly RavixPrefixTrie _masterTrie = new RavixPrefixTrie();


        // Live Magic Variables (@latest_flow_asset, @playhead, @top_track, etc.)
        private static readonly ConcurrentDictionary<string, string> _magicVariables =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);


        private static long _totalQueriesHandled = 0L;
        private static bool _isInitialized = false;
        private static readonly object _initLock = new object();


        public static void InitializeCore()
        {
            if (_isInitialized)
            {
                return;
            }


            lock (_initLock)
            {
                if (_isInitialized)
                {
                    return;
                }


                // Set Default Magic Variables
                _magicVariables["@playhead"] = "00:00:00:00";
                _magicVariables["@top_track"] = "V2";
                _magicVariables["@active_sequence"] = "Main_Sequence";
                _magicVariables["@latest_flow_asset"] = "";
                _magicVariables["@latest_audio"] = "";
                _magicVariables["@ravix_output_dir"] = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "RAVIX Outputs");


                _isInitialized = true;
            }
        }


        // ---------------------------------------------------------------------
        // REGISTRATION APIs (CALLED BY PARTS 2, 3, AND 4 AT STARTUP / LIVE)
        // ---------------------------------------------------------------------


        public static void RegisterIntent(RavixIntentBlueprint blueprint)
        {
            if (blueprint == null || string.IsNullOrWhiteSpace(blueprint.IntentId))
            {
                return;
            }


            _intentsById[blueprint.IntentId] = blueprint;


            HashSet<string> allTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string t in RavixTokenizer.TokenizeAndNormalize(blueprint.Title))
            {
                allTokens.Add(t);
            }


            if (blueprint.TriggerKeywords != null)
            {
                for (int i = 0; i < blueprint.TriggerKeywords.Length; i++)
                {
                    List<string> kwTokens = RavixTokenizer.TokenizeAndNormalize(blueprint.TriggerKeywords[i]);
                    if (kwTokens.Count >= 2)
                    {
                        string phraseKey = string.Join(" ", kwTokens.ToArray());
                        ConcurrentBag<string> phraseIds = _intentPhraseIndex.GetOrAdd(phraseKey, _ => new ConcurrentBag<string>());
                        phraseIds.Add(blueprint.IntentId);
                    }
                    for (int j = 0; j < kwTokens.Count; j++)
                    {
                        allTokens.Add(kwTokens[j]);
                    }
                }
            }


            foreach (string token in allTokens)
            {
                ConcurrentBag<string> bag = _intentInvertedIndex.GetOrAdd(token, _ => new ConcurrentBag<string>());
                bag.Add(blueprint.IntentId);
                _masterTrie.InsertToken(token);
            }
        }


        public static void RegisterRecipe(RavixSmartRecipe recipe)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.RecipeId))
            {
                return;
            }


            _recipesById[recipe.RecipeId] = recipe;


            HashSet<string> allTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string t in RavixTokenizer.TokenizeAndNormalize(recipe.Title))
            {
                allTokens.Add(t);
            }


            if (recipe.TriggerKeywords != null)
            {
                for (int i = 0; i < recipe.TriggerKeywords.Length; i++)
                {
                    foreach (string t in RavixTokenizer.TokenizeAndNormalize(recipe.TriggerKeywords[i]))
                    {
                        allTokens.Add(t);
                    }
                }
            }


            foreach (string token in allTokens)
            {
                ConcurrentBag<string> bag = _recipeInvertedIndex.GetOrAdd(token, _ => new ConcurrentBag<string>());
                bag.Add(recipe.RecipeId);
                _masterTrie.InsertToken(token);
            }
        }


        public static void IndexAsset(RavixIndexedAsset asset)
        {
            if (asset == null || string.IsNullOrWhiteSpace(asset.FullDiskPath))
            {
                return;
            }


            _assetsByPath[asset.FullDiskPath] = asset;


            HashSet<string> assetTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string t in RavixTokenizer.TokenizeAndNormalize(Path.GetFileNameWithoutExtension(asset.FileName)))
            {
                assetTokens.Add(t);
            }


            if (!string.IsNullOrWhiteSpace(asset.PremiereBinPath))
            {
                foreach (string t in RavixTokenizer.TokenizeAndNormalize(asset.PremiereBinPath))
                {
                    assetTokens.Add(t);
                }
            }


            if (asset.SemanticTags != null)
            {
                for (int i = 0; i < asset.SemanticTags.Length; i++)
                {
                    foreach (string t in RavixTokenizer.TokenizeAndNormalize(asset.SemanticTags[i]))
                    {
                        assetTokens.Add(t);
                    }
                }
            }


            foreach (string token in assetTokens)
            {
                ConcurrentBag<string> bag = _assetInvertedIndex.GetOrAdd(token, _ => new ConcurrentBag<string>());
                bag.Add(asset.FullDiskPath);
                _masterTrie.InsertToken(token);
            }
        }


        public static void RemoveIndexedAsset(string fullDiskPath)
        {
            if (string.IsNullOrWhiteSpace(fullDiskPath))
            {
                return;
            }
            RavixIndexedAsset removed;
            _assetsByPath.TryRemove(fullDiskPath, out removed);
        }


        public static void SetMagicVariable(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return;
            }
            string formattedKey = key.StartsWith("@", StringComparison.Ordinal) ? key : "@" + key;
            _magicVariables[formattedKey] = value ?? string.Empty;
        }


        public static string GetMagicVariable(string key)
        {
            string val;
            if (_magicVariables.TryGetValue(key, out val))
            {
                return val;
            }
            return string.Empty;
        }


        public static string ResolveMagicVariablesInPayload(string payloadTemplate)
        {
            if (string.IsNullOrEmpty(payloadTemplate) || payloadTemplate.IndexOf('@') < 0)
            {
                return payloadTemplate;
            }


            string resolved = payloadTemplate;
            foreach (KeyValuePair<string, string> kvp in _magicVariables)
            {
                if (!string.IsNullOrEmpty(kvp.Value))
                {
                    resolved = resolved.Replace(kvp.Key, RavixFastJson.Escape(kvp.Value));
                }
            }
            return resolved;
        }


        // ---------------------------------------------------------------------
        // SUB-MILLISECOND OMNISCIENT QUERY ENGINE (/ravix_omni_search)
        // ---------------------------------------------------------------------


        public static RavixOmniSearchResponse ExecuteOmniQuery(string rawQuery, int maxAssets = 8)
        {
            InitializeCore();
            Stopwatch sw = Stopwatch.StartNew();
            Interlocked.Increment(ref _totalQueriesHandled);


            RavixOmniSearchResponse response = new RavixOmniSearchResponse();
            response.RawQuery = rawQuery ?? string.Empty;


            List<string> queryTokens = RavixTokenizer.TokenizeAndNormalize(rawQuery);
            response.NormalizedQuery = string.Join(" ", queryTokens.ToArray());


            foreach (KeyValuePair<string, string> kvp in _magicVariables)
            {
                response.ActiveMagicVariables[kvp.Key] = kvp.Value;
            }


            if (queryTokens.Count == 0)
            {
                sw.Stop();
                response.ExecutionTimeMs = sw.Elapsed.TotalMilliseconds;
                response.Status = "EMPTY_QUERY";
                return response;
            }


            // Expand tokens with Prefix Trie & Fuzzy Fallback if direct hit is missing
            List<string> expandedTokens = new List<string>(queryTokens);
            for (int i = 0; i < queryTokens.Count; i++)
            {
                string qt = queryTokens[i];
                if (!_intentInvertedIndex.ContainsKey(qt) && !_assetInvertedIndex.ContainsKey(qt))
                {
                    List<string> prefixHits = _masterTrie.FindTokensByPrefix(qt, 4);
                    for (int p = 0; p < prefixHits.Count; p++)
                    {
                        if (!expandedTokens.Contains(prefixHits[p]))
                        {
                            expandedTokens.Add(prefixHits[p]);
                        }
                    }


                    // Typo-tolerant Fuzzy scan across known intent keys if still no hit
                    if (prefixHits.Count == 0 && qt.Length >= 4)
                    {
                        foreach (string knownToken in _intentInvertedIndex.Keys)
                        {
                            if (RavixFuzzyMatcher.ComputeTokenSimilarity(qt, knownToken) >= 0.75)
                            {
                                if (!expandedTokens.Contains(knownToken))
                                {
                                    expandedTokens.Add(knownToken);
                                }
                            }
                        }
                    }
                }
            }


            // 1. SCORE INTENTS
            Dictionary<string, double> intentScores = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, List<string>> intentMatchedTokens = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);


            for (int i = 0; i < expandedTokens.Count; i++)
            {
                string token = expandedTokens[i];
                bool isExactQueryToken = queryTokens.Contains(token);
                double tokenWeight = isExactQueryToken ? 25.0 : 12.5;


                ConcurrentBag<string> matchedIds;
                if (_intentInvertedIndex.TryGetValue(token, out matchedIds))
                {
                    foreach (string id in matchedIds)
                    {
                        double currentScore;
                        intentScores.TryGetValue(id, out currentScore);
                        intentScores[id] = currentScore + tokenWeight;


                        List<string> mList;
                        if (!intentMatchedTokens.TryGetValue(id, out mList))
                        {
                            mList = new List<string>();
                            intentMatchedTokens[id] = mList;
                        }
                        if (!mList.Contains(token))
                        {
                            mList.Add(token);
                        }
                    }
                }
            }


            // Prefer the longest exact bilingual trigger phrase present in the query.
            for (int length = queryTokens.Count; length >= 2; length--)
            {
                for (int start = 0; start + length <= queryTokens.Count; start++)
                {
                    string[] words = queryTokens.GetRange(start, length).ToArray();
                    ConcurrentBag<string> phraseIds;
                    if (_intentPhraseIndex.TryGetValue(string.Join(" ", words), out phraseIds))
                    {
                        foreach (string id in phraseIds)
                        {
                            double previous;
                            intentScores.TryGetValue(id, out previous);
                            intentScores[id] = previous + length * 60.0;
                        }
                    }
                }
            }

            List<RavixScoredIntentMatch> scoredIntents = new List<RavixScoredIntentMatch>();
            foreach (KeyValuePair<string, double> kvp in intentScores)
            {
                RavixIntentBlueprint bp;
                if (_intentsById.TryGetValue(kvp.Key, out bp))
                {
                    double rawScore = kvp.Value + (bp.BasePriorityWeight * 0.15);
                    double normalizedConfidence = Math.Min(99.9, 45.0 + (rawScore * 1.35));


                    RavixScoredIntentMatch match = new RavixScoredIntentMatch();
                    match.Blueprint = bp;
                    match.ConfidenceScore = normalizedConfidence;
                    match.MatchedTokens = intentMatchedTokens[kvp.Key];
                    match.ResolvedPayloadJson = ResolveMagicVariablesInPayload(bp.ReadyPayloadJson);
                    scoredIntents.Add(match);
                }
            }


            scoredIntents.Sort(delegate(RavixScoredIntentMatch a, RavixScoredIntentMatch b)
            {
                double scoreA = intentScores[a.Blueprint.IntentId] + a.Blueprint.BasePriorityWeight * 0.15;
                double scoreB = intentScores[b.Blueprint.IntentId] + b.Blueprint.BasePriorityWeight * 0.15;
                return scoreB.CompareTo(scoreA);
            });
            if (scoredIntents.Count > 0)
            {
                response.TopIntent = scoredIntents[0];
                for (int i = 1; i < Math.Min(4, scoredIntents.Count); i++)
                {
                    response.AlternativeIntents.Add(scoredIntents[i]);
                }
            }


            // 2. SCORE SMART RECIPES
            string bestRecipeId = null;
            int maxRecipeTokenHits = 0;
            Dictionary<string, int> recipeHits = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);


            for (int i = 0; i < expandedTokens.Count; i++)
            {
                ConcurrentBag<string> rIds;
                if (_recipeInvertedIndex.TryGetValue(expandedTokens[i], out rIds))
                {
                    foreach (string rId in rIds)
                    {
                        int count;
                        recipeHits.TryGetValue(rId, out count);
                        count++;
                        recipeHits[rId] = count;
                        if (count > maxRecipeTokenHits)
                        {
                            maxRecipeTokenHits = count;
                            bestRecipeId = rId;
                        }
                    }
                }
            }


            if (bestRecipeId != null && maxRecipeTokenHits >= 1)
            {
                RavixSmartRecipe matchedRec;
                if (_recipesById.TryGetValue(bestRecipeId, out matchedRec))
                {
                    response.MatchedRecipe = matchedRec;
                }
            }


            // 3. SCORE INDEXED FILES & PREMIERE BIN ASSETS
            Dictionary<string, double> assetScores = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < expandedTokens.Count; i++)
            {
                string token = expandedTokens[i];
                ConcurrentBag<string> paths;
                if (_assetInvertedIndex.TryGetValue(token, out paths))
                {
                    foreach (string path in paths)
                    {
                        RavixIndexedAsset asset;
                        if (_assetsByPath.TryGetValue(path, out asset))
                        {
                            double score;
                            assetScores.TryGetValue(path, out score);
                            score += queryTokens.Contains(token) ? 30.0 : 15.0;


                            // Boost newly created RAVIX Flow assets
                            if (string.Equals(asset.SourceOrigin, "RAVIX_FLOW", StringComparison.OrdinalIgnoreCase))
                            {
                                score += 10.0;
                            }
                            if ((DateTime.UtcNow - asset.CreatedUtc).TotalMinutes < 30)
                            {
                                score += 8.0;
                            }


                            assetScores[path] = score;
                        }
                    }
                }
            }


            List<RavixScoredAssetMatch> scoredAssets = new List<RavixScoredAssetMatch>();
            foreach (KeyValuePair<string, double> kvp in assetScores)
            {
                RavixIndexedAsset asset;
                if (_assetsByPath.TryGetValue(kvp.Key, out asset))
                {
                    RavixScoredAssetMatch am = new RavixScoredAssetMatch();
                    am.Asset = asset;
                    am.RelevanceScore = Math.Min(100.0, kvp.Value);
                    am.MatchReason = "ram_inverted_index";
                    scoredAssets.Add(am);
                }
            }


            scoredAssets.Sort((a, b) => b.RelevanceScore.CompareTo(a.RelevanceScore));
            for (int i = 0; i < Math.Min(maxAssets, scoredAssets.Count); i++)
            {
                response.MatchedAssets.Add(scoredAssets[i]);
            }


            sw.Stop();
            response.ExecutionTimeMs = sw.Elapsed.TotalMilliseconds;
            return response;
        }


        // ---------------------------------------------------------------------
        // LIVE TELEMETRY & INDEX STATUS (/ravix_index_status)
        // ---------------------------------------------------------------------


        public static string GetIndexTelemetryJson()
        {
            InitializeCore();
            StringBuilder sb = new StringBuilder(512);
            sb.Append("{");
            sb.Append("\"status\":\"ONLINE\",");
            sb.Append("\"engine\":\"RAVIX Omniscient Cortex v9.0.0\",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"registered_intents\":{0},", _intentsById.Count);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"indexed_intent_tokens\":{0},", _intentInvertedIndex.Count);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"indexed_assets_in_ram\":{0},", _assetsByPath.Count);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"registered_smart_recipes\":{0},", _recipesById.Count);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"total_queries_served\":{0},", Interlocked.Read(ref _totalQueriesHandled));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"latest_flow_asset\":\"{0}\"", RavixFastJson.Escape(GetMagicVariable("@latest_flow_asset")));
            sb.Append("}");
            return sb.ToString();
        }
    }
}
