# Automate a Windows app

**English** | [한국어](automation.ko.md) · [Setup](../README.md)

## Choose access first

Open **Access & privacy** in the dashboard. Settings apply to this installation. Check `session_status` for `access`, `images`, `recording` and `maskPasswords`. MCP cannot edit these settings. A settings change or **Take over** interrupts work at the next checkpoint. Earlier actions remain in effect.

- **Full access** applies when access.json is missing, including first use. It permits arbitrary program launches with arguments. Desktop capture and recording are available on request.
- **Restricted** checks approved local executable paths for launch and attachment, rejects arguments, linked paths and common command hosts. For `press`, use letters, D0–D9, navigation or editing keys with optional ControlKey and ShiftKey, or Escape alone. Only approve trusted files in protected locations. An approved application may still open other programs or files.
- **Observe only** requires an approved running app. It blocks launches, input and MCP resizing. Disable images to limit output to structured data. UI labels can still reveal information.

Both desktops share your account. For untrusted code, use a dedicated test VM with dummy data. See [privacy](../PRIVACY.md) before sending results to a model.

## Run and verify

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

- `snapshot` logs up to 512 elements. `find` takes an exact automationId or name. Add controlType such as Edit or ControlType.Edit to narrow the match. Ambiguous matches fail. Offscreen and password controls are skipped. An absent element may simply be inaccessible to UI Automation.
- Use `click` with a selector or x and y. `invoke` and `set_value` require the corresponding UI Automation patterns. `assert_element` checks immediately. `wait_for` defaults to 5000 ms, up to 30000. States are visible, absent, enabled, disabled, checked, unchecked or value with text.
- `move`, `right_click`, `double_click`, `scroll` and `drag` take x and y in child-screen pixels. Scroll delta is signed wheel notches (1–120 up, negative down). Drag to toX and toY inside the same foreground window, 350 ms by default, up to 5000 ms.
- Other steps include maximize, minimize, restore, type (text), press (key), wait (ms), capture_window, capture, record and stop_record. Whole-screen capture requires desktop access. Window capture crops screen pixels and can include overlapping windows. Optional masking only covers detected password fields. Retention of 0 days disables automatic cleanup. Cleanup targets completed reports and their generated files only.

## Save and replay

1. Call `scenario_save` with a title and the same steps. Saving does not run them. Titles, paths, selectors and coordinates persist in the local scenarios directory. Avoid sensitive labels. Remove unwanted template JSON files there separately.
2. Call `scenario_list` with the returned id to review steps and requiredInputs. Re-enter PIDs, launch arguments, keys and text on each run. For the example, call `scenario_run` with that id and `"inputs":[{"step":1,"value":"1234"},{"step":4,"value":"example"}]`. Step numbers start at 1. Current permissions apply.
3. Use two runId values as baseline and current in `compare_runs`. It compares outcomes, attempted operations, failed steps, duration and frame counts in summary.json. Inspect report.html for visual differences. Matching operations alone do not verify UI results. Include assertions.

## Developer checks

```powershell
dotnet build src/Host -c Release
dotnet run --project tests/Local -c Release -- src/Host/bin/Release/net10.0-windows/EgoDesktop.dll
.\installer\Build.ps1
.\tests\Package.ps1
```

Run `.\tests\Soak.ps1 -Bin <published-directory>` in PowerShell 7 to sample a temporary MCP server during 2,400 read requests. The CSV under `artifacts/soak-*` reports cumulative CPU time, private memory, working set, handles and threads. This test excludes the host, live preview and recording.

The child test simulates cancellation, a handoff request and a policy change inside its own test directory. To compare actual child test summaries, set `EGO_TEST_BIN` to the published directory and run `node tests/mcp.mjs --offline <fixture-directory>` with the folder printed by the child test. Only the completion markers and summaries are copied into the temporary MCP directory.

On an idle connected test child desktop, run `.\tests\ChildFixture.ps1 -ReadOnly` to start a temporary test app and check inspection and denials. For input and a masked screenshot, use `.\tests\ChildFixture.ps1 -IncludePointer -IncludeWindowCapture` on a clean test desktop. Outputs under artifacts may contain screen content.

For a separate MCP replay test, build the fixture with `-BuildOnly`. In a fresh `artifacts/focus-<GUID>` directory, place a self-contained app build and the `EgoFixture.*` files from `artifacts/fixture-stage`. Set `EGO_TEST_BIN` to that absolute directory. Use only this test host, with Restricted access allowing its EgoFixture.exe. Once connected, run `.\tests\ChildFixture.ps1 -NoBuild -McpReplay`. This saves a local scenario and checks two different inputs against the same editor. Use a new directory per trial.
