# RAVIX agent instructions

Read `AGENTS.md` and `RAVIX_WORKFLOW.md` in this directory before changing RAVIX or running a Flow-to-video job. Use the canonical hub, inspect nested results, and recover existing generated cards before retrying a batch.

For a request to rebuild a finished video as editable Premiere timeline elements, read `PremiereTimelineWorkflow/README.md` and use its manifest plus the `premiere_same_edit_timeline` tool (`plan`, then `apply`).


## Tesseract local editing
For private local video editing/rendering, call ravix_tesseract action=guide. Follow Tesseract/README.md, keep request IDs, poll jobs and inspect actual output. Premiere handoff still uses premiere_same_edit_timeline and must disclose unsupported effects.
