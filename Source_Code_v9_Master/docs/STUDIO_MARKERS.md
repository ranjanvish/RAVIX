# Sequence markers

RAVIX Studio exposes sequence markers through the existing `POST /premiere_instant` bridge. Check both the outer `ok` and nested `result.ok`. These operations target the active sequence; mutation does not save the project automatically. The RAVIX six-edit undo history does not cover markers.

- List: `{ "action": "markers_list" }`.
- Add: `{ "action": "marker_add", "timeSec": 12.5, "name": "Review", "comments": "Check cut", "durationSec": 0, "color": 0 }`. Time is seconds; name, comments, duration and color are optional. Color is a Premiere index from 0 to 7.
- Update: `{ "action": "marker_update", "guid": "<guid from list>", "name": "Updated" }`. Any of name, comments, durationSec and color may be supplied.
- Remove: `{ "action": "marker_remove", "guid": "<guid from list>" }`.

Updates and removal use marker GUIDs, not shifting list indices. Responses include host readback. `MARKER_READBACK_MISMATCH` and `MARKER_READBACK_FAILED` mean a mutation may have occurred but could not be verified; inspect the sequence before retrying. The integration follows marker API patterns in antipaster/Adobe-Premiere-Pro-MCP; its MIT license is in THIRD-PARTY-NOTICES.md.

Validation status: listing and invalid-time rejection tested in Premiere Pro 24.4.1; create, update and delete tested with a simulated marker collection only. Host support and edit readback must be verified on a suitable test sequence before depending on mutations.
