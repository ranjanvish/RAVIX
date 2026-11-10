# RAVIX Flow field guide

Last verified: 2026-10-26, Google Flow web in Brave. This is a navigation and decision guide, not a fixed copy of Google's UI. Read live status and controls before UI actions. Product features, model names, credit costs, and account availability change.

## Fast path for a simple generation

If the user names a mode and asks for an image or video, queue the matching generation immediately: `flow_generate` for Direct Mode, `flow_agent_generate` for Agent Mode. Include `prompt`, `media_type`, `aspect_ratio`, and `project_name`. If both modes are requested, submit one job per mode and keep their separate `run_id` values. Poll `flow_get_job` for each and inspect actual exported files. If MCP tools are unavailable, POST the same JSON to `http://127.0.0.1:17841/direct/generate` or `http://127.0.0.1:17841/agent/generate`, then GET `/job_status?run_id=<returned run_id>`. Do not use `/agent_chat_sync` as a generation fallback. Do not scan installed files or probe guessed endpoints. Check `/status` only when connectivity is unknown or enqueue fails. Do not use built-in image generation when the user specifies RAVIX Flow. Queueing is quick; Google Flow rendering and export can take longer.

## UI navigation and troubleshooting sequence

1. Call `flow_status`. Require `bridge=up`, `extensionConnected=true`, `flowTab=true`, and `loggedIn=true`. If the hub is offline, use RAVIX desktop > RAVIX Flow > Restart local hub, then check again. In the same panel, Sync Extension or Open Flow can repair browser connectivity.
2. Call `flow_hud_state` for the current project, mode, cards, selection, generation count, toast, and available target IDs. The HUD describes only the current visible DOM, not the full account or every off-screen card.
3. Use `flow_instant_action` with `action=inspect_ui` for a fresh labeled control map. Use a returned `@ui_...` target promptly with `action=click_target,targetId=...`; after navigation, inspect again. For visible text fields, `action=set_target,targetId=...,value=...` enters text without submitting. Do not guess a target ID or reuse one after layout changes. Only act when its label and role match the intended control. The same action can expose menus; inspect the menu before the next click. Target IDs include a label fingerprint so a changed menu fails closed.
4. For generation, preserve the user-requested mode. Record the returned `run_id`, poll `flow_get_job` or `flow_agent_status`, and inspect actual exported files. A timeout is an unknown state; check the run and page before resubmitting.
5. Read the credit estimate in the active Google Flow composer before any media generation. Model/length/count determine cost. Do not start a paid generation merely to test controls.

## Google Flow screen map observed in Brave

- Home (`https://flow.google.com/`): New project, project cards, title edit and delete. Opening a project enters its editor. Avoid deleting or renaming existing projects during inspection.
- Project editor top: Home, editable project title, project options, search, filter/sort, Add media, Help, project Settings, account. The observed Add media menu contains Upload, New collection, Create character, and New scene. Project Settings includes view mode (grid or batch), grid size, sound on hover, silent video output, tile details, and clear prompt on submit.
- Left project rail: all media, characters, scene builder, collections, tools, trash. Icon labels may be absent from accessibility output; inspect controls or official help and verify the destination after click.
- Bottom standard composer (Direct Mode): prompt text, Add ingredients, Agent toggle, generation Settings, Generate. Settings exposes Image/Video, model, aspect ratio, output count, and for Video the video type, resolution and duration. Empty prompt disables Generate.
- Bottom Agent composer: Agent toggle active, Expand, Add ingredients, Agent instructions, Agent settings, prompt and Generate. Expand opens the right Agent conversation drawer. Agent instructions are project-specific and support saved guidelines/reference images; they do not configure RAVIX or all projects.
- Project media grid: cards and their context menus support asset actions. Search/filter first for a specific asset. The RAVIX HUD card index refers only to currently detected visible cards. Confirm card name/order with a fresh HUD before select/download/rename.

## Direct generation controls observed on 2026-10-26

