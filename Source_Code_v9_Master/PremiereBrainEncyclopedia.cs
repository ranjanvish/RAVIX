// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MATRIX ENCYCLOPEDIA — PART 1 OF 2: PILLARS [1/10] TO [5/10] (.NET 4.0)
// Zero Truncation | Every Panel, Tick Formula, Vanilla DOM, QE DOM & Coordinate Rule
// ============================================================================
using System;
using System.Text;


public static partial class PremiereBrainEncyclopedia
{
    public static void AppendPillars1To5(StringBuilder sb, string topic)
    {
        // ====================================================================
        // PILLAR [1/10]: COMPLETE PREMIERE PRO 24.4.1 UI, PANELS, TRACK HEADERS
        // & INTERNAL WORKSPACE ARCHITECTURE
        // ====================================================================
        if (topic == "all" || topic.Contains("1") || topic.Contains("ui") || topic.Contains("panel") || topic.Contains("workspace"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 1/10]: COMPLETE PREMIERE PRO 24.4.1 UI, PANELS & WORKSPACE ARCHITECTURE");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. PROJECT PANEL (Bins, Media Containers, NodeIDs & Asset Hierarchy):");
            sb.AppendLine("   - Root Object: app.project.rootItem (ProjectItem of type ROOT = 4).");
            sb.AppendLine("   - ProjectItem Types Enum (ProjectItemType):");
            sb.AppendLine("     * ProjectItemType.CLIP = 1 (Video, Audio, Image, Sequence, Graphic, Synthetic Matte)");
            sb.AppendLine("     * ProjectItemType.BIN  = 2 (Folder container inside Project Panel)");
            sb.AppendLine("     * ProjectItemType.FILE = 3 (External file reference)");
            sb.AppendLine("     * ProjectItemType.ROOT = 4 (The top-level root container of the .prproj)");
            sb.AppendLine("   - Color Labels (0..15 in Project Panel & Timeline):");
            sb.AppendLine("     * 0=Violet, 1=Iris, 2=Caribbean, 3=Lavender, 4=Cerulean, 5=Forest, 6=Rose, 7=Mango,");
            sb.AppendLine("     * 8=Purple, 9=Blue, 10=Teal, 11=Magenta, 12=Tan, 13=Green, 14=Brown, 15=Yellow.");
            sb.AppendLine("   - Standard Bins Used by RAVIX:");
            sb.AppendLine("     * 'AI analyze'        -> User-created Bin holding 20-50 raw documentary footages & character folders.");
            sb.AppendLine("     * 'AI_Callouts'       -> Auto-created Bin storing GDI+ 4K/1080p styled callout PNGs ('Ranjan Vishwakarma').");
            sb.AppendLine("     * 'Clipboard_Imports' -> Auto-created Bin storing direct Ctrl+C clipboard pasted images/files.");
            sb.AppendLine("     * 'AI_3Layer_Comps'   -> Auto-created Bin storing solid backdrops, text layers & cutout subject PNGs.");
            sb.AppendLine("     * 'AI_Imports'        -> General auto-imported media assets.");
            sb.AppendLine("");
            sb.AppendLine("2. SOURCE MONITOR vs PROGRAM MONITOR (Dual-Monitor Editing Paradigm):");
            sb.AppendLine("   - Source Monitor:");
            sb.AppendLine("     * Inspects raw ProjectItems from Bins BEFORE timeline insertion.");
            sb.AppendLine("     * Holds Source In Point (I) and Source Out Point (O): projectItem.setInPoint(ticksStr, 4) & setOutPoint(ticksStr, 4).");
            sb.AppendLine("     * MediaType 4 = Video+Audio, 1 = Video Only, 2 = Audio Only.");
            sb.AppendLine("     * Setting Source In/Out allows extracting a precise 2.5s subclip out of a 20-minute raw video with zero disk duplication!");
            sb.AppendLine("   - Program Monitor:");
            sb.AppendLine("     * Renders the live composite of app.project.activeSequence at the Playhead (CTI: Current Time Indicator).");
            sb.AppendLine("     * Z-Order Visibility Rule: Video tracks render strictly bottom-to-top (V1 -> V2 -> V3 -> V4...).");
            sb.AppendLine("     * Whatever unmuted clip occupies the highest video track index overlapping CTI is the 'visibleClipUnderPlayhead'.");
            sb.AppendLine("     * CRITICAL IMPLICATION: If main video is on V2 and V1 is empty at CTI, anything placed on V1 is 100% HIDDEN behind V2!");
            sb.AppendLine("");
            sb.AppendLine("3. TIMELINE PANEL (Track Headers, Patching, Targeting, Sync Lock & Track Lock):");
            sb.AppendLine("   - Video Tracks Collection: seq.videoTracks[0 .. numTracks-1] -> UI names V1, V2, V3, V4...");
            sb.AppendLine("   - Audio Tracks Collection: seq.audioTracks[0 .. numTracks-1] -> UI names A1, A2, A3, A4...");
            sb.AppendLine("   - Track Header Controls:");
            sb.AppendLine("     * Eye Icon (Toggle Track Output / Mute Video): track.isMuted() -> bool, track.setMute(1 = hidden/muted, 0 = visible/unmuted).");
            sb.AppendLine("     * Lock Icon (Track Lock): Prevents any edits, razor cuts, or ripple shifts on that track.");
            sb.AppendLine("     * Source Patching (Left V1/A1 badges): Dictates which tracks receive source video/audio during manual insert/overwrite.");
            sb.AppendLine("     * Track Targeting (Right V1/V2/A1/A2 badges): Dictates which tracks respond to copy/paste and navigation shortcuts.");
            sb.AppendLine("     * NOTE: ExtendScript track.insertClip(projectItem, ticks) bypasses manual UI track patching and inserts directly onto the specified Track object!");
            sb.AppendLine("");
            sb.AppendLine("4. EFFECT CONTROLS PANEL (Intrinsic vs Applied Components):");
            sb.AppendLine("   - Every Video TrackItem (Clip) on the timeline automatically contains 3 Intrinsic Components:");
            sb.AppendLine("     * Component[0]: 'Opacity' (MatchName: 'AE.ADBE Opacity') -> Properties: 'Opacity' (0..100%), 'Blend Mode'.");
            sb.AppendLine("     * Component[1]: 'Motion'  (MatchName: 'AE.ADBE Motion')  -> Properties: 'Position', 'Scale', 'Scale Width', 'Uniform Scale', 'Rotation', 'Anchor Point', 'Anti-flicker Filter'.");
            sb.AppendLine("     * Component[2]: 'Time Remapping' -> Controls variable speed keyframes.");
            sb.AppendLine("   - Every Audio TrackItem (Clip) automatically contains Intrinsic Components:");
            sb.AppendLine("     * 'Volume' (MatchName: 'AE.ADBE Volume') -> Properties: 'Bypass', 'Level' (linear gain ratio where 0.177828 = 0.0 dB).");
            sb.AppendLine("     * 'Channel Volume' & 'Panner' (Balance -100 Left to +100 Right).");
            sb.AppendLine("   - Applied Effects (from Effects Panel) append to clip.components[2..N] in the exact order they are added via QE DOM.");
        }


