# Google Speech Generation — Installation

## Install (Chrome desktop)
1. Extract the ZIP. Keep the entire `RAVIX-Speech-Assistant` folder and its files together.
2. Open `chrome://extensions`, turn on Developer mode, click **Load unpacked** and select the folder containing `manifest.json`.
3. Open https://aistudio.google.com/generate-speech and refresh that tab after installing.
4. Click the Google Speech Generation extension icon. Its workspace opens in a new tab. If hidden, use the Extensions menu and pin it.
5. Click **पेज जाँचें**. To send text, open **Create new dialog** in AI Studio first, enter a script in the extension, and click **Script पहले block में भेजें**. Return to AI Studio and verify the text.

Brave, Edge, Opera, Vivaldi and Yandex desktop are Chromium-based candidates; use their extension management page and Load unpacked where supported. They have NOT been independently tested. Chrome installation itself has not been performed by the author in the user's profile.

## What this version does
- Shows a privacy-conscious visible DOM snapshot on demand: current page phase, detected model labels, speaker labels and controls. No screenshot or continuous feed; it does not transmit snapshots externally.
- Stores a single planning draft in local extension storage; copy a structured brief for an agent.
- Attempts to insert draft script into the first detected speech block, using standard input events. Google UI changes can prevent detection or persistence; verify on the page. It does not fill style, choose voice, create blocks or run generation.
- Includes the observed interface map, voice guide, performance direction and RAVIX design notes in docs.

## Backup workflow
Download every completed AI Studio result and verify it is safely saved before starting another run. The extension does not automatically download, verify backups, block Run, sync model catalog, or connect agents through a local API. Page Eye is a point-in-time DOM report, not screenshot vision. Five or more characters require a planned multi-part workflow; do not assume unlimited unique speakers in a single request. Google accounts and UI can differ.

## Troubleshooting
- If the page cannot be found, open the exact Generate speech page. If multiple matching tabs are open, close the extras. Refresh the AI Studio tab after installation or extension update.
- If a field cannot be detected, input the script manually and use the Page Eye report to investigate. Avoid assuming a successful click means generation succeeded.
- Drafts are local to the browser profile and can be removed with the extension. The extension sends no data to an external server. AI Studio operations use Google's service under your account.

This is a first version, not a guarantee of compatibility with future Google UI updates or every browser. Review the included docs for observed versus untested behavior.

## Branding icon
The supplied microphone/headphones logo is packaged in `icons/`. The complete mark was alpha-cropped and centered on a square transparent canvas with breathing room, then rendered to 16, 32, 48, 128, 256 and 512 px PNGs. Chrome toolbar/action uses the 16/32/48/128 assets; the panel header and page favicon use the 128 px asset. The source master is retained at `icons/logo-master.png`.

## Version release rule
After every change, run `python release.py` in this folder. It increments the patch version in the manifest, updates the displayed version badge, and rebuilds the ZIP. Reload the unpacked extension in Brave after each release. `AGENTS.md` records this rule for future agents.