- Image mode: aspect ratios 16:9, 4:3, 1:1, 3:4, 9:16; output count x1 through x4. Image model choices and zero/paid credit estimate must be read live. This account showed Nano Banana 2.1 as its active image model.
- Video mode: Frames or Ingredients, aspect 16:9 or 9:16, output x1 through x4. The observed menu offered Omni 1.1 Flash, Veo 3.1 Lite, Fast, and Quality. The UI exposed 360p/720p and 4/6/8/10 second controls with Omni selected; valid combinations depend on model. Do not assume all visible choices combine successfully.
- Frames: add first and optionally last image, then describe the action or transition. Ingredients: add reference media or `@` asset/character references and explain how each should be used.
- Video model support per Google's help: Veo Lite/Fast support text, first/last frames, and 8s ingredients; Quality supports text and frames but not ingredients. Omni Flash supports 4/6/8/10s text, frames, ingredients, and video editing. Extension behavior, region, subscription, and current UI may restrict choices further. Let Flow's live validation decide.

## Agent Mode

- Turn on Agent in the composer; Expand opens the right conversation panel. The Agent can brainstorm, refine prompts, batch generate, edit selected media, and organize assets. It routes media requests to models. A chat query has a daily quota but currently no Flow credit cost; generated media uses credits.
- Sessions and instructions belong to the open project. Agent settings include whether it asks before generating and default image/video preferences. Preserve confirmation before credit use unless the user explicitly requests a setting change.
- RAVIX `flow_agent_chat_sync` reads chat state. Supplying `message` sends a message, so use it only for a specific user-requested Agent task. For requested batches use `flow_agent_generate`; poll its run ID and inspect returned cards/files.

## Project, assets and scene workflow

- Use New project only for requested work; name it meaningfully. Projects can be downloaded from the project menu. Add media accepts uploads; references can be dragged or chosen from project assets.
- Find assets with the top search and filter or the left media categories. Asset context menus can download or manage a specific card. A card can be part of a stack/history; inspect the selected version before exporting.
- Characters combine one or more reference images, a name, and optionally voice/details. Mention characters using `@name` in prompts. Avatar uses `@me` where available.
- Collections group assets, including nested collections. Scene builder sequences video clips, supports ordering, trims and preview/download. A clip can be added through its More > Add to Scene menu. Video extension currently applies to eligible Veo clips; editing/upload limitations depend on model.
- Download all requested visuals to the exact project folder with recorded scene IDs. `flow_download_all_scenes` and `flow_instant_action` export only explicitly identified cards. Compare requested/exported counts, order, actual file types and dimensions. A preview-sized file is not proof of full resolution.

## RAVIX control surface and limits

- `flow_status`: hub, extension, Brave, Google Flow tab and account connection.
- `flow_hud_state`: compact live DOM matrix. `flow_instant_action(action=inspect_ui)`: current visible labeled controls; `click_target` clicks a returned target ID and `set_target` edits a returned text field without submitting. `open_direct_mode` and `open_agent_expanded` switch mode. Other supported actions include `select_cards_ctrl`, `rename_selected_only`, `download_selected_zip`, and batch scene routing. Poll queued `action_id` with the same tool.
- `flow_generate`, `flow_agent_generate`, `flow_get_job`/`flow_agent_status`: generation and durable run receipts. `flow_agent_chat_sync`: Agent conversation state. `flow_tag_asset` and `flow_rename_asset`: existing asset actions.
- Current connector generation accepts a prompt, media type, aspect ratio, scene ID, and project name. It does not expose every Google Flow model, resolution, duration, Frames/Ingredients, project organization or Scene builder operation as typed parameters. Use live UI only when a requested option has no dedicated connector operation, and verify the resulting state.
- Neither an online extension nor a successful click implies the requested media exists. Check the result/card and local output before reporting success. Never claim the RAVIX HUD sees all cards: lazy loading, scroll position and drawer layout can change the visible set.

## Official Google references

- Agent: https://support.google.com/flow/answer/17093911
- Video creation/references: https://support.google.com/flow/answer/16353334
- Models and feature support: https://support.google.com/flow/answer/16352836
- Image creation/editing: https://support.google.com/flow/answer/16729550
- Video editing and Scene builder: https://support.google.com/flow/answer/16935718
- Projects/assets/collections: https://support.google.com/flow/answer/16935308
- Custom Tools: https://support.google.com/flow/answer/17104535
