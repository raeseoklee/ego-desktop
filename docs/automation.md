# Automate a Windows app

**English** | [한국어](automation.ko.md) · [Setup](../GUIDE.md)

## Choose access first

Open **Access & privacy** in the dashboard. Settings apply to this installation. Check `session_status` for `access`, `images`, `recording` and `maskPasswords`. MCP cannot edit these settings. A settings change or **Take over** interrupts work at the next checkpoint. Earlier actions remain in effect.

- **Full access** applies when access.json is missing, including first use. It permits arbitrary program launches with arguments. Desktop capture and recording are available on request.
- **Restricted** checks approved local executable paths for launch and attachment, rejects arguments, linked paths and common command hosts. For `press`, use letters, D0–D9, navigation or editing keys with optional ControlKey and ShiftKey, or Escape alone. Approve only trusted files in protected locations. An approved application may still open other programs or files.
- **Observe only** requires an approved running app. It blocks launches, input and MCP resizing. Disable images to limit output to structured data. UI labels can still reveal information.

Both desktops share your account. For untrusted code, use a dedicated test VM with dummy data. See [privacy](../PRIVACY.md) before sending results to a model.

## Run and verify

`desktop_run` returns a `runId` and text logs. Requested screenshots appear as PNG content blocks. For `attach`, include an absolute executable `path` to check the PID against the expected file.

Call `desktop_run` with 1–64 steps. Begin with `launch` (absolute path) or `attach` (current child PID). The example uses the test fixture's controls. Substitute a real PID and IDs from `snapshot` before running. The target must be in the foreground for changes to elements. A batch has a 50-second worker timeout.

Use `{"op":"focus"}` after attaching or launching when the target needs foreground input. It can restore a minimized window. If Windows refuses activation, it may click the exposed title bar once after verifying the target and hit area. It stops if it cannot verify focus. Other operations still stop on lost focus. Observe mode blocks focus.

```json
{
  "steps": [
    {"op":"attach","pid":1234},
    {"op":"focus"},
    {"op":"wait_for","selector":{"automationId":"editor","controlType":"Edit"},"state":"enabled","ms":3000},
    {"op":"set_value","selector":{"automationId":"editor"},"text":"example"},
    {"op":"invoke","selector":{"automationId":"submit"}},
    {"op":"assert_element","selector":{"automationId":"result","name":"Passed"}}
  ]
}
```

- `snapshot` logs up to 512 elements. `find` takes an exact automationId or name. Add controlType such as Edit or ControlType.Edit to narrow the match. Ambiguous matches fail. The worker skips offscreen and password controls. An absent element may simply be inaccessible to UI Automation.
- For `click`, supply a selector or both `x` and `y`. `invoke` and `set_value` require the corresponding UI Automation patterns. `assert_element` checks immediately. `wait_for` defaults to 5000 ms, up to 30000. States are visible, absent, enabled, disabled, checked, unchecked or value with text.
- `move`, `right_click`, `double_click`, `scroll` and `drag` take x and y in child-screen pixels. Set `delta` in wheel notches. Use 1 to 120 for up and −1 to −120 for down. Drag to `toX` and `toY` in the same foreground window. The default duration is 350 ms. The maximum is 5000 ms.
- Other steps include maximize, minimize, restore, type (text), press (key), wait (ms), capture_window, capture, record and stop_record. Whole-screen capture requires desktop access. Window capture crops screen pixels and can include overlapping windows. Optional masking only covers detected password fields. Retention of 0 days disables automatic cleanup. Cleanup targets completed reports and their generated files only.

## Save and replay

1. Call `scenario_save` with a title and the same steps. Saving does not run them. Titles, paths, selectors and coordinates persist in the local scenarios directory. Avoid sensitive labels. Remove unwanted template JSON files there separately.
2. Call `scenario_list` with the returned id to review steps and requiredInputs. Re-enter PIDs, launch arguments, keys and text on each run. For the example, call `scenario_run` with that id and `"inputs":[{"step":1,"value":"1234"},{"step":4,"value":"example"}]`. Step numbers start at 1. Current permissions apply.
3. Use two runId values as baseline and current in `compare_runs`. It compares outcomes, attempted operations, failed steps, duration and frame counts in summary.json. Inspect report.html for visual differences. Matching operations alone do not verify UI results. Include assertions.

## Record and review evidence

Send `{"op":"record"}` when the target has focus. Send `{"op":"stop_record"}` before switching or closing windows. The worker samples the selected area between actions and during waits. It saves up to four frames per second and 240 per batch. A long action can leave gaps.

Keep the JPEG frames beside `report.html`. Open the report for silent playback and seeking. No codec or server is necessary. Timeouts and crashes can leave partial results. [Review sensitive content](../PRIVACY.md) before sharing.

## Control the session

Call `session_status` first. Use `session_start` if offline. When idle, call `session_resize` with integer `width` and `height`. Verify the dimensions with `session_check` or `EgoDesktop.Mcp.exe --check`. After `session_handoff`, wait for the user to return control. Inspect the app again before continuing.

[Developer checks and integration tests](development.md)
