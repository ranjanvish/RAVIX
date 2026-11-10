# RAVIX — mistakes to avoid

These are production rules, not material to show on screen. RAVIX also exposes them through the workflow `styles` action and saves a snapshot with each new project. Add a new lesson through `learn` only after the underlying issue has been verified and corrected.

1. Never put page, slide, scene, or chapter counters over a video unless the user asks for them.
2. Use Core Scene Breakdown Example 1: one meaningful visual beat per scene; retain the exact narration words in order.
3. Use WhisperX forced alignment for word timing. If ASR omits speech or the audio tail, correct the transcript and realign.
4. Inspect the actual reference and footage intervals before claiming they were analysed.
5. Check a timed-out generation or Premiere edit receipt before retrying; the operation may already have completed.
6. An XML import is not a verified Premiere handoff until frame rate, clip count, media links, timing, and project save have been checked.
7. Keep visual scenes like a video, with subject-led footage and motion. Avoid presentation cards unless requested.
8. Preserve the user's original Premiere timeline and manual edits.
