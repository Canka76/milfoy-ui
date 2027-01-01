The current directory holds one file describing a Unity uGUI interface. Use only that file.

Players report that some buttons do not respond when clicked. Find every object that stops a click from
reaching a button that is meant to be usable.

Do not report a dialog that deliberately covers the interface behind it, a setting that is merely redundant,
or anything that leaves every button working. There may be no defects at all.

For each defect, report the object that causes it, not the button it affects:

- `path`: full hierarchy path, object names joined by `/` from the topmost object
- `class`: one of
  - `ghost_blocker`: a fully transparent graphic that receives clicks
  - `occlusion`: a visible graphic that covers a button and receives clicks
  - `canvas_group_block`: an object hidden by its own CanvasGroup that still receives clicks

Finish with exactly one JSON object and nothing after it:

{"defects": [{"path": "Root/Canvas/Object", "class": "occlusion"}]}

Use {"defects": []} if there are none.
