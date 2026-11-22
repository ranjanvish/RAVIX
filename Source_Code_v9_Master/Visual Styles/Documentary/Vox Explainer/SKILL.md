---
name: ravix-vox-visuals
description: Visual-only Vox documentary style for the existing RAVIX production workflow.
---
# Documentary / Vox Explainer
Read ../../START_HERE.md first. This adapted skill overrides the original standalone Vox pipeline for RAVIX.

- **category**: Documentary
- **subcategory**: Vox Explainer
- **visual**: Bespoke cutout objects on warm paper, meaningful maps, evidence-led comparisons. Draw exact clocks, charts and numbers in code.
- **motion**: Enter each object on the aligned word naming it. Purposeful pans, pins, arrows and highlighted facts. Hold completed changes when narration timing permits.
- **text**: Readable Hindi labels, concise facts, exact units and dates. Never add scene numbers.
- **sound**: Use existing RAVIX voiceover only. Sound effects are handled by Real-SFX / Earshot AI. No background music. Never import Vox voice, alignment or sound tools.
- **avoid**: Generic repeated artwork, incorrect data, misleading maps, clutter, guessed timing.
- **tools**: RAVIX Flow Agent Mode; HyperFrames motion; optional Tesseract; existing FFmpeg
- **scene_method**: Core Scene Breakdown Example 1; creative draft parallel to existing WhisperX forced alignment.

Make bespoke objects for spoken nouns. Build data-bearing clocks, charts, map pins, counters and labels in code with verified values. Use measured geographic references for map accuracy; never present generated borders as evidence. Place visuals on the corresponding aligned words. Use a cream paper palette, coral highlights and muted blue contrast with clear Hindi typography. Keep visual changes readable without changing narration speed. Inspect end-frame contact sheets and motion playback; repair only failed scenes.

Tools are stored separately under Visual Styles/_Tools. Use existing runtimes; no automatic installation or original Vox setup/voice/sound scripts. The imported helpers are source utilities, not a guarantee that their dependencies are installed.

## Layout and prompt recipe
Use 2–4 meaningful elements per beat where appropriate; keep important objects in the inner 10–90% frame area and reserve lower space for labels. Warm cream paper / dark navy backgrounds, coral figures and highlighted key facts. Adapt font sizes to output resolution. For cutout assets: bold flat editorial illustration, thin dark outline, warm muted vintage colours, a single isolated object, no shadow or generated text, solid magenta #FF00FF only when the object does not contain magenta. Inspect edges after keying. Keep Devanagari shaping intact. Use local vox_graphics.py for exact clock hands and easing, or rebuild the same data accurately in HyperFrames. Never generate data-bearing labels inside AI artwork.
