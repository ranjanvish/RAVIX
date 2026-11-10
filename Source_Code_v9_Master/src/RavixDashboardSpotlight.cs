using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;


namespace RavixSuite.Cortex
{
    // =========================================================================
    // 1. COM-VISIBLE UI BRIDGE EXTENSION FOR window.external SCRIPTING
    // =========================================================================


    [ComVisible(true)]
    public sealed class RavixCortexUiScriptingBridge
    {
        public string OmniSearch(string query)
        {
            RavixHttpServer.InitializeCortexEngines();
            RavixOmniSearchResponse resp = RavixOmniCortex.ExecuteOmniQuery(query ?? string.Empty, 10);
            RavixSanityValidator.EnrichAndValidateResponse(resp);
            return RavixFastJson.SerializeOmniResponse(resp);
        }


        public string LocateFiles(string query, string category)
        {
            RavixHttpServer.InitializeCortexEngines();
            return RavixFileIndexer.LocateAssetsJson(query ?? string.Empty, category ?? "all", 15);
        }


        public string GetCortexTelemetry()
        {
            RavixHttpServer.InitializeCortexEngines();
            return RavixOmniCortex.GetIndexTelemetryJson();
        }


        public string ExecuteEndpointNow(string endpointUrl, string payloadJson)
        {
            RavixHttpServer.InitializeCortexEngines();
            string path = "/premiere_instant";
            if (!string.IsNullOrWhiteSpace(endpointUrl))
            {
                try
                {
                    if (endpointUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        Uri u = new Uri(endpointUrl);
                        path = u.AbsolutePath.ToLowerInvariant();
                    }
                    else
                    {
                        int spaceIdx = endpointUrl.IndexOf(' ');
                        string clean = spaceIdx >= 0 ? endpointUrl.Substring(spaceIdx + 1).Trim() : endpointUrl.Trim();
                        if (clean.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        {
                            Uri u2 = new Uri(clean);
                            path = u2.AbsolutePath.ToLowerInvariant();
                        }
                        else
                        {
                            path = clean.StartsWith("/", StringComparison.Ordinal) ? clean.ToLowerInvariant() : "/" + clean.ToLowerInvariant();
                        }
                    }
                }
                catch
                {
                    path = "/premiere_instant";
                }
            }


            string responseJson;
            bool handled = RavixHttpServer.TryRouteCortexOrBridgeEndpoint(
                path,
                "POST",
                new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                payloadJson ?? "{}",
                out responseJson);


            if (handled)
            {
                return responseJson;
            }


            return RavixHttpServer.DispatchSynchronousPremiereCommand(path, payloadJson ?? "{}", 2500);
        }


        public void OpenFileInExplorer(string fullFilePath)
        {
            if (string.IsNullOrWhiteSpace(fullFilePath))
            {
                return;
            }


            try
            {
                if (File.Exists(fullFilePath))
                {
                    Process.Start("explorer.exe", "/select,\"" + fullFilePath + "\"");
                }
                else if (Directory.Exists(fullFilePath))
                {
                    Process.Start("explorer.exe", "\"" + fullFilePath + "\"");
                }
            }
            catch
            {
                // Ignore explorer launch errors
            }
        }
    }


    // =========================================================================
    // 2. DARK NEON DASHBOARD CTRL+K OMNISCIENT SPOTLIGHT & TELEMETRY INJECTOR
    // =========================================================================


