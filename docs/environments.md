# Run one Windows test on several desktops

**English** | [한국어](environments.ko.md) · [Setup](../GUIDE.md) · [Tool examples](automation.md)

Version 0.4.0 adds an **Execution environment** selector to the installed dashboard. Version 0.3.0 supports Child Session through MCP. The new guest connections are experimental. Local tests cover the worker, relay file exchange and simulated MCP targets. They do not verify an end-to-end connection to a real Sandbox or Hyper-V desktop.

## Choose a test

| Situation | Environment | What to ask the agent |
| --- | --- | --- |
| Repeat a daily check | Child Session | “Open the inventory app. Find sample order A-102. Check that Export is enabled. Leave the order unchanged.” |
| Check a new profile | Windows Sandbox | “Launch Character Map and inspect the visible controls. Record any missing components.” Start a fresh Sandbox for the next clean run. |
| Reproduce a support issue | Hyper-V | “On the test VM with the customer’s Windows build and language, open the test order. Verify that Save becomes enabled after editing the quantity. Do not submit.” |
| Compare versions | Two or three desktops | “Review the saved order test. Run it on the connected desktops. Report the first failed step and compare it with the baseline.” Use the same dummy data and app path. |
| Check layout | Child Session | “Repeat at 1280 × 720 and 1920 × 1080. Capture the app window at each size. Check whether the last button is clipped.” This requires image permission and a client that can inspect images. |

## Connect the desktops

1. In **Access & privacy**, choose **Restricted**. Add local apps with the file picker. For Sandbox and Hyper-V, enter one full guest executable path per line in the separate field. In 0.9.0-beta.2 each guest type has its own list. Existing shared entries appear in both until you edit them. The worker checks the executable inside each guest. Use **Observe only** with an already running approved app if you only need to inspect it.
2. Select **Child Session** and use the [setup guide](../GUIDE.md) for a local session. You can set the pixel size here. Child shares your Windows account.
3. For [Windows Sandbox](https://learn.microsoft.com/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-configure-using-wsb-file), enable the Windows feature first. Select **Windows Sandbox** and **Start session**. A new Sandbox window opens. The configuration disables networking and clipboard sharing. Only a read-only input folder and a writable results folder are mapped. Use a built-in app or prepare your test app inside the guest. Ego Desktop does not copy your installed apps.
4. For [Hyper-V](https://learn.microsoft.com/windows-server/virtualization/hyper-v/powershell-direct), use a running local Windows x64 test VM. You need Hyper-V management rights, Windows PowerShell 5.1 with the Hyper-V module, permission to run the bridge script and a guest account with rights to use PowerShell Direct and Task Scheduler. Sign in to one unlocked guest desktop. Select **Hyper-V**, refresh the list, verify the VM and start the session. Enter the same guest credentials in the Windows prompt only. MCP receives no password. The bridge copies a worker and starts it with a temporary interactive task. It does not start, reset or stop the VM.
5. Check **Test connection** on each desktop. A guest reports its actual size. Change it in the guest if supported. Only Child supports `session_resize`. Click a preview to enlarge it. Guest previews are sampled JPEGs up to 1024 × 640. Use a permitted capture for detail.
6. Keep the dashboard open. Switching environments keeps connections open and cancels comparison approval. Ordinary calls use the selected desktop. `session_start` can start Child and can only verify an existing guest connection. A failed guest connection does not redirect input to Child.

Select **Take over** before touching a guest console. Wait for pause confirmation, use the native Sandbox or VM window, then select **Return to agent** in the dashboard. Native consoles can accept input at any time. Local preview access is independent of image permissions. Disconnecting stops the bridge. Close Sandbox yourself to discard guest changes. Host reports remain.

## Replay and compare

Check that Character Map is available at the same path on each desktop. Approve that path locally and in the guest list. Ask the agent to call `scenario_save` with these arguments.

```json
{
  "title": "Character Map smoke test",
  "steps": [
    {"op":"launch","path":"C:\\Windows\\System32\\charmap.exe"},
    {"op":"snapshot"}
  ]
}
```

Review the steps with `scenario_list`. Connect at least two desktops and select **Allow scenarios across connected desktops**. Replace the sample ID with the returned ID. Remove any target you do not need. Call `scenario_matrix` once.

```json
{
  "id":"11111111-1111-4111-8111-111111111111",
  "targets":[{"backend":"Child"},{"backend":"Sandbox"},{"backend":"HyperV"}]
}
```

Targets run in order. The first is the baseline. The response includes `runId`, `summary` and `difference` for each run. A STOP on one desktop allows the next test to run. A lost connection, cancellation or handoff can interrupt the comparison. Completed reports remain. Clear the checkbox to withdraw approval. Earlier actions are not undone.

For an existing app use `attach` in step 1. Supply the PID separately for each desktop, for example `{"backend":"HyperV","inputs":[{"step":1,"value":"4312"}]}`. Supply all other required inputs on each target. Prefer UI Automation selectors to pixel coordinates. Use `assert_element` to test a specific result. A successful snapshot only means the call completed.

Use `compare_runs` with two run IDs for a later comparison. Compare the outcome, failed step, operation sequence, duration and frame count. Review images separately. The test does not compare pixels or restore guest state. Guest image data per run is limited to 64 MiB. Keep recordings short.

For source-only scripts see [one-shot adapters](../backends/README.md). They have separate controls and policies.
