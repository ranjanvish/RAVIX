// ============================================================================
// SUB-SYSTEM [10/10]: C# SEQUENCE-AWARE CALLOUT PRE-RENDERER (.NET 4.0)
// Reads live Sequence Width x Height before rendering the GDI+ Callout PNG
// ============================================================================
using System;
using System.IO;
using System.Text.RegularExpressions;


public static class PremiereSequenceAwareCalloutDispatcher
{
    public static void ResolveActiveSequenceDimensions(out int seqWidth, out int seqHeight)
    {
        seqWidth = 1080;
        seqHeight = 1920;


        string eyeJson = PremiereInstantSyncBridge.LatestPremiereEyeJson ?? "";
        if (string.IsNullOrEmpty(eyeJson) || eyeJson.IndexOf("\"width\"") == -1)
        {
            // Fetch live sequence dimensions synchronously in <120ms if not yet cached
            PremiereInstantSyncBridge.ExecuteJsxSynchronously("PremiereGodV7.scanLiveEye()", "auto_eye_for_callout", 0, 1500);
            eyeJson = PremiereInstantSyncBridge.LatestPremiereEyeJson ?? "";
        }


        Match mw = Regex.Match(eyeJson, "\"width\"\\s*:\\s*(\\d+)");
        Match mh = Regex.Match(eyeJson, "\"height\"\\s*:\\s*(\\d+)");
        if (mw.Success && mh.Success)
        {
            int w, h;
            if (int.TryParse(mw.Groups[1].Value, out w) && int.TryParse(mh.Groups[1].Value, out h) && w >= 100 && h >= 100)
            {
                seqWidth = w;
                seqHeight = h;
            }
        }
    }


    // Complete 1-Call Synchronous Handler for POST /premiere_callout
    public static string CreateAndInsertCalloutSynchronously(
        string text,
        string boxColorHex,
        string textColorHex,
        string alignment,
        double startSec,
        double durationSec,
        string animatePreset,
        int requestedWidth,
        int requestedHeight,
        int requestedFontSize)
    {
        int canvasW = requestedWidth;
        int canvasH = requestedHeight;
        if (canvasW <= 0 || canvasH <= 0)
        {
            ResolveActiveSequenceDimensions(out canvasW, out canvasH);
        }


        string calloutsDir = Path.Combine(RAVIX.HubServer.SaveFolder, "AI_Callouts");
        if (!Directory.Exists(calloutsDir))
            Directory.CreateDirectory(calloutsDir);


        string safeSlug = Regex.Replace(text ?? "Callout", @"[^a-zA-Z0-9_\-]+", "_").Trim('_');
        if (safeSlug.Length > 28) safeSlug = safeSlug.Substring(0, 28);
        if (string.IsNullOrEmpty(safeSlug)) safeSlug = "Callout";


        string pngPath = Path.Combine(calloutsDir, "Callout_" + safeSlug + "_" + canvasW + "x" + canvasH + "_" + DateTime.Now.ToString("HHmmssfff") + ".png");


        RAVIX.PremiereCalloutBadgeGenerator.GenerateStyledCalloutPng(
            text,
            boxColorHex,
            textColorHex,
            alignment,
            canvasW,
            canvasH,
            requestedFontSize,
            pngPath
        );


        string escapedPath = pngPath.Replace("\\", "\\\\").Replace("'", "\\'");
        string startArg = startSec >= 0 ? startSec.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null";
        string durArg = (durationSec > 0 ? durationSec : 4.0).ToString(System.Globalization.CultureInfo.InvariantCulture);
        string animArg = string.IsNullOrEmpty(animatePreset) ? "slide_up_pop" : animatePreset;


        string jsxCall = "PremiereGodV7.insertStyledCalloutFile('" + escapedPath + "', " + startArg + ", " + durArg + ", '" + animArg + "')";
        return PremiereInstantSyncBridge.ExecuteJsxSynchronously(jsxCall, "insert_styled_callout", 0, 4000);
    }
}