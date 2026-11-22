# File: vox-doc/skills/vox-doc/scripts/premiere_bridge.py
import os
import sys
import json
import argparse
from xml.sax.saxutils import escape

def format_srt_time(seconds):
    ms = int(round((seconds - int(seconds)) * 1000))
    s = int(seconds) % 60
    m = (int(seconds) // 60) % 60
    h = int(seconds) // 3600
    return f"{h:02d}:{m:02d}:{s:02d},{ms:03d}"

def path_to_file_url(p):
    ab = os.path.abspath(p).replace("\\", "/")
    return "file://localhost/" + ab.lstrip("/")

def build_srt(project_dir, words):
    srt_path = os.path.join(project_dir, "Subtitles.srt")
    lines = []
    idx = 1
    chunk = []
    for w in words:
        chunk.append(w)
        if len(chunk) >= 5 or w.get("word", "").endswith((".", "?", "!", "।")):
            st = format_srt_time(float(chunk[0].get("start", 0.0)))
            et = format_srt_time(float(chunk[-1].get("end", 0.5)))
            txt = " ".join(x.get("word", "") for x in chunk).strip()
            if txt:
                lines.append(f"{idx}\n{st} --> {et}\n{txt}\n")
                idx += 1
            chunk = []
    if chunk:
        st = format_srt_time(float(chunk[0].get("start", 0.0)))
        et = format_srt_time(float(chunk[-1].get("end", 0.5)))
        txt = " ".join(x.get("word", "") for x in chunk).strip()
        if txt:
            lines.append(f"{idx}\n{st} --> {et}\n{txt}\n")
    with open(srt_path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    return srt_path

def build_fcp7_xml(project_dir, scenes, vo_file, sfx_events, fps=30):
    xml_path = os.path.join(project_dir, "Premiere_Timeline.xml")
    total_dur_sec = 60.0
    if scenes:
        total_dur_sec = max(float(s.get("end", (i + 1) * 5.0)) for i, s in enumerate(scenes))
    total_frames = int(round(total_dur_sec * fps))

    v2_clips_xml = []
    for i, sc in enumerate(scenes):
        fpath = sc.get("file_path") or sc.get("path") or ""
        if not fpath or not os.path.exists(fpath):
            continue
        cname = escape(os.path.basename(fpath))
        furl = escape(path_to_file_url(fpath))
        start_f = int(round(float(sc.get("start", i * 5.0)) * fps))
        end_f = int(round(float(sc.get("end", (i + 1) * 5.0)) * fps))
        dur_f = max(1, end_f - start_f)

        v2_clips_xml.append(f"""
          <clipitem id="scene_clip_{i+1}">
            <name>{cname}</name>
            <duration>{dur_f}</duration>
            <rate><timebase>{fps}</timebase><ntsc>FALSE</ntsc></rate>
            <start>{start_f}</start>
            <end>{end_f}</end>
            <in>0</in>
            <out>{dur_f}</out>
            <file id="file_scene_{i+1}">
              <name>{cname}</name>
              <pathurl>{furl}</pathurl>
              <rate><timebase>{fps}</timebase><ntsc>FALSE</ntsc></rate>
              <duration>{dur_f}</duration>
            </file>
            <filter>
              <effect>
                <name>Basic Motion</name>
                <effectid>basic</effectid>
                <effectcategory>motion</effectcategory>
                <effecttype>motion</effecttype>
                <mediatype>video</mediatype>
                <parameter>
                  <parameterid>scale</parameterid>
                  <name>Scale</name>
                  <value>100</value>
                  <keyframe><when>0</when><value>100</value></keyframe>
                  <keyframe><when>{dur_f}</when><value>110</value></keyframe>
                </parameter>
              </effect>
            </filter>
          </clipitem>""")

    a1_vo_xml = ""
    if vo_file and os.path.exists(vo_file):
        voname = escape(os.path.basename(vo_file))
        vourl = escape(path_to_file_url(vo_file))
        a1_vo_xml = f"""
          <clipitem id="master_vo_clip">
            <name>{voname}</name>
            <duration>{total_frames}</duration>
            <rate><timebase>{fps}</timebase><ntsc>FALSE</ntsc></rate>
            <start>0</start>
            <end>{total_frames}</end>
            <in>0</in>
            <out>{total_frames}</out>
            <file id="file_master_vo">
              <name>{voname}</name>
              <pathurl>{vourl}</pathurl>
            </file>
          </clipitem>"""

    xml_content = f"""<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE xmeml>
<xmeml version="4">
  <sequence id="Flow_MCP_2026_Sequence">
    <name>Flow_MCP_2026_Master_Sequence</name>
    <duration>{total_frames}</duration>
    <rate><timebase>{fps}</timebase><ntsc>FALSE</ntsc></rate>
    <timecode>
      <rate><timebase>{fps}</timebase><ntsc>FALSE</ntsc></rate>
      <string>00:00:00:00</string>
      <frame>0</frame>
      <displayformat>NDF</displayformat>
    </timecode>
    <media>
      <video>
        <format>
          <samplecharacteristics>
            <rate><timebase>{fps}</timebase><ntsc>FALSE</ntsc></rate>
            <width>1920</width>
            <height>1080</height>
            <pixelaspectratio>square</pixelaspectratio>
          </samplecharacteristics>
        </format>
        <track><name>V1_Base_Canvas</name></track>
        <track><name>V2_Flow_Scene_Visuals</name>{''.join(v2_clips_xml)}</track>
        <track><name>V3_Rembg_Cutouts</name></track>
        <track><name>V4_Parallax_Elements</name></track>
        <track><name>V5_Word_Highlights_Maps</name></track>
        <track><name>V6_Captions_LUT_Overlay</name></track>
      </video>
      <audio>
        <track><name>A1_Master_Voiceover</name>{a1_vo_xml}</track>
        <track><name>A2_Kenney_UI_PopClick_SFX</name></track>
        <track><name>A3_Impact_Reveal_SFX</name></track>
        <track><name>A4_StableAudio_Ambience</name></track>
        <track><name>A5_User_Manual_BGM_Reserved</name></track>
      </audio>
    </media>
  </sequence>
</xmeml>
"""
    with open(xml_path, "w", encoding="utf-8") as f:
        f.write(xml_content.strip())
    return xml_path

def build_jsx_launcher(project_dir, xml_path, srt_path):
    jsx_path = os.path.join(project_dir, "Auto_Build_Premiere.jsx")
    xml_clean = xml_path.replace("\\", "/")
    srt_clean = srt_path.replace("\\", "/")
    jsx_code = f"""// Auto-Generated Premiere Pro 24.4.1 Multi-Track Builder
(function() {{
    try {{
        if (!app.project) {{
            alert("Please open or create a project in Premiere Pro 24.4.1 first.");
            return;
        }}
        var root = app.project.rootItem;
        var binVisuals = root.createBin("01_Flow_MCP_Timeline");
        var filesToImport = ["{xml_clean}"];
        var srtFile = new File("{srt_clean}");
        if (srtFile.exists) filesToImport.push("{srt_clean}");
        app.project.importFiles(filesToImport, true, binVisuals, false);
    }} catch (err) {{
        alert("Flow MCP Premiere Import Error: " + err.toString());
    }}
}})();
"""
    with open(jsx_path, "w", encoding="utf-8") as f:
        f.write(jsx_code)
    return jsx_path

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project_dir", required=True)
    args = parser.parse_args()
    pdir = os.path.abspath(args.project_dir)
    os.makedirs(pdir, exist_ok=True)

    scenes = []
    manifest_file = os.path.join(pdir, "scenes_manifest.json")
    if os.path.exists(manifest_file):
        try:
            with open(manifest_file, "r", encoding="utf-8") as f:
                data = json.load(f)
                scenes = data.get("scenes", data if isinstance(data, list) else [])
        except Exception:
            pass

    if not scenes:
        exts = (".mp4", ".jpg", ".jpeg", ".png", ".webp")
        files = sorted([os.path.join(pdir, x) for x in os.listdir(pdir) if x.lower().endswith(exts)])
        for idx, fp in enumerate(files):
            scenes.append({"scene_id": f"scene_{idx+1:02d}", "file_path": fp, "start": idx * 5.0, "end": (idx + 1) * 5.0})

    words = []
    words_json = os.path.join(pdir, "words_timeline.json")
    if os.path.exists(words_json):
        try:
            with open(words_json, "r", encoding="utf-8") as f:
                words = json.load(f)
        except Exception:
            pass

    vo_file = None
    for f in os.listdir(pdir):
        if f.lower().endswith((".mp3", ".wav", ".m4a")) and "vo" in f.lower():
            vo_file = os.path.join(pdir, f)
            break

    srt_path = build_srt(pdir, words)
    xml_path = build_fcp7_xml(pdir, scenes, vo_file, [])
    jsx_path = build_jsx_launcher(pdir, xml_path, srt_path)
    print(json.dumps({"ok": True, "xml": xml_path, "srt": srt_path, "jsx": jsx_path}))

if __name__ == "__main__":
    main()