        // ====================================================================
        // PILLAR [2/10]: MASTER TIME, TICKS (254016000000), TIMECODE, AUDIO
        // SAMPLES & INTERNAL vs TIMELINE KEYFRAME OFFSET MATHEMATICS
        // ====================================================================
        if (topic == "all" || topic.Contains("2") || topic.Contains("time") || topic.Contains("tick") || topic.Contains("math") || topic.Contains("fps"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 2/10]: MASTER TIME, TICKS, TIMECODE & KEYFRAME OFFSET MATHEMATICS");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. THE UNIVERSAL PREMIERE PRO TICKS CONSTANT:");
            sb.AppendLine("   - Premiere Pro internally measures all time in 'Ticks' (1/254,016,000,000th of a second).");
            sb.AppendLine("   - Why 254,016,000,000? Because it is the least common multiple of all film/video frame rates");
            sb.AppendLine("     (24, 25, 30, 50, 60, 23.976, 29.97, 59.94) AND all professional audio sample rates (44100 Hz, 48000 Hz, 96000 Hz)!");
            sb.AppendLine("   - EXACT CONSTANT: TICKS_PER_SECOND = 254016000000;");
            sb.AppendLine("   - Conversion Formulas:");
            sb.AppendLine("     * Seconds to Ticks String: String(Math.round(seconds * 254016000000))");
            sb.AppendLine("     * Ticks String to Seconds: parseFloat(ticksStr) / 254016000000.0");
            sb.AppendLine("     * Milliseconds to Ticks  : String(Math.round(ms * 254016000))");
            sb.AppendLine("");
            sb.AppendLine("2. EXACT TICKS PER FRAME BY SEQUENCE FRAME RATE (videoFrameRate):");
            sb.AppendLine("   - 23.976 fps (24000/1001 NTSC Film) : 10,594,584,000 ticks/frame (0.0417083s)");
            sb.AppendLine("   - 24.000 fps (True Cinema)          : 10,584,000,000 ticks/frame (0.0416667s)");
            sb.AppendLine("   - 25.000 fps (PAL Broadcast)        : 10,160,640,000 ticks/frame (0.0400000s)");
            sb.AppendLine("   - 29.970 fps (30000/1001 NTSC)      :  8,475,667,200 ticks/frame (0.0333667s)");
            sb.AppendLine("   - 30.000 fps (Digital/Mobile/Shorts):  8,467,200,000 ticks/frame (0.0333333s)");
            sb.AppendLine("   - 50.000 fps (PAL High Frame Rate)  :  5,080,320,000 ticks/frame (0.0200000s)");
            sb.AppendLine("   - 59.940 fps (60000/1001 NTSC HFR)  :  4,237,833,600 ticks/frame (0.0166833s)");
            sb.AppendLine("   - 60.000 fps (Smooth Web/Gaming)    :  4,233,600,000 ticks/frame (0.0166667s)");
            sb.AppendLine("   - Audio Sample Ticks: 48,000 Hz = 5,292,000 ticks/sample | 44,100 Hz = 5,760,000 ticks/sample.");
            sb.AppendLine("");
            sb.AppendLine("3. TIMELINE TIME vs CLIP INTERNAL SOURCE TIME (THE #1 KEYFRAME BUG IN PREMIERE!):");
            sb.AppendLine("   - Every TrackItem (clip) on the timeline has 4 distinct Time objects:");
            sb.AppendLine("     * clip.start    : Sequence timeline timestamp where the clip begins (e.g. 20.2s on timeline).");
            sb.AppendLine("     * clip.end      : Sequence timeline timestamp where the clip ends   (e.g. 24.2s on timeline).");
            sb.AppendLine("     * clip.inPoint  : Internal timestamp inside the raw media file where trim starts (e.g. 0.0s for a still PNG, or 125.0s for a subclip).");
            sb.AppendLine("     * clip.outPoint : Internal timestamp inside the raw media file where trim ends.");
            sb.AppendLine("     * clip.duration : Equal to (clip.end - clip.start).");
            sb.AppendLine("   - CRITICAL KEYFRAME LAW:");
            sb.AppendLine("     * ComponentParam.addKey(ticks) and ComponentParam.setValueAtKey(ticks, value, true) NEVER use sequence timeline ticks!");
            sb.AppendLine("     * They ALWAYS require CLIP INTERNAL SOURCE TICKS (relative to clip.inPoint.ticks)!");
            sb.AppendLine("     * If a clip is placed at timeline 20.2s..24.2s and has clip.inPoint = 0.0s, its first keyframe is at 0 ticks (clip.inPoint.ticks), NOT 20.2s!");
            sb.AppendLine("     * Universal Conversion Formula (Sequence Seconds -> Clip Internal Ticks):");
            sb.AppendLine("       var offsetFromClipStartSec = Math.max(0, targetSequenceSec - ticksToSeconds(clip.start.ticks));");
            sb.AppendLine("       var internalMediaSec = ticksToSeconds(clip.inPoint.ticks) + offsetFromClipStartSec;");
            sb.AppendLine("       var keyframeTicks = secondsToTicks(internalMediaSec);");
        }


        // ====================================================================
        // PILLAR [3/10]: COMPLETE VANILLA EXTENDSCRIPT DOM BIBLE (app.*)
        // ====================================================================
        if (topic == "all" || topic.Contains("3") || topic.Contains("dom") || topic.Contains("vanilla") || topic.Contains("extendscript"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 3/10]: COMPLETE VANILLA EXTENDSCRIPT DOM BIBLE (app.* OBJECT HIERARCHY)");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. GLOBAL & APPLICATION OBJECT (app):");
            sb.AppendLine("   - app.version -> Version string (24.4.1).");
            sb.AppendLine("   - app.project -> Active Project object.");
            sb.AppendLine("   - app.enableQE() -> Unlocks the Quality Engineering (qe.*) DOM.");
            sb.AppendLine("   - app.setSDKEventMessage(msg, 'info'|'warning'|'error') -> Logs message to Premiere Events panel.");
            sb.AppendLine("");
            sb.AppendLine("2. PROJECT OBJECT (app.project):");
            sb.AppendLine("   - Properties: .name (e.g. 'FramePilot QA.prproj'), .path (full disk path), .documentID, .rootItem, .activeSequence, .sequences (SequenceCollection).");
            sb.AppendLine("   - app.project.importFiles(arrayOfFilePaths, suppressUI, targetBinProjectItem, importAsNumberedStills):");
            sb.AppendLine("     * Always pass suppressUI = true and importAsNumberedStills = false so no modal dialog blocks automation!");
            sb.AppendLine("   - app.project.save() -> Saves active project in-place immediately.");
            sb.AppendLine("   - app.project.saveAs(fullDestPath) -> Saves project copy to new path.");
            sb.AppendLine("   - app.project.consolidateDuplicates() -> Removes duplicate media items in Project Panel.");
            sb.AppendLine("");
            sb.AppendLine("3. PROJECTITEM OBJECT (Bin or Media Asset inside Project Panel):");
            sb.AppendLine("   - Properties: .name, .type (1=CLIP, 2=BIN, 3=FILE, 4=ROOT), .nodeId, .treePath, .children (ProjectItemCollection).");
            sb.AppendLine("   - binItem.createBin(subBinName) -> Creates and returns a new child Bin ProjectItem.");
            sb.AppendLine("   - binItem.renameBin(newName) -> Renames a Bin.");
            sb.AppendLine("   - item.getMediaPath() -> Returns full OS file path on disk (e.g. 'C:\\Videos\\Scene 1.mp4').");
            sb.AppendLine("   - item.changeMediaPath(newFilePath, overrideChecksBoolean) -> Relinks clip to a new file on disk!");
            sb.AppendLine("   - item.setInPoint(ticksString, mediaTypeInt) / item.setOutPoint(ticksString, mediaTypeInt) -> Sets source subclip range (mediaType 4 = all).");
            sb.AppendLine("   - item.clearInPoint() / item.clearOutPoint() -> Resets source trim.");
            sb.AppendLine("   - item.createSubClip(subclipName, startTicks, endTicks, hasHardBoundariesInt, takeVideoInt, takeAudioInt) -> Creates formal subclip in Bin.");
            sb.AppendLine("   - item.getColorLabel() / item.setColorLabel(labelIndex0To15).");
            sb.AppendLine("   - item.getProjectMetadata() -> Returns XML string containing 'Column.Intrinsic.VideoInfo' (e.g. '1080 x 1920').");
            sb.AppendLine("   - item.setScaleToFrameSize() -> Enables automatic scale-to-frame on next insert.");
            sb.AppendLine("");
            sb.AppendLine("4. SEQUENCE OBJECT (app.project.activeSequence):");
            sb.AppendLine("   - Properties: .name, .id, .sequenceID, .frameSizeHorizontal (width px), .frameSizeVertical (height px),");
            sb.AppendLine("     .timebase (ticks per frame string), .zeroPoint, .videoTracks, .audioTracks, .markers.");
            sb.AppendLine("   - seq.getPlayerPosition() -> Returns Time object representing current Playhead (CTI). Read .ticks or .seconds.");
            sb.AppendLine("   - seq.setPlayerPosition(ticksString) -> Moves Playhead (CTI) to exact tick.");
            sb.AppendLine("   - seq.getInPoint() / seq.getOutPoint() / seq.setInPoint(ticks) / seq.setOutPoint(ticks) -> Sequence work-area In/Out.");
            sb.AppendLine("   - seq.getSettings() -> Returns SequenceSettings object:");
            sb.AppendLine("     * settings.videoFrameWidth (int, e.g. 1080 or 1920)");
            sb.AppendLine("     * settings.videoFrameHeight (int, e.g. 1920 or 1080)");
            sb.AppendLine("     * settings.videoFrameRate (Time object)");
            sb.AppendLine("     * settings.videoPixelAspectRatio (string, ALWAYS set '1:1' for square pixels)");
            sb.AppendLine("     * settings.videoFieldType (0 = No Fields / Progressive Scan)");
            sb.AppendLine("     * settings.audioSampleRate (Time object) / settings.audioChannelCount");
            sb.AppendLine("   - seq.setSettings(settingsObject) -> Applies updated resolution/settings to the live sequence immediately!");
            sb.AppendLine("   - seq.clone() -> Creates an exact backup copy of the sequence in the Project Panel.");
            sb.AppendLine("   - seq.performCutDetectionOnSelection(actionInt, applyDissolvesBool, includeAudioBool) -> Automated scene-edit detection.");
            sb.AppendLine("");
            sb.AppendLine("5. TRACK, TRACKITEM (CLIP), COMPONENT & COMPONENTPARAM OBJECTS:");
            sb.AppendLine("   - Track (seq.videoTracks[i] or seq.audioTracks[i]):");
            sb.AppendLine("     * .name, .id, .mediaType, .clips (TrackItemCollection), .transitions (TrackItemCollection).");
            sb.AppendLine("     * .isMuted() -> bool | .setMute(1 or 0) -> Mutes/hides or unmutes/shows track.");
            sb.AppendLine("     * .insertClip(projectItem, timeTicksStr) -> Inserts clip at timeTicksStr.");
            sb.AppendLine("     * .overwriteClip(projectItem, timeTicksStr) -> Overwrites clip at timeTicksStr (AVOID on occupied tracks!).");
            sb.AppendLine("   - TrackItem / Clip (track.clips[j]):");
            sb.AppendLine("     * .name, .nodeId, .type (1=Video, 2=Audio), .mediaType, .projectItem.");
            sb.AppendLine("     * .start (Time), .end (Time), .inPoint (Time), .outPoint (Time), .duration (Time).");
            sb.AppendLine("     * Setting clip.start = newTicksStr or clip.end = newTicksStr trims the clip directly on the timeline!");
            sb.AppendLine("     * .remove(inRippleBoolean, inAlignToVideoBoolean) -> Removes clip from timeline without deleting Bin item.");
            sb.AppendLine("     * .isSelected() / .setSelected(bool, updateUIBool) -> Selects or deselects clip on timeline.");
            sb.AppendLine("     * .getSpeed() / .isSpeedReversed() -> Returns speed multiplier.");
            sb.AppendLine("     * .components -> ComponentCollection of intrinsic & applied effects.");
            sb.AppendLine("   - Component (clip.components[c]):");
            sb.AppendLine("     * .displayName (e.g. 'Motion', 'Opacity', 'Drop Shadow', 'Lumetri Color'), .matchName (e.g. 'AE.ADBE Motion'), .properties.");
            sb.AppendLine("   - ComponentParam / Property (comp.properties[p]):");
            sb.AppendLine("     * .displayName (e.g. 'Scale', 'Position', 'Blurriness'), .matchName.");
            sb.AppendLine("     * .getValue() -> Current static value (Note: Position returns [x,y] or requires getValueAtKey if timeVarying).");
            sb.AppendLine("     * .setValue(newValue, updateUIBool) -> Sets static value (always pass updateUIBool = true!).");
            sb.AppendLine("     * .isTimeVarying() / .setTimeVarying(bool) -> Reads or toggles keyframe stopwatch.");
            sb.AppendLine("     * .addKey(internalTicks) / .removeKey(internalTicks) / .getKeys() -> Manages keyframes.");
            sb.AppendLine("     * .setValueAtKey(internalTicks, value, updateUIBool) / .getValueAtKey(internalTicks).");
            sb.AppendLine("     * .setInterpolationTypeAtKey(internalTicks, interpModeInt, updateUIBool).");
        }


        // ====================================================================
        // PILLAR [4/10]: COMPLETE UNDOCUMENTED QE DOM BIBLE (app.enableQE())
        // ====================================================================
        if (topic == "all" || topic.Contains("4") || topic.Contains("qe") || topic.Contains("razor") || topic.Contains("speed"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 4/10]: COMPLETE UNDOCUMENTED QE DOM BIBLE (Quality Engineering API)");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. WHY QE DOM IS REQUIRED & HOW TO ENABLE IT:");
            sb.AppendLine("   - Vanilla ExtendScript (app.project.activeSequence) CANNOT perform Razor cuts, CANNOT attach Effects from the");
            sb.AppendLine("     Effects Panel, CANNOT dynamically add new Video/Audio tracks, and CANNOT rate-stretch clip speed.");
            sb.AppendLine("   - Calling app.enableQE(); unlocks the global 'qe' object (Premiere's internal C++ Quality Engineering bridge).");
            sb.AppendLine("");
            sb.AppendLine("2. QE PROJECT & QE ACTIVE SEQUENCE (qe.project.getActiveSequence()):");
            sb.AppendLine("   - var qeSeq = qe.project.getActiveSequence();");
            sb.AppendLine("   - qeSeq.CTI -> Current Time Indicator object: qeSeq.CTI.timecode (e.g. '00:00:20:06') and qeSeq.CTI.ticks.");
            sb.AppendLine("   - qeSeq.numVideoTracks / qeSeq.numAudioTracks -> Track counts.");
            sb.AppendLine("   - qeSeq.addTracks(numVideoTracksToAdd, videoTrackInsertIndex, numAudioTracksToAdd, audioTrackType, audioTrackInsertIndex):");
            sb.AppendLine("     * Safe 4-arg call in Premiere 24.4.1: qeSeq.addTracks(1, seq.videoTracks.numTracks, 0, 0); -> Adds 1 Video Track at the very top!");
            sb.AppendLine("     * Audio Track creation: qeSeq.addTracks(0, 0, 1, seq.audioTracks.numTracks); -> Adds 1 Audio Track at the bottom!");
            sb.AppendLine("   - qeSeq.razor(timecodeString) -> Splits ALL unlocked video and audio tracks at timecodeString.");
            sb.AppendLine("");
            sb.AppendLine("3. QE TRACK & QE CLIP LOOKUP (Bridging Vanilla Clip <-> QE Clip):");
            sb.AppendLine("   - var qeVTrack = qeSeq.getVideoTrackAt(trackIndex0Based);");
            sb.AppendLine("   - var qeATrack = qeSeq.getAudioTrackAt(trackIndex0Based);");
            sb.AppendLine("   - Single-Track Razor Cut: qeVTrack.razor(timecodeString); or qeATrack.razor(timecodeString);");
            sb.AppendLine("   -CRITICAL QUIRK OF qeTrack.getItemAt(i):");
            sb.AppendLine("     * Unlike vanilla track.clips (which only indexes actual media clips), qeTrack.numItems ALSO counts empty gaps ('Empty' items) between clips!");
            sb.AppendLine("     * Therefore, qeTrack.getItemAt(i) index does NOT always equal vanilla track.clips[i] index!");
            sb.AppendLine("     * ALWAYS use PremiereGodV7.findQeClip(trackIndex, vanillaClip, isAudio) which iterates qeTrack.numItems,");
            sb.AppendLine("       skips item.type === 'Empty', and matches item.name and start.ticks proximity!");
            sb.AppendLine("");
            sb.AppendLine("4. QE EFFECT INJECTION, TRANSITIONS & SPEED STRETCHING:");
            sb.AppendLine("   - Listing All Installed Effects:");
            sb.AppendLine("     * qe.project.getVideoEffectList() / qe.project.getAudioEffectList()");
            sb.AppendLine("   - Attaching Any Video or Audio Effect to a QE Clip:");
            sb.AppendLine("     * var fx = qe.project.getVideoEffectByName('Drop Shadow'); qeClip.addVideoEffect(fx);");
            sb.AppendLine("     * var afx = qe.project.getAudioEffectByName('Studio Reverb'); qeClip.addAudioEffect(afx);");
            sb.AppendLine("     * Immediately after qeClip.addVideoEffect(fx), the new effect appears in vanillaClip.components[numItems-1] where its properties can be set/animated!");
            sb.AppendLine("   - Changing Clip Speed / Rate-Stretch:");
            sb.AppendLine("     * qeClip.setSpeed(speedMultiplierFloat, timecodeRippleStr, reverseBool, frameBlendBool);");
            sb.AppendLine("     * Example: To stretch a 3.2s clip to fill a 4.0s voiceover slot: multiplier = 3.2 / 4.0 = 0.80 (80% speed) -> qeClip.setSpeed(0.80, '', false, true);");
        }


        // ====================================================================
        // PILLAR [5/10]: MASTER COORDINATE SYSTEM, NORMALIZED [X,Y] MATH,
        // ASPECT RATIOS (9:16, 16:9, 1:1, 4:5), SAFE ZONES & ZOOM FORMULAS
        // ====================================================================
        if (topic == "all" || topic.Contains("5") || topic.Contains("coord") || topic.Contains("aspect") || topic.Contains("zoom") || topic.Contains("scale"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 5/10]: MASTER COORDINATE SYSTEM, ASPECT RATIOS, SAFE ZONES & ZOOM MATH");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. NORMALIZED [X, Y] SCREEN COORDINATE SYSTEM (Motion.Position & Anchor Point):");
            sb.AppendLine("   - In Premiere Pro's UI panel, Position displays in pixels (e.g. 540, 960 for 1080x1920, or 960, 540 for 1920x1080).");
            sb.AppendLine("   - HOWEVER, inside ExtendScript (Position.getValue() and Position.setValue([x, y], true)), Premiere ALWAYS uses");
            sb.AppendLine("     NORMALIZED FLOAT RATIOS from 0.0 to 1.0 (where X = pixelX / seqWidth, Y = pixelY / seqHeight)!");
            sb.AppendLine("   - Exact Normalized Reference Map (Valid for ALL Sequence Resolutions):");
            sb.AppendLine("     * [0.50, 0.50] = Exact Dead Center of Screen");
            sb.AppendLine("     * [0.50, 0.78] = Lower-Third Center (Ideal for 'Ranjan Vishwakarma' Callout Box)");
            sb.AppendLine("     * [0.50, 0.84] = Subtitle / Caption Bottom Strip");
            sb.AppendLine("     * [0.50, 0.14] = Top-Center Chapter / Location Header Badge");
            sb.AppendLine("     * [0.16, 0.12] = Top-Left Source / Date Stamp Badge");
            sb.AppendLine("     * [0.84, 0.12] = Top-Right LIVE / Breaking Indicator");
            sb.AppendLine("     * [0.50, 1.35] -> [0.50, 0.50] = Off-screen bottom to center slide-in path!");
            sb.AppendLine("");
            sb.AppendLine("2. STANDARD SEQUENCE ASPECT RATIO PRESETS & PIXEL DIMENSIONS:");
            sb.AppendLine("   - '9:16'  (YouTube Shorts / Instagram Reels / TikTok) : Width = 1080, Height = 1920, PAR = '1:1'");
            sb.AppendLine("   - '16:9'  (Full HD YouTube / Documentary Standard)    : Width = 1920, Height = 1080, PAR = '1:1'");
            sb.AppendLine("   - '4k'    (UHD Cinema / Master Documentary)           : Width = 3840, Height = 2160, PAR = '1:1'");
            sb.AppendLine("   - '1:1'   (Square Social Feed)                        : Width = 1080, Height = 1080, PAR = '1:1'");
            sb.AppendLine("   - '4:5'   (Portrait Feed Post)                        : Width = 1080, Height = 1350, PAR = '1:1'");
            sb.AppendLine("");
            sb.AppendLine("3. EXACT FRAME FIT vs FRAME FILL SCALE MATHEMATICS:");
            sb.AppendLine("   - Let Sequence Resolution = (seqW, seqH) and Clip Source Resolution = (srcW, srcH).");
            sb.AppendLine("   - Horizontal Ratio: scaleX = (seqW / srcW) * 100.0;");
            sb.AppendLine("   - Vertical Ratio  : scaleY = (seqH / srcH) * 100.0;");
            sb.AppendLine("   - CASE A: Exact Match (e.g. 1080x1920 video in 1080x1920 sequence) -> scaleX = 100%, scaleY = 100% -> Scale = 100.0%.");
            sb.AppendLine("   - CASE B: 1080x1920 video inside a 736x1043 sequence -> scaleX = 68.1%, scaleY = 54.3%.");
            sb.AppendLine("   - CASE C: 16:9 (1920x1080) horizontal clip inside a 9:16 (1080x1920) vertical sequence:");
            sb.AppendLine("     * FIT Mode  (Full width visible, top/bottom black bars) : Math.min(56.25, 177.78) = 56.25% scale.");
            sb.AppendLine("     * FILL Mode (Fills entire 9:16 vertical screen, crops sides): Math.max(56.25, 177.78) = 177.8% scale.");
            sb.AppendLine("   - CASE D: Callout / Overlay PNG Preservation Rule:");
            sb.AppendLine("     * Generated Callout PNGs should always scale by scaleX = (seqW / pngWidth) * 100.0 so the horizontal badge margins never clip off-screen!");
            sb.AppendLine("");
            sb.AppendLine("4. SMART ZOOM MODES (Why '50% Zoom' Has 3 Mathematical Meanings):");
            sb.AppendLine("   - Mode 1 ('multiply' - Default Visual Zoom): Multiplies current visual scale by (1 + pct/100).");
            sb.AppendLine("     * Example: If clip is currently at 38.3% scale and user says '50% zoom karo', 38.3 * 1.50 = 57.5% scale.");
            sb.AppendLine("     * Example: If clip is at 100% scale and user says '10% zoom karo', 100 * 1.10 = 110% scale.");
            sb.AppendLine("   - Mode 2 ('add' - Additive Scale Points): Adds pct directly to the scale property number.");
            sb.AppendLine("     * Example: 38.3% + 50 = 88.3% scale | 100% + 10 = 110% scale.");
            sb.AppendLine("   - Mode 3 ('absolute' - Exact Target Scale): Sets scale property directly to the given number (e.g. 150%).");
        }
    }
}
// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MATRIX ENCYCLOPEDIA — PART 2 OF 2: PILLARS [6/10] TO [10/10] (.NET 4.0)
// Zero Truncation | Complete Effects Catalog, Keyframe Math, Documentary Laws,
// Full HTTP JSON Schemas, Premiere 24.4.1 Bug Playbook & Zero-Latency Laws
// ============================================================================
public static partial class PremiereBrainEncyclopedia
{
    public static string GetMatrixBrainManual(string topicFilter)
    {
        string topic = (topicFilter ?? "all").Trim().ToLowerInvariant();
        StringBuilder sb = new StringBuilder(131072);


        sb.AppendLine("================================================================================");
        sb.AppendLine("OMNISCIENT PREMIERE NEURAL CORTEX (v8.0) — COMPLETE 10-PILLAR MATRIX ENCYCLOPEDIA");
        sb.AppendLine("Target: Adobe Premiere Pro 24.4.1 (Windows) | Local Hub: [http://127.0.0.1:17841](http://127.0.0.1:17841)");
        sb.AppendLine("IRONCLAD LAW: All Premiere Pro knowledge is in RAM here. NEVER execute web searches!");
        sb.AppendLine("================================================================================");


        AppendPillars1To5(sb, topic);
        AppendPillars6To10(sb, topic);


        return sb.ToString();
    }


