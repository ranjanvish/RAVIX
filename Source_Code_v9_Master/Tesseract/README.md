# RAVIX Tesseract private workflow

Use the shared MCP tool `ravix_tesseract`, or POST http://127.0.0.1:17841/tesseract.
1. action=status: distinguish installed files from a real preview/encode test. This is a local process, not an always-online AI model.
2. action=guide: read this contract and bundled version-matched references. Do not invent engine schema fields.
3. Missing engine: action=install, request_id=<unique>. Poll action=job, job_id=<returned id>. The pinned official archive is checksum verified. Installation preserves a previous engine and never changes project data.
4. For a finished scene video, write the manifest following manifest.example.json. Use absolute source paths; frame ranges must be contiguous. Use actual aligned caption timing. action=plan then action=build with manifest_path and separate request_ids. Build refuses an existing project; use a new revision output folder or native project actions to revise.
5. Poll the job. A transport timeout does not mean the render failed. Reusing the same request_id returns its receipt without replay. A changed payload needs a new ID. On interrupted/partial failure inspect existing output first.
6. Native editing: action=command with args (an array passed directly to tsrct.exe) and an existing absolute working_directory. Supported commands: project, preview, filmstrip, export, help, --version. Read reference/skills/tesseract-video/references/local-operation.md and schema via project schema. All CLI output is in the job log; the response includes a bounded tail. Advanced text/motion/masks/colour/audio use native schema and stay editable in .tsrct. Preserve source assets and package fonts.
7. Final result: inspect result.json, preview, actual MP4 frames and audio. Stream/duration checks are not aesthetic review. Caption overflow, Hindi glyphs and music balance require review. No blanket AE/Premiere parity or guaranteed zero failures.
8. Premiere: use premiere_same_edit_timeline guide/plan/apply with the active original project. The builder supplies source scene mapping in result.json. Supported existing bridge subset: still images, Motion zoom, basic colour, fades, one voiceover and editable SRT. Caption styling, extra audio tracks, video scenes, masks, shaders and other advanced effects are NOT automatically reconstructed. Report mismatches; do not silently flatten or claim exact editable transfer. Never apply to Premiere without a requested timeline handoff.

Folders: Engine/ pinned native binaries; reference/ pinned official instructions and legal notices; jobs/ durable receipts and logs; checks/ synthetic render diagnostics; downloads/ checksum-verified archives. Production projects remain in their own output directories.

Python and FFprobe are required only by pipeline.py. RAVIX's existing Python alignment runtime is preferred; otherwise python.exe on PATH. No new generative AI model is required. RAVIX Flow handles generated imagery/video; alignment remains in RAVIX. This integration is for the owner's private tool. Redistribution/commercial integration requires checking Mirage's terms separately.


## Timed labels and word timestamps
Use the existing ravix_tesseract plan/build actions. The manifest supports wordsFile: an absolute JSON file produced by the alignment workflow. Accepted formats are an array of {word,start,end}, or an object containing words/word_segments. Times are seconds. Do not combine wordsFile with captions; missing, overlapping, out-of-order and out-of-range timings fail planning. This adapter does not invent transcript timings.

captionStyle accepts color and backgroundColor (RGBA 0..1), motion (none/fade/rise), x, y, width, height and fontSize in canvas pixels. A text cue is placed above its matching rounded background. Word mode displays one word at a time; phrase-level karaoke highlighting is not implemented. Font files must be supplied, including fonts that support Hindi when used. Inspect the longest cue and entry frames: box geometry validation cannot guarantee glyph visibility or prevent text overflow.

Read result.json and inspect the video before Premiere handoff. Use explicit durationSec when inserting the rendered clip through /premiere_instant; its default is four seconds. Choose a verified visible/free track and inspect nested results. Rendered captions are editable in the Tesseract project, not native Premiere text.