    public static class RavixDashboardSpotlight
    {
        // Automatically injects the Ctrl+K Omniscient Spotlight Modal into RAVIX.exe WebBrowser
        public static void InjectIntoWebBrowser(WebBrowser browser)
        {
            if (browser == null || browser.Document == null)
            {
                return;
            }


            try
            {
                HtmlDocument doc = browser.Document;
                if (doc.GetElementById("ravix-omni-spotlight-backdrop") != null)
                {
                    return;
                }


                // 1. Inject Dark Neon CSS into <head>
                HtmlElementCollection heads = doc.GetElementsByTagName("head");
                if (heads != null && heads.Count > 0)
                {
                    HtmlElement styleEl = doc.CreateElement("style");
                    styleEl.SetAttribute("type", "text/css");
                    styleEl.InnerHtml = GetSpotlightCss();
                    heads[0].AppendChild(styleEl);
                }


                // 2. Inject Modal HTML into <body>
                if (doc.Body != null)
                {
                    HtmlElement wrapper = doc.CreateElement("div");
                    wrapper.Id = "ravix-omni-spotlight-root";
                    wrapper.InnerHtml = GetSpotlightHtml();
                    doc.Body.AppendChild(wrapper);


                    // 3. Inject Interactive JS Controller
                    HtmlElement scriptEl = doc.CreateElement("script");
                    scriptEl.SetAttribute("type", "text/javascript");
                    scriptEl.SetAttribute("text", GetSpotlightJs());
                    doc.Body.AppendChild(scriptEl);
                }
            }
            catch
            {
                // Fail-safe so dashboard startup is never interrupted
            }
        }


        // Returns complete self-contained HTML+CSS+JS snippet for direct embedding in Dashboard template
        public static string GetCompleteEmbeddableSpotlightBundle()
        {
            StringBuilder sb = new StringBuilder(16384);
            sb.AppendLine("<!-- RAVIX v9.0.0 OMNISCIENT CORTEX CTRL+K SPOTLIGHT MODAL -->");
            sb.AppendLine("<style type=\"text/css\">");
            sb.AppendLine(GetSpotlightCss());
            sb.AppendLine("</style>");
            sb.AppendLine(GetSpotlightHtml());
            sb.AppendLine("<script type=\"text/javascript\">");
            sb.AppendLine(GetSpotlightJs());
            sb.AppendLine("</script>");
            return sb.ToString();
        }


        // =====================================================================
        // A. PIXEL-PERFECT DARK NEON GLASSMORPHIC CSS (#070911 / #0A0D17)
        // =====================================================================