    public static void AppendPillars6To10(StringBuilder sb, string topic)
    {
        // ====================================================================
        // PILLAR [6/10]: COMPLETE VIDEO & AUDIO EFFECTS PANEL PARAMETER
        // DICTIONARY (EXACT QE NAMES, MATCHNAMES, PROPERTIES & SWEET SPOTS)
        // ====================================================================
        if (topic == "all" || topic.Contains("6") || topic.Contains("effect") || topic.Contains("fx") || topic.Contains("lumetri") || topic.Contains("audio"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 6/10]: COMPLETE VIDEO & AUDIO EFFECTS PANEL PARAMETER DICTIONARY");
            sb.AppendLine("================================================================================");
            sb.AppendLine("HOW EFFECTS ARE ATTACHED & CONFIGURED:");
            sb.AppendLine("- Attach via QE DOM: var fx = qe.project.getVideoEffectByName('<QE_Name>'); qeClip.addVideoEffect(fx);");
            sb.AppendLine("- Read/Write via Vanilla DOM: clip.components[c].properties[p].setValue(val, true);");
            sb.AppendLine("- One-Call HTTP Route: POST /premiere_instant with {\"action\":\"effect\",\"effectName\":\"...\",\"params\":{...},\"animateParams\":{...}}");
            sb.AppendLine("");
            sb.AppendLine("1. 'Drop Shadow' (Category: Perspective | MatchName: 'ADBE Drop Shadow'):");
            sb.AppendLine("   - Properties:");
            sb.AppendLine("     * 'Shadow Color' : Color value (default black)");
            sb.AppendLine("     * 'Opacity'      : 0.0 to 100.0 (%) -> Documentary Cutout PNG Sweet Spot: 80 to 90");
            sb.AppendLine("     * 'Direction'    : 0.0 to 360.0 (degrees) -> Standard Top-Left Light Sweet Spot: 135");
            sb.AppendLine("     * 'Distance'     : 0.0 to 1000.0 (pixels) -> Cutout Subject Sweet Spot: 15 to 24 | Text Box: 8 to 14");
            sb.AppendLine("     * 'Softness'     : 0.0 to 250.0 (px blur) -> Soft Cinematic Shadow Sweet Spot: 30 to 48");
            sb.AppendLine("     * 'Shadow Only'  : false (0) or true (1)");
            sb.AppendLine("");
            sb.AppendLine("2. 'Basic 3D' (Category: Perspective | MatchName: 'ADBE Basic 3D'):");
            sb.AppendLine("   - Properties:");
            sb.AppendLine("     * 'Swivel'               : -180.0 to +180.0 (deg, Horizontal Y-axis 3D rotation -> Sweet Spot: -18 to +18)");
            sb.AppendLine("     * 'Tilt'                 : -180.0 to +180.0 (deg, Vertical X-axis 3D tilt -> Sweet Spot: -12 to +12)");
            sb.AppendLine("     * 'Distance to Image'    : -100.0 to +100.0 (Z-depth pull/push -> Sweet Spot: -15 to +20)");
            sb.AppendLine("     * 'Specular Highlight'   : false/true (adds 3D light reflection sheen across tilted card/screenshot)");
            sb.AppendLine("     * 'Draw Preview Wireframe': false");
            sb.AppendLine("");
            sb.AppendLine("3. 'Crop' (Category: Transform | MatchName: 'ADBE Crop'):");
            sb.AppendLine("   - Properties:");
            sb.AppendLine("     * 'Left'         : 0.0 to 100.0 (%)");
            sb.AppendLine("     * 'Top'          : 0.0 to 100.0 (%)");
            sb.AppendLine("     * 'Right'        : 0.0 to 100.0 (%) -> Animate 100 -> 0 over 0.35s for a Newspaper/Highlighter Wipe Reveal!");
            sb.AppendLine("     * 'Bottom'       : 0.0 to 100.0 (%)");
            sb.AppendLine("     * 'Zoom'         : false/true (if true, stretches cropped area to full frame)");
            sb.AppendLine("     * 'Edge Feather' : -500.0 to +500.0 (softens crop borders; use 15..35 for soft split-screen)");
            sb.AppendLine("");
            sb.AppendLine("4. 'Gaussian Blur' / 'Directional Blur' / 'Camera Blur' (Category: Blur & Sharpen):");
            sb.AppendLine("   - 'Gaussian Blur' (MatchName: 'ADBE Gaussian Blur 2'):");
            sb.AppendLine("     * 'Blurriness'         : 0.0 to 1000.0 -> Background Depth Blur Sweet Spot: 35 to 65");
            sb.AppendLine("     * 'Blur Dimensions'    : 0 (Horizontal and Vertical), 1 (Horizontal), 2 (Vertical)");
            sb.AppendLine("     * 'Repeat Edge Pixels' : true (1) -> CRITICAL: Always set true so frame edges do not turn dark/transparent!");
            sb.AppendLine("   - 'Directional Blur' (MatchName: 'ADBE Motion Blur'):");
            sb.AppendLine("     * 'Direction'   : 0.0 to 360.0 (deg, 90 = horizontal whip pan, 0 = vertical slide)");
            sb.AppendLine("     * 'Blur Length' : 0.0 to 500.0 (whip transition sweet spot: 45 -> 0)");
            sb.AppendLine("");
            sb.AppendLine("5. 'Transform' (Category: Distort | MatchName: 'ADBE Geometry2' / 'ADBE Transform'):");
            sb.AppendLine("   - WHY EDITORS USE IT: Unlike intrinsic Motion, the 'Transform' effect has a real Motion Blur Shutter Angle!");
            sb.AppendLine("   - Properties:");
            sb.AppendLine("     * 'Anchor Point'                    : [0.5, 0.5]");
            sb.AppendLine("     * 'Position'                        : [0.5, 0.5]");
            sb.AppendLine("     * 'Uniform Scale'                   : true");
            sb.AppendLine("     * 'Scale'                           : 0.0 to 600.0 (%)");
            sb.AppendLine("     * 'Skew' / 'Skew Axis' / 'Rotation' : float degrees");
            sb.AppendLine("     * 'Opacity'                         : 0.0 to 100.0 (%)");
            sb.AppendLine("     * 'Use Composition\\'s Shutter Angle': false (0) -> Set false to unlock custom Shutter Angle!");
            sb.AppendLine("     * 'Shutter Angle'                   : 0.0 to 360.0 -> Set to 180.0 for buttery cinematic motion blur on fast zooms!");
            sb.AppendLine("");
            sb.AppendLine("6. 'Lumetri Color' (Category: Color Correction | MatchName: 'ADBE Lumetri'):");
            sb.AppendLine("   - Core Color Grading Properties:");
            sb.AppendLine("     * 'Temperature'     : -100.0 (Cool Blue) to +100.0 (Warm Golden)");
            sb.AppendLine("     * 'Tint'            : -100.0 (Green) to +100.0 (Magenta)");
            sb.AppendLine("     * 'Exposure'        : -4.0 to +4.0 (ev stops; darken background backdrop with -1.2)");
            sb.AppendLine("     * 'Contrast'        : -100.0 to +100.0 (documentary punch sweet spot: +15 to +28)");
            sb.AppendLine("     * 'Highlights'      : -100.0 to +100.0 | 'Shadows': -100.0 to +100.0");
            sb.AppendLine("     * 'Whites'          : -100.0 to +100.0 | 'Blacks' : -100.0 to +100.0");
            sb.AppendLine("     * 'Saturation'      : 0.0 to 200.0 (0.0 = Instant Black & White Noir/Archival Flashback!)");
            sb.AppendLine("     * 'Vibrance'        : -100.0 to +100.0 | 'Sharpen': 0.0 to 100.0");
            sb.AppendLine("     * 'Vignette Amount' : -5.0 (Dark Edges Cinematic Focus) to +5.0 (White Edges)");
            sb.AppendLine("");
            sb.AppendLine("7. Additional Creative Video Effects ('Mosaic', 'Tint', 'Invert', 'Replicate', 'Corner Pin'):");
            sb.AppendLine("   - 'Mosaic' (Censor/Blur Face or Plate): 'Horizontal Blocks' (10..40), 'Vertical Blocks' (10..40), 'Sharp Colors' (true).");
            sb.AppendLine("   - 'Tint' (Duotone Red/Gold Crime Scene Look): 'Map Black To', 'Map White To', 'Amount to Tint' (0..100%).");
            sb.AppendLine("   - 'Replicate' (Multi-Grid Tile Effect): 'Count' (2 = 2x2 grid, 3 = 3x3 grid).");
            sb.AppendLine("");
            sb.AppendLine("8. AUDIO EFFECTS & EXACT DECIBEL (dB) TO LINEAR VOLUME CONVERSION TABLE:");
            sb.AppendLine("   - QE Audio Effect Names: 'Studio Reverb', 'Parametric Equalizer', 'Dynamics', 'DeNoise', 'DeHummer', 'Delay', 'Pitch Shifter', 'Lowpass', 'Highpass'.");
            sb.AppendLine("   - Intrinsic Audio 'Volume' -> 'Level' Property Conversion Table (Premiere uses internal linear voltage ratio where 0.0 dB = 0.17782794):");
            sb.AppendLine("     * +6.0 dB (Loud Boost)            = 0.354813");
            sb.AppendLine("     * +3.0 dB (Voiceover Presence)    = 0.251189");
            sb.AppendLine("     *  0.0 dB (Unity Default)         = 0.177828");
            sb.AppendLine("     * -3.0 dB (Standard Broadcast VO) = 0.125893");
            sb.AppendLine("     * -6.0 dB (Primary SFX / Hits)    = 0.089125");
            sb.AppendLine("     * -10.0 dB (Subtle Whoosh / Pop)  = 0.056234");
            sb.AppendLine("     * -15.0 dB (Soft Ambience)        = 0.031623");
            sb.AppendLine("     * -18.0 dB (Ducked BGM Under VO)  = 0.022387");
            sb.AppendLine("     * -24.0 dB (Deep Background Bed)  = 0.011220");
            sb.AppendLine("     * -Infinity (Complete Silence)    = 0.000000");
        }


        // ====================================================================
        // PILLAR [7/10]: ADVANCED KEYFRAME ENGINEERING, INTERPOLATION MODES,
        // VELOCITY CURVES & 2-SECOND MOTION PRESET FORMULAS
        // ====================================================================
        if (topic == "all" || topic.Contains("7") || topic.Contains("keyframe") || topic.Contains("anim") || topic.Contains("motion"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 7/10]: ADVANCED KEYFRAME ENGINEERING, INTERPOLATION & MOTION RECIPES");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. EXACT KEYFRAME EXECUTION SEQUENCE IN EXTENDSCRIPT:");
            sb.AppendLine("   Step A: Compute internal media ticks (NEVER sequence timeline ticks!):");
            sb.AppendLine("           var inTicks  = clip.inPoint.ticks;");
            sb.AppendLine("           var durSec   = ticksToSeconds(clip.duration.ticks);");
            sb.AppendLine("           var outTicks = secondsToTicks(ticksToSeconds(inTicks) + Math.max(0.2, durSec - 0.04));");
            sb.AppendLine("   Step B: Enable keyframing on the property: prop.setTimeVarying(true);");
            sb.AppendLine("   Step C: Add keyframes: prop.addKey(inTicks); prop.addKey(outTicks);");
            sb.AppendLine("   Step D: Assign values: prop.setValueAtKey(inTicks, startVal, true); prop.setValueAtKey(outTicks, endVal, true);");
            sb.AppendLine("   Step E: Apply smooth interpolation: prop.setInterpolationTypeAtKey(inTicks, 5, true); // 5 = Ease Out");
            sb.AppendLine("                                       prop.setInterpolationTypeAtKey(outTicks, 4, true); // 4 = Ease In");
            sb.AppendLine("");
            sb.AppendLine("2. INTERPOLATION TYPE ENUM CONSTANTS (setInterpolationTypeAtKey):");
            sb.AppendLine("   - 0 = kfInterpMode_Linear         (Constant mechanical velocity)");
            sb.AppendLine("   - 1 = kfInterpMode_Hold           (Step/Freeze value until next keyframe)");
            sb.AppendLine("   - 2 = kfInterpMode_Bezier         (Manual Bezier tangent handles)");
            sb.AppendLine("   - 3 = kfInterpMode_Time           (Temporal roaming keyframe)");
            sb.AppendLine("   - 4 = kfInterpMode_EaseIn         (Smooth deceleration arriving INTO the keyframe)");
            sb.AppendLine("   - 5 = kfInterpMode_EaseOut        (Smooth acceleration departing OUT OF the keyframe)");
            sb.AppendLine("   - 6 = kfInterpMode_ContinuousBezier (Auto-smoothed continuous curve)");
            sb.AppendLine("");
            sb.AppendLine("3. THE 6 BUILT-IN 2-SECOND ANIMATION PRESETS (PremiereGodV7.transformAndAnimateClip):");
            sb.AppendLine("   - Preset 1: 'slow_zoom_in'  (Ken Burns Documentary Push)");
            sb.AppendLine("     * Scale: inTicks = baseScale (e.g. 100%) -> outTicks = baseScale + 15% (115%).");
            sb.AppendLine("   - Preset 2: 'slow_zoom_out' (Reveal Pull-Back)");
            sb.AppendLine("     * Scale: inTicks = baseScale + 18% (118%) -> outTicks = baseScale (100%).");
            sb.AppendLine("   - Preset 3: 'punch_in'      (0.35s Dramatic Impact Zoom)");
            sb.AppendLine("     * Scale: inTicks = baseScale (100%) -> (inTicks + 0.35s) = baseScale + 22% (122%).");
            sb.AppendLine("   - Preset 4: 'slide_up_pop'  (Callout Badge / Text Box Smooth Entrance)");
            sb.AppendLine("     * Scale   : inTicks = 70% -> (inTicks + 0.35s) = targetScale.");
            sb.AppendLine("     * Position: inTicks = [0.5, 0.62] -> (inTicks + 0.35s) = [0.5, 0.50].");
            sb.AppendLine("     * Opacity : inTicks = 0% -> (inTicks + 0.35s) = 100%.");
            sb.AppendLine("   - Preset 5: 'pan_left_to_right' (Cinematic Wide Scan)");
            sb.AppendLine("     * Scale = max(baseScale, 118%); Position: inTicks = [0.44, 0.50] -> outTicks = [0.56, 0.50].");
            sb.AppendLine("   - Preset 6: 'camera_shake'  (Tension / Crime / Impact Handheld Tremor)");
            sb.AppendLine("     * Scale = max(baseScale, 106%); Rapid 60ms position oscillation around [0.50, 0.50].");
        }


