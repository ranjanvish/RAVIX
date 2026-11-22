# RAVIX Metadata Cleaner: agent instructions

- Use the installed RAVIX MetadataCleaner/control.py. Preserve the original file.
- Put final verified outputs in C:\Users\ranja\Downloads. Never overwrite existing files; use numbered names.
- Use `python control.py inspect <file>` and `python control.py clean <file>`. Inspector exit code 1 means findings, not a failure.
- Handle Unicode paths and JSON as UTF-8. Before retrying after a failure, inspect Downloads for an already-created output; verify it before producing another copy.
- Remove temporary files on completion or failure. Delete duplicates only when the user authorizes it and their hashes match; retain the verified final.
- Inspect the output and report detected metadata removed and limitations. C2PA/EXIF inspection does not establish absence of embedded pixel or audio watermarks or external records.
- Do not claim universal success or platform detection evasion. Preserve existing outputs and other users' files.