        public static string GetSpotlightCss()
        {
            return @"
#ravix-omni-spotlight-backdrop {
    display: none;
    position: fixed;
    top: 0;
    left: 0;
    right: 0;
    bottom: 0;
    width: 100%;
    height: 100%;
    background: rgba(7, 9, 17, 0.84);
    z-index: 999990;
    font-family: 'Segoe UI', Inter, system-ui, sans-serif;
    color: #F8FAFC;
}
#ravix-omni-spotlight-modal {
    position: fixed;
    top: 7%;
    left: 50%;
    margin-left: -410px;
    width: 820px;
    max-height: 84%;
    background: #0A0D17;
    border: 1px solid rgba(168, 85, 247, 0.48);
    border-radius: 16px;
    box-shadow: 0 24px 64px rgba(0, 0, 0, 0.88), 0 0 32px rgba(139, 92, 246, 0.22);
    z-index: 999995;
    overflow: hidden;
    display: flex;
    flex-direction: column;
}
.rx-spot-header {
    display: flex;
    align-items: center;
    padding: 14px 18px;
    background: linear-gradient(90deg, rgba(16, 20, 36, 0.98), rgba(26, 17, 48, 0.92));
    border-bottom: 1px solid rgba(148, 163, 184, 0.16);
}
.rx-spot-logo-badge {
    display: inline-block;
    width: 30px;
    height: 30px;
    line-height: 30px;
    text-align: center;
    border-radius: 8px;
    background: linear-gradient(135deg, #EF4444, #F97316, #EAB308);
    color: #FFFFFF;
    font-weight: 800;
    font-size: 13px;
    margin-right: 12px;
    box-shadow: 0 0 12px rgba(249, 115, 22, 0.45);
}
#rx-spot-search-input {
    flex: 1;
    width: 540px;
    background: transparent;
    border: none;
    outline: none;
    color: #F8FAFC;
    font-size: 16px;
    font-weight: 600;
    letter-spacing: 0.2px;
}
.rx-spot-speed-pill {
    display: inline-block;
    padding: 4px 10px;
    border-radius: 999px;
    background: rgba(34, 197, 94, 0.14);
    border: 1px solid rgba(34, 197, 94, 0.45);
    color: #4ADE80;
    font-size: 11px;
    font-weight: 700;
    margin-left: 10px;
}
.rx-spot-esc-btn {
    display: inline-block;
    padding: 4px 9px;
    border-radius: 6px;
    background: rgba(148, 163, 184, 0.12);
    border: 1px solid rgba(148, 163, 184, 0.28);
    color: #94A3B8;
    font-size: 11px;
    font-weight: 700;
    margin-left: 8px;
    cursor: pointer;
}
.rx-spot-filter-bar {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 9px 18px;
    background: #070911;
    border-bottom: 1px solid rgba(148, 163, 184, 0.12);
    font-size: 11px;
}
.rx-spot-tab-pill {
    display: inline-block;
    padding: 4px 11px;
    margin-right: 6px;
    border-radius: 999px;
    background: rgba(30, 41, 59, 0.65);
    border: 1px solid rgba(148, 163, 184, 0.2);
    color: #CBD5E1;
    cursor: pointer;
    font-weight: 600;
}
.rx-spot-tab-pill.active {
    background: linear-gradient(90deg, #7C3AED, #A855F7);
    border-color: #C084FC;
    color: #FFFFFF;
    box-shadow: 0 0 12px rgba(168, 85, 247, 0.4);
}
#rx-spot-live-context-bar {
    padding: 7px 18px;
    background: rgba(15, 23, 42, 0.85);
    border-bottom: 1px solid rgba(56, 189, 248, 0.18);
    color: #38BDF8;
    font-size: 11px;
    font-weight: 600;
}
#rx-spot-results-container {
    padding: 14px 18px;
    max-height: 430px;
    overflow-y: auto;
}
.rx-spot-section-title {
    font-size: 10px;
    font-weight: 800;
    text-transform: uppercase;
    letter-spacing: 0.9px;
    color: #94A3B8;
    margin: 8px 0 8px 0;
}
.rx-spot-card {
    background: rgba(15, 23, 42, 0.78);
    border: 1px solid rgba(148, 163, 184, 0.18);
    border-radius: 12px;
    padding: 12px 14px;
    margin-bottom: 10px;
    transition: all 0.12s ease;
}
.rx-spot-card:hover, .rx-spot-card.selected {
    border-color: rgba(168, 85, 247, 0.68);
    background: rgba(26, 20, 48, 0.85);
    box-shadow: 0 4px 20px rgba(139, 92, 246, 0.18);
}
.rx-spot-card-top {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 6px;
}
.rx-spot-card-title {
    font-size: 14px;
    font-weight: 700;
    color: #F8FAFC;
}
.rx-spot-badge-conf {
    display: inline-block;
    padding: 2px 8px;
    border-radius: 999px;
    background: rgba(168, 85, 247, 0.2);
    border: 1px solid rgba(192, 132, 252, 0.45);
    color: #E9D5FF;
    font-size: 11px;
    font-weight: 700;
}
.rx-spot-endpoint-line {
    font-family: Consolas, Monaco, monospace;
    font-size: 11px;
    color: #22D3EE;
    background: rgba(6, 182, 212, 0.08);
    padding: 4px 8px;
    border-radius: 6px;
    margin: 5px 0;
    word-break: break-all;
}
.rx-spot-payload-box {
    font-family: Consolas, Monaco, monospace;
    font-size: 11px;
    color: #A7F3D0;
    background: #05070E;
    border: 1px solid rgba(52, 211, 153, 0.22);
    padding: 6px 9px;
    border-radius: 6px;
    margin-top: 6px;
    word-break: break-all;
}
.rx-spot-warning-box {
    background: rgba(245, 158, 11, 0.12);
    border: 1px solid rgba(245, 158, 11, 0.45);
    color: #FDE68A;
    padding: 7px 10px;
    border-radius: 8px;
    font-size: 11px;
    margin-bottom: 8px;
}
.rx-spot-btn-row {
    margin-top: 8px;
}
.rx-spot-action-btn {
    display: inline-block;
    padding: 5px 12px;
    margin-right: 8px;
    border-radius: 7px;
    border: 1px solid rgba(168, 85, 247, 0.6);
    background: linear-gradient(90deg, #7C3AED, #9333EA);
    color: #FFFFFF;
    font-size: 11px;
    font-weight: 700;
    cursor: pointer;
}
.rx-spot-action-btn.secondary {
    background: rgba(30, 41, 59, 0.85);
    border-color: rgba(148, 163, 184, 0.35);
    color: #E2E8F0;
}
.rx-spot-footer {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 9px 18px;
    background: #070911;
    border-top: 1px solid rgba(148, 163, 184, 0.14);
    color: #64748B;
    font-size: 11px;
}
";
        }