        // ====================================================================
        // PILLAR [8/10]: HOLLYWOOD & YOUTUBE DOCUMENTARY EDITING LAWS
        // (VOX / MAGNATESMEDIA / DHRUV RATHEE ARCHITECTURE)
        // ====================================================================
        if (topic == "all" || topic.Contains("8") || topic.Contains("rule") || topic.Contains("documentary") || topic.Contains("layer"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 8/10]: HOLLYWOOD & YOUTUBE DOCUMENTARY EDITING LAWS (VOX / DHRUV RATHEE)");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. THE IRONCLAD MULTI-TRACK ARCHITECTURE (NEVER FLATTEN EVERYTHING ON V1!):");
            sb.AppendLine("   - Video Track V1 : Primary A-Roll / Main Story Chronological Footage.");
            sb.AppendLine("   - Video Track V2 : Secondary B-Roll / Archival Cutaways / Split-Screen Footage.");
            sb.AppendLine("   - Video Track V3 : Solid Color Backdrops / Darkened Blurred Backgrounds / Lower-Third Boxes.");
            sb.AppendLine("   - Video Track V4 : Animated Typography / Behind-Subject Headlines.");
            sb.AppendLine("   - Video Track V5+: Foreground Cutout PNG Subjects (with Drop Shadow) & Top Callout Badges.");
            sb.AppendLine("   - Audio Track A1 : Master Voiceover (Narration) at -3 dB to -6 dB (Always clear & dominant).");
            sb.AppendLine("   - Audio Track A2 : Sound Effects (SFX: Whoosh, Pop, Camera Shutter, Riser, Hit) at -8 dB to -12 dB.");
            sb.AppendLine("   - Audio Track A3 : Background Score / Tension Music bed ducked to -18 dB to -24 dB.");
            sb.AppendLine("");
            sb.AppendLine("2. THE TRUE TOP-STACK OVERLAY LAW (ZERO HIDDEN CALLOUTS!):");
            sb.AppendLine("   - Whenever inserting any Callout Box ('Ranjan Vishwakarma'), Title, PNG Cutout, or Clipboard Image:");
            sb.AppendLine("     * Scan all video tracks at [startTicks, endTicks] from top to bottom to find HighestOccupiedVideoTrack.");
            sb.AppendLine("     * Place the overlay strictly on (HighestOccupiedVideoTrack + 1)!");
            sb.AppendLine("     * Example: If V1 is empty at 20.2s and main video is on V2, HighestOccupiedVideoTrack = 1 (V2),");
            sb.AppendLine("       so the Callout MUST go on Track Index 2 (V3)—NEVER on V1 where V2 would cover it!");
            sb.AppendLine("");
            sb.AppendLine("3. ZERO-OVERWRITE & NON-DESTRUCTIVE EDITING LAW:");
            sb.AppendLine("   - Existing user clips on the timeline are SACRED. Never overwrite or delete an existing clip when adding new media.");
            sb.AppendLine("   - If fitting a clip into an existing gap on a specific track ('fitInGapOnTrack'), trim ONLY the incoming clip's end");
            sb.AppendLine("     so it stops 1 frame before the next existing clip.");
            sb.AppendLine("   - Before any multi-clip bulk operation, clone a backup sequence via seq.clone().");
            sb.AppendLine("");
            sb.AppendLine("4. DUAL-MODE DOCUMENTARY FOOTAGE SYNC WORKFLOW:");
            sb.AppendLine("   - RULE #0: Always analyze the Script (narrative & visual intent) together with the Word-by-Word Voiceover Timestamp Map.");
            sb.AppendLine("   - MODE A (Pre-Named 'Scene 1..N' Clips + .txt Breakdown):");
            sb.AppendLine("     * Parse 'Scene 1: <script line>', 'Scene 2: <script line>' from the .txt file.");
            sb.AppendLine("     * Match each scene's words against the Word-by-Word Voiceover Timestamps to get exact [startSec, endSec].");
            sb.AppendLine("     * Place 'Scene 1', 'Scene 2'... clips at their exact timestamps and auto-rate-stretch if a clip is slightly shorter than the voiceover slot.");
            sb.AppendLine("   - MODE B (Raw Documentary Bin 'AI analyze' with 20-50 Long Footages + Character Reference Folders):");
            sb.AppendLine("     * Scan the user's open Premiere Bin ('AI analyze') via GET /premiere_scan_bin?bin=AI%20analyze.");
            sb.AppendLine("     * Visually match characters and scenes across the raw footages and save 'footage_index.csv' + 'footage_index.json'.");
            sb.AppendLine("     * Extract ONLY the exact 2-4 second matching window (sourceInSec -> sourceOutSec) from the 10-minute raw video and place it on the timeline synced to the exact voiceover word!");
        }


        // ====================================================================
        // PILLAR [9/10]: COMPLETE INSTANT REST API & JSON PAYLOAD ENCYCLOPEDIA
        // (PORT 17841 — EVERY ROUTE, ACTION & PAYLOAD SCHEMA)
        // ====================================================================
        if (topic == "all" || topic.Contains("9") || topic.Contains("api") || topic.Contains("route") || topic.Contains("http") || topic.Contains("json"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 9/10]: COMPLETE INSTANT HTTP REST API & JSON PAYLOAD SCHEMAS (PORT 17841)");
            sb.AppendLine("================================================================================");
            sb.AppendLine("All POST routes execute SYNCHRONOUSLY via PremiereInstantSyncBridge (80ms CEP fast-poll)");
            sb.AppendLine("and return {\"ok\":true,\"synchronous\":true,\"result\":{...},\"premiereEye\":{...}} in <250ms!");
            sb.AppendLine("");
            sb.AppendLine("1. GET [http://127.0.0.1:17841/premiere_eye](http://127.0.0.1:17841/premiere_eye)");
            sb.AppendLine("   - Returns live active project, sequence name, width x height, playheadSec, playheadTicks,");
            sb.AppendLine("     visibleClipUnderPlayhead (name, track, startSec, endSec, scale), track clip counts, and all Bins.");
            sb.AppendLine("");
            sb.AppendLine("2. GET [http://127.0.0.1:17841/premiere_brain?topic=all](http://127.0.0.1:17841/premiere_brain?topic=all)");
            sb.AppendLine("   - Returns this complete 10-Pillar Matrix Encyclopedia (filter by topic=1..10, ui, math, dom, qe, coord, fx, keyframe, rule, api, bug).");
            sb.AppendLine("");
            sb.AppendLine("3. POST [http://127.0.0.1:17841/premiere_instant](http://127.0.0.1:17841/premiere_instant) (Universal 1-Call Dictionary Dispatcher):");
            sb.AppendLine("   - Action A: Change Sequence Aspect Ratio (9:16, 16:9, 1:1, 4:5, 4k) + Auto-Fit All Clips + Backup + Save:");
            sb.AppendLine("     {\"action\":\"set_sequence_format\",\"aspectRatio\":\"9:16\",\"fitMode\":\"fill\",\"createBackup\":true,\"autoSave\":true}");
            sb.AppendLine("   - Action B: Smart Zoom Clip (multiply = 1.5x visual zoom, add = +50 percentage points, absolute = exact %):");
            sb.AppendLine("     {\"action\":\"smart_zoom\",\"clipName\":\"Ranjan\",\"percent\":50,\"zoomMode\":\"multiply\"}");
            sb.AppendLine("     (Omit clipName to automatically zoom the clip currently visible under the Playhead!)");
            sb.AppendLine("   - Action C: Apply 2-Second Keyframe Animation Preset:");
            sb.AppendLine("     {\"action\":\"animate\",\"preset\":\"slow_zoom_in\" | \"slow_zoom_out\" | \"punch_in\" | \"slide_up_pop\" | \"pan_left_to_right\" | \"camera_shake\"}");
            sb.AppendLine("   - Action D: Apply & Animate Any Effect from Effects Panel:");
            sb.AppendLine("     {\"action\":\"effect\",\"effectName\":\"Drop Shadow\",\"params\":{\"Opacity\":85,\"Distance\":18,\"Softness\":35},\"animateParams\":{\"Distance\":{\"start\":0,\"end\":20,\"durationSec\":0.5}}}");
            sb.AppendLine("   - Action E: Delete Clip or Clean Up Hidden Duplicates Instantly:");
            sb.AppendLine("     {\"action\":\"delete_clip\",\"clipName\":\"callout\",\"trackIndex\":0,\"keepTrackIndex\":2}");
            sb.AppendLine("   - Action F: Move Clip Between Tracks (e.g. V1 -> V3):");
            sb.AppendLine("     {\"action\":\"move_clip_track\",\"clipName\":\"callout\",\"fromTrackIndex\":0,\"toTrackIndex\":2}");
            sb.AppendLine("   - Action G: Razor Split / Smart Rate-Stretch / Close Track Gaps / Audio Ducking / Playhead & Save:");
            sb.AppendLine("     * Razor Cut     : {\"action\":\"razor\",\"cutSec\":15.4,\"trackIndex\":0,\"allTracks\":false}");
            sb.AppendLine("     * Rate-Stretch  : {\"action\":\"stretch\",\"trackIndex\":0,\"clipName\":\"Scene 1\",\"targetDurationSec\":4.8}");
            sb.AppendLine("     * Close Gaps    : {\"action\":\"close_gaps\",\"trackIndex\":0,\"isAudio\":false}");
            sb.AppendLine("     * Audio Ducking : {\"action\":\"audio_level\",\"trackIndex\":2,\"level\":0.022387}");
            sb.AppendLine("     * Save & Seek   : {\"action\":\"save_project\",\"playheadSec\":20.2}");
            sb.AppendLine("     * Live Inspect  : {\"action\":\"inspect_clip\"} | {\"action\":\"list_effects\"}");
            sb.AppendLine("");
            sb.AppendLine("4. POST [http://127.0.0.1:17841/premiere_callout](http://127.0.0.1:17841/premiere_callout) (Styled Text & Yellow Box Generator):");
            sb.AppendLine("   - {\"text\":\"Ranjan Vishwakarma\",\"boxColorHex\":\"#FFD700\",\"textColorHex\":\"#000000\",\"alignment\":\"lower_third\",\"durationSec\":4.0,\"animatePreset\":\"slide_up_pop\"}");
            sb.AppendLine("   - Renders PNG at exact active sequence resolution and places on (HighestOccupiedVideoTrack + 1).");
            sb.AppendLine("");
            sb.AppendLine("5. POST [http://127.0.0.1:17841/premiere_three_layer_comp](http://127.0.0.1:17841/premiere_three_layer_comp) (3-Layer Documentary Stack):");
            sb.AppendLine("   - Stacks [Layer 1: Solid Backdrop Matte] + [Layer 2: Animated Background Text] + [Layer 3: Cutout Subject PNG with Drop Shadow & Slow Zoom].");
            sb.AppendLine("");
            sb.AppendLine("6. POST [http://127.0.0.1:17841/premiere_paste_clipboard](http://127.0.0.1:17841/premiere_paste_clipboard) (Direct Ctrl+C Image/File Paste):");
            sb.AppendLine("   - Captures image/file from Windows Clipboard and places on (HighestOccupiedVideoTrack + 1) at Playhead.");
            sb.AppendLine("");
            sb.AppendLine("7. GET /premiere_scan_bin?bin=AI%20analyze & POST /premiere_sync_scenes (Dual-Mode Documentary Assembler):");
            sb.AppendLine("   - Aligns .txt Scene Breakdown or Bin Subclips with Word-by-Word Voiceover Timestamps.");
        }


        // ====================================================================
        // PILLAR [10/10]: LIVE DOM INTROSPECTION, PREMIERE 24.4.1 BUG PLAYBOOK
        // & IRONCLAD ZERO-LATENCY EXECUTION LAWS
        // ====================================================================
        if (topic == "all" || topic.Contains("10") || topic.Contains("bug") || topic.Contains("introspect") || topic.Contains("law") || topic.Contains("zero"))
        {
            sb.AppendLine("\n================================================================================");
            sb.AppendLine("[PILLAR 10/10]: PREMIERE 24.4.1 BUG PLAYBOOK, LIVE INTROSPECTION & SPEED LAWS");
            sb.AppendLine("================================================================================");
            sb.AppendLine("1. PREMIERE PRO 24.4.1 KNOWN BUGS & BUILT-IN ENGINEER WORKAROUNDS:");
            sb.AppendLine("   - BUG #1: 'Scale property has active keyframes so setValue() fails or resets on playback'");
            sb.AppendLine("     * Workaround: Before applying a new static scale (e.g. in smartZoomClip or setSequenceFormatAndFit),");
            sb.AppendLine("       check if (scaleProp.isTimeVarying()) scaleProp.setTimeVarying(false); then call scaleProp.setValue(newScale, true).");
            sb.AppendLine("   - BUG #2: 'Overlay placed on V1 is invisible because main video is on V2'");
            sb.AppendLine("     * Workaround: PremiereGodV7.findOrCreateSmartTrack with isOverlay=true ALWAYS queries");
            sb.AppendLine("       getHighestOccupiedVideoTrackInRange(seq, startT, endT) and places the overlay on (highestOccupied + 1).");
            sb.AppendLine("   - BUG #3: 'app.project.save() returns undefined in ExtendScript'");
            sb.AppendLine("     * Workaround: In Premiere ExtendScript, app.project.save() saves the .prproj file synchronously on disk");
            sb.AppendLine("       and returns undefined (not a boolean). Do NOT write extra probe scripts to re-test save()!");
            sb.AppendLine("   - BUG #4: 'qeTrack.getItemAt(i) returns an Empty gap object instead of the clip'");
            sb.AppendLine("     * Workaround: QE tracks index empty timeline spaces as items with item.type === 'Empty'.");
            sb.AppendLine("       Always use PremiereGodV7.findQeClip() which skips 'Empty' items and matches by name/start.ticks.");
            sb.AppendLine("   - BUG #5: 'Callout PNG generated at 1920x1080 looks cropped inside a 9:16 (1080x1920) sequence'");
            sb.AppendLine("     * Workaround: Generate callout PNGs at the active sequence's exact (width, height) from LatestPremiereEyeJson,");
            sb.AppendLine("       and run autoScaleOverlayToSequence() so horizontal width always fits 100% cleanly.");
            sb.AppendLine("");
            sb.AppendLine("2. LIVE DOM INTROSPECTION (HOW TO HANDLE UNKNOWN PLUGINS WITHOUT WEB SEARCH):");
            sb.AppendLine("   - Need to know every component and property on the current clip? Call:");
            sb.AppendLine("     POST /premiere_instant -> {\"action\":\"inspect_clip\"}");
            sb.AppendLine("   - Need to know every Video & Audio effect installed in this Premiere Pro copy? Call:");
            sb.AppendLine("     POST /premiere_instant -> {\"action\":\"list_effects\"}");
            sb.AppendLine("");
            sb.AppendLine("3. THE 4 IRONCLAD ZERO-LATENCY EXECUTION LAWS (1-2 SECOND COMPLETION STANDARD):");
            sb.AppendLine("   - LAW 1 (NO TEMP .PY SCRIPTS): Never create cleanup_callout.py, format_sequence.py, save_probe.py, or any temporary script file.");
            sb.AppendLine("   - LAW 2 (NO WEB SEARCHES): Never search the web for Premiere ExtendScript/QE methods. Everything is in /premiere_brain.");
            sb.AppendLine("   - LAW 3 (SINGLE SYNCHRONOUS CALL): Send 1 HTTP request to POST /premiere_instant. It returns both the execution result and the updated premiereEye snapshot immediately.");
            sb.AppendLine("   - LAW 4 (ATOMIC BATCHING): When performing 2 or more edits at once, send them in a single POST /premiere_batch call.");
        }
    }
}