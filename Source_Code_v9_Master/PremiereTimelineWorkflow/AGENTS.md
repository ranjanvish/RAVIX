# Premiere Same Edit Timeline Agent

Read `README.md` and `manifest.schema.json` in this folder. Trigger this workflow for requests to recreate a finished video as individually editable elements on the active Premiere Pro timeline. Call RAVIX `premiere_same_edit_timeline` in `guide` mode, create the manifest from actual render assets, then call `plan` and `apply`. Inspect nested results and stop on conflicts or uncertain caption state. Update this folder's contract and implementation together when adding a Premiere capability.