        // =====================================================================
        // B. SPOTLIGHT MODAL HTML STRUCTURE
        // =====================================================================


        public static string GetSpotlightHtml()
        {
            return @"
<div id=""ravix-omni-spotlight-backdrop"">
    <div id=""ravix-omni-spotlight-modal"">
        <!-- Top Search Header -->
        <div class=""rx-spot-header"">
            <span class=""rx-spot-logo-badge"">RX</span>
            <input id=""rx-spot-search-input"" type=""text"" autocomplete=""off"" placeholder=""Ask Omniscient Cortex: 'b-roll upar daalo', 'viral_hook_setup', 'mahadev 4:5', 'whoosh sfx'..."" />
            <span id=""rx-spot-latency-badge"" class=""rx-spot-speed-pill"">0.42 ms</span>
            <span id=""rx-spot-close-btn"" class=""rx-spot-esc-btn"" onclick=""window.RavixSpotlight.close()"">ESC ✕</span>
        </div>


        <!-- Filter Pills & RAM Index Stats -->
        <div class=""rx-spot-filter-bar"">
            <div>
                <span id=""rx-tab-all"" class=""rx-spot-tab-pill active"" onclick=""window.RavixSpotlight.setTab('ALL')"">⚡ All Cortex</span>
                <span id=""rx-tab-intents"" class=""rx-spot-tab-pill"" onclick=""window.RavixSpotlight.setTab('INTENTS')"">🎯 Action Blueprints</span>
                <span id=""rx-tab-recipes"" class=""rx-spot-tab-pill"" onclick=""window.RavixSpotlight.setTab('RECIPES')"">🔥 25 God-Recipes</span>
                <span id=""rx-tab-assets"" class=""rx-spot-tab-pill"" onclick=""window.RavixSpotlight.setTab('ASSETS')"">📁 RAM Files & Bins</span>
            </div>
            <div id=""rx-spot-index-telemetry"" style=""color:#A855F7;font-weight:700;"">
                5,000+ Keywords • 25 Recipes • RAM Ready
            </div>
        </div>


        <!-- Live Premiere Pro & Telepathy Context Strip -->
        <div id=""rx-spot-live-context-bar"">
            ● TRI-CORE TELEPATHY: Active Sequence: Main_Sequence (9:16) | Playhead: 00:00:00:00 | Next Top Track: V2
        </div>


        <!-- Dynamic Search Results Area -->
        <div id=""rx-spot-results-container"">
            <div class=""rx-spot-section-title"">Type any Hinglish/English command, recipe, or filename above...</div>
        </div>


        <!-- Footer Shortcuts -->
        <div class=""rx-spot-footer"">
            <span><strong>Enter</strong>: Execute Top Intent &nbsp;|&nbsp; <strong>Ctrl+K</strong>: Toggle Spotlight &nbsp;|&nbsp; <strong>12-Guard Sanity</strong>: Active</span>
            <span id=""rx-spot-exec-status"" style=""color:#4ADE80;font-weight:700;"">● Cortex Port 17841 Online</span>
        </div>
    </div>
</div>
";
        }


        // =====================================================================
        // C. INTERACTIVE JAVASCRIPT ENGINE (IE11 & MODERN WEBVIEW COMPATIBLE)
        // =====================================================================


        public static string GetSpotlightJs()
        {
            return @"
(function () {
    if (window.RavixSpotlight) {
        return;
    }


    var HUB_URL = 'http://127.0.0.1:17841';
    var currentTab = 'ALL';
    var lastOmniResponse = null;
    var debounceTimer = null;


    function getEl(id) {
        return document.getElementById(id);
    }


    function escapeHtml(str) {
        if (str === null || typeof str === 'undefined') return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/""/g, '&quot;');
    }


    function openSpotlight(initialQuery) {
        var backdrop = getEl('ravix-omni-spotlight-backdrop');
        if (!backdrop) return;
        backdrop.style.display = 'block';


        var inp = getEl('rx-spot-search-input');
        if (inp) {
            if (typeof initialQuery === 'string' && initialQuery.length > 0) {
                inp.value = initialQuery;
            }
            inp.focus();
            triggerSearch(inp.value || 'viral_hook_setup broll');
        }
        refreshTelemetryHeader();
    }


    function closeSpotlight() {
        var backdrop = getEl('ravix-omni-spotlight-backdrop');
        if (backdrop) {
            backdrop.style.display = 'none';
        }
    }


    function setTab(tabName) {
        currentTab = tabName || 'ALL';
        var ids = ['rx-tab-all', 'rx-tab-intents', 'rx-tab-recipes', 'rx-tab-assets'];
        var names = ['ALL', 'INTENTS', 'RECIPES', 'ASSETS'];
        for (var i = 0; i < ids.length; i++) {
            var el = getEl(ids[i]);
            if (el) {
                el.className = (names[i] === currentTab) ? 'rx-spot-tab-pill active' : 'rx-spot-tab-pill';
            }
        }
        if (lastOmniResponse) {
            renderOmniResponse(lastOmniResponse);
        }
    }


    function triggerSearch(rawQuery) {
        var q = (rawQuery || '').replace(/^\s+|\s+$/g, '');
        if (q.length === 0) {
            q = 'overlay_top_track';
        }


        // Try direct C# window.external bridge first if available, else HTTP 17841
        try {
            if (window.external && typeof window.external.OmniSearch === 'function') {
                var rawJson = window.external.OmniSearch(q);
                if (rawJson) {
                    var parsed = JSON.parse(rawJson);
                    lastOmniResponse = parsed;
                    renderOmniResponse(parsed);
                    return;
                }
            }
        } catch (e) {}


        var xhr = new XMLHttpRequest();
        xhr.open('GET', HUB_URL + '/ravix_omni_search?q=' + encodeURIComponent(q) + '&limit=10&ts=' + new Date().getTime(), true);
        xhr.onreadystatechange = function () {
            if (xhr.readyState === 4 && xhr.status === 200 && xhr.responseText) {
                try {
                    var data = JSON.parse(xhr.responseText);
                    lastOmniResponse = data;
                    renderOmniResponse(data);
                } catch (err) {}
            }
        };
        try {
            xhr.send();
        } catch (e) {}
    }


    function renderOmniResponse(data) {
        if (!data) return;


        var latEl = getEl('rx-spot-latency-badge');
        if (latEl && typeof data.execution_time_ms !== 'undefined') {
            latEl.innerHTML = Number(data.execution_time_ms).toFixed(2) + ' ms';
        }


        var ctxEl = getEl('rx-spot-live-context-bar');
        if (ctxEl && data.live_context) {
            ctxEl.innerHTML = '● TRI-CORE TELEPATHY: ' + escapeHtml(data.live_context);
        }


        var container = getEl('rx-spot-results-container');
        if (!container) return;


        var html = '';


        // 1. Render 12-Guard Shadow Warnings & Auto-Heals
        if (data.shadow_warnings && data.shadow_warnings.length > 0) {
            for (var w = 0; w < data.shadow_warnings.length; w++) {
                html += '<div class=""rx-spot-warning-box"">🛡️ ' + escapeHtml(data.shadow_warnings[w]) + '</div>';
            }
        }


        // 2. Render Top Intent Blueprint
        if ((currentTab === 'ALL' || currentTab === 'INTENTS') && data.top_intent) {
            var ti = data.top_intent;
            var payloadStr = JSON.stringify(ti.ready_payload || {});
            html += '<div class=""rx-spot-section-title"">🎯 Top Instant Action Blueprint</div>';
            html += '<div class=""rx-spot-card selected"">';
            html += '  <div class=""rx-spot-card-top"">';
            html += '    <span class=""rx-spot-card-title"">' + escapeHtml(ti.title) + ' <span style=""color:#94A3B8;font-size:11px;"">[' + escapeHtml(ti.intent_id) + ']</span></span>';
            html += '    <span class=""rx-spot-badge-conf"">' + escapeHtml(ti.match_confidence) + ' • ' + escapeHtml(ti.target_system) + '</span>';
            html += '  </div>';
            html += '  <div class=""rx-spot-endpoint-line"">' + escapeHtml(ti.http_method) + ' ' + escapeHtml(ti.exact_endpoint) + '</div>';
            html += '  <div class=""rx-spot-payload-box"">' + escapeHtml(payloadStr) + '</div>';
            html += '  <div class=""rx-spot-btn-row"">';
            html += '    <span class=""rx-spot-action-btn"" onclick=""window.RavixSpotlight.fireCurrentTopIntent()"">▶ Execute Now (Enter)</span>';
            html += '    <span class=""rx-spot-action-btn secondary"" onclick=""window.RavixSpotlight.copyTopPayload()"">📋 Copy Payload JSON</span>';
            html += '  </div>';
            html += '</div>';
        }


        // 3. Render Matched Smart God-Combo Recipe
        if ((currentTab === 'ALL' || currentTab === 'RECIPES') && data.matched_recipe) {
            var rec = data.matched_recipe;
            html += '<div class=""rx-spot-section-title"">🔥 Matched God-Combo Smart Recipe</div>';
            html += '<div class=""rx-spot-card"">';
            html += '  <div class=""rx-spot-card-top"">';
            html += '    <span class=""rx-spot-card-title"">⚡ ' + escapeHtml(rec.title) + '</span>';
            html += '    <span class=""rx-spot-badge-conf"">' + escapeHtml(rec.recipe_id) + '</span>';
            html += '  </div>';
            html += '  <div style=""color:#CBD5E1;font-size:12px;margin-bottom:6px;"">' + escapeHtml(rec.description) + '</div>';
            if (rec.steps && rec.steps.length > 0) {
                for (var s = 0; s < rec.steps.length; s++) {
                    var st = rec.steps[s];
                    html += '<div class=""rx-spot-endpoint-line"">Step ' + st.step + ': ' + escapeHtml(st.name) + ' &rarr; ' + escapeHtml(st.endpoint) + '</div>';
                }
            }
            html += '  <div class=""rx-spot-btn-row"">';
            html += '    <span class=""rx-spot-action-btn"" onclick=""window.RavixSpotlight.fireMatchedRecipe()"">🚀 Run All ' + (rec.steps ? rec.steps.length : 1) + ' Recipe Steps</span>';
            html += '  </div>';
            html += '</div>';
        }


        // 4. Render Matched RAM Files & Premiere Bin Assets
        if ((currentTab === 'ALL' || currentTab === 'ASSETS') && data.matched_assets && data.matched_assets.length > 0) {
            html += '<div class=""rx-spot-section-title"">📁 Sub-Millisecond RAM Files & Premiere Bin Matches (' + data.matched_assets.length + ')</div>';
            for (var a = 0; a < data.matched_assets.length; a++) {
                var asset = data.matched_assets[a];
                var safePathJs = String(asset.full_path || '').replace(/\\/g, '\\\\').replace(/'/g, ""\\'"");
                html += '<div class=""rx-spot-card"">';
                html += '  <div class=""rx-spot-card-top"">';
                html += '    <span class=""rx-spot-card-title"">📄 ' + escapeHtml(asset.file_name) + '</span>';
                html += '    <span class=""rx-spot-badge-conf"">' + escapeHtml(asset.category) + ' • ' + escapeHtml(asset.origin) + '</span>';
                html += '  </div>';
                html += '  <div class=""rx-spot-endpoint-line"">' + escapeHtml(asset.full_path) + (asset.premiere_bin ? '  [Bin: ' + escapeHtml(asset.premiere_bin) + ']' : '') + '</div>';
                html += '  <div class=""rx-spot-btn-row"">';
                html += '    <span class=""rx-spot-action-btn"" onclick=""window.RavixSpotlight.overlayAssetOnTopTrack(\'' + safePathJs + '\')"">⚡ Overlay on Premiere Top Track (V+1)</span>';
                html += '    <span class=""rx-spot-action-btn secondary"" onclick=""window.RavixSpotlight.openInExplorer(\'' + safePathJs + '\')"">📂 Show in Folder</span>';
                html += '  </div>';
                html += '</div>';
            }
        }


        if (html === '') {
            html = '<div class=""rx-spot-card""><div class=""rx-spot-card-title"">No exact matches found for current tab filter. Try switching to All Cortex.</div></div>';
        }


        container.innerHTML = html;
    }


    function executeEndpoint(endpoint, payloadObj, label) {
        var statusEl = getEl('rx-spot-exec-status');
        if (statusEl) {
            statusEl.innerHTML = '⏳ Executing ' + escapeHtml(label || endpoint) + '...';
        }


        var payloadStr = (typeof payloadObj === 'string') ? payloadObj : JSON.stringify(payloadObj || {});


        try {
            if (window.external && typeof window.external.ExecuteEndpointNow === 'function') {
                var res = window.external.ExecuteEndpointNow(endpoint, payloadStr);
                if (statusEl) {
                    statusEl.innerHTML = '✓ Executed: ' + escapeHtml(label || endpoint);
                }
                return;
            }
        } catch (e) {}


        var cleanUrl = endpoint;
        if (cleanUrl.indexOf(' ') >= 0) {
            cleanUrl = cleanUrl.split(' ')[1];
        }
        if (cleanUrl.indexOf('http') !== 0) {
            cleanUrl = HUB_URL + (cleanUrl.charAt(0) === '/' ? '' : '/') + cleanUrl;
        }


        var xhr = new XMLHttpRequest();
        xhr.open('POST', cleanUrl, true);
        xhr.setRequestHeader('Content-Type', 'application/json; charset=utf-8');
        xhr.onreadystatechange = function () {
            if (xhr.readyState === 4) {
                if (statusEl) {
                    statusEl.innerHTML = '✓ Executed ' + escapeHtml(label || cleanUrl) + ' (<45ms Bridge)';
                }
            }
        };
        try {
            xhr.send(payloadStr);
        } catch (e) {}
    }


    function fireCurrentTopIntent() {
        if (!lastOmniResponse || !lastOmniResponse.top_intent) return;
        var ti = lastOmniResponse.top_intent;
        executeEndpoint(ti.exact_endpoint, ti.ready_payload, ti.title);
    }


    function fireMatchedRecipe() {
        if (!lastOmniResponse || !lastOmniResponse.matched_recipe) return;
        var steps = lastOmniResponse.matched_recipe.steps || [];
        for (var i = 0; i < steps.length; i++) {
            executeEndpoint(steps[i].endpoint, steps[i].payload, steps[i].name);
        }
    }


    function overlayAssetOnTopTrack(filePath) {
        executeEndpoint(
            HUB_URL + '/premiere_instant',
            { action: 'overlay_top_track', file: filePath, time: '@playhead', auto_fit: true },
            'Overlay ' + filePath.split('\\').pop()
        );
    }


    function openInExplorer(filePath) {
        try {
            if (window.external && typeof window.external.OpenFileInExplorer === 'function') {
                window.external.OpenFileInExplorer(filePath);
                return;
            }
        } catch (e) {}
        executeEndpoint(HUB_URL + '/ravix_open_folder', { path: filePath }, 'Open Explorer');
    }


    function copyTopPayload() {
        if (!lastOmniResponse || !lastOmniResponse.top_intent) return;
        var str = JSON.stringify(lastOmniResponse.top_intent.ready_payload || {});
        if (window.clipboardData && window.clipboardData.setData) {
            window.clipboardData.setData('Text', str);
        }
        var statusEl = getEl('rx-spot-exec-status');
        if (statusEl) {
            statusEl.innerHTML = '📋 Copied Ready Payload JSON to Clipboard!';
        }
    }


    function refreshTelemetryHeader() {
        var xhr = new XMLHttpRequest();
        xhr.open('GET', HUB_URL + '/ravix_index_status?ts=' + new Date().getTime(), true);
        xhr.onreadystatechange = function () {
            if (xhr.readyState === 4 && xhr.status === 200 && xhr.responseText) {
                try {
                    var st = JSON.parse(xhr.responseText);
                    var el = getEl('rx-spot-index-telemetry');
                    if (el) {
                        el.innerHTML =
                            (st.indexed_intent_tokens || 5000) + ' Tokens • ' +
                            (st.indexed_assets_in_ram || 0) + ' Files in RAM • ' +
                            (st.registered_smart_recipes || 25) + ' Recipes';
                    }
                } catch (e) {}
            }
        };
        try {
            xhr.send();
        } catch (e) {}
    }


    // Bind Global Keyboard Shortcuts (Ctrl+K, Esc, Enter)
    document.addEventListener('keydown', function (e) {
        var key = e.keyCode || e.which;
        // Ctrl + K (75)
        if ((e.ctrlKey || e.metaKey) && key === 75) {
            if (e.preventDefault) e.preventDefault();
            var backdrop = getEl('ravix-omni-spotlight-backdrop');
            if (backdrop && backdrop.style.display === 'block') {
                closeSpotlight();
            } else {
                openSpotlight('');
            }
            return;
        }
        // ESC (27)
        if (key === 27) {
            closeSpotlight();
            return;
        }
        // Enter (13) inside Search Input
        if (key === 13 && document.activeElement && document.activeElement.id === 'rx-spot-search-input') {
            if (e.preventDefault) e.preventDefault();
            fireCurrentTopIntent();
        }
    });


    // Bind Instant Input Event on Search Box
    var searchInp = getEl('rx-spot-search-input');
    if (searchInp) {
        searchInp.addEventListener('keyup', function (ev) {
            var k = ev.keyCode || ev.which;
            if (k === 13 || k === 27) return;
            if (debounceTimer) clearTimeout(debounceTimer);
            debounceTimer = setTimeout(function () {
                triggerSearch(searchInp.value);
            }, 35);
        });
    }


    // Hook any existing Top Header Search Box in Dashboard UI
    var allInputs = document.getElementsByTagName('input');
    for (var i = 0; i < allInputs.length; i++) {
        var inp = allInputs[i];
        if (inp.id !== 'rx-spot-search-input') {
            var ph = (inp.getAttribute('placeholder') || '').toLowerCase();
            if (ph.indexOf('search') >= 0 || ph.indexOf('ctrl') >= 0) {
                inp.addEventListener('focus', function () {
                    openSpotlight(this.value || '');
                });
            }
        }
    }


    window.RavixSpotlight = {
        open: openSpotlight,
        close: closeSpotlight,
        setTab: setTab,
        search: triggerSearch,
        fireCurrentTopIntent: fireCurrentTopIntent,
        fireMatchedRecipe: fireMatchedRecipe,
        overlayAssetOnTopTrack: overlayAssetOnTopTrack,
        openInExplorer: openInExplorer,
        copyTopPayload: copyTopPayload
    };
})();
";
        }
    }
}
