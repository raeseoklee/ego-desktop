# Build and test Ego Desktop

**English** | [한국어](development.ko.md) · [Overview](../README.md) · [MCP reference](automation.md)

## Verify a development build

Use [the release checklist](readiness.md) to separate synthetic checks from real desktop measurements. Run the local suite twice. Set `$env:EGO_TEST_DARK='1'` for the second run. Remove that override afterward.

With trusted local installers and matching checksum files under `artifacts`, run `./tests/Upgrade.ps1 -From 0.4.0` in PowerShell 7. It installs both builds into one new temporary folder. It checks executable versions and compares the saved settings byte for byte. Package test mode skips shortcuts, uninstaller registration and app launch. Test a normal installation separately.

### Test the packaged MCP server with CLI clients

Use a trusted installation with the self-contained MCP executable. Install the client CLIs separately. From the repository root in PowerShell, set the installation directory and run each test.

```powershell
$env:EGO_TEST_BIN = Join-Path $env:LOCALAPPDATA 'Programs\Ego Desktop'
node tests/Clients.mjs codex
node tests/Clients.mjs claude
```

The tests use disposable profiles under `artifacts`. They check all 12 tool names and call `session_status` with a fresh offline policy. Codex uses the app server protocol. Claude Code uses a local HTTP fixture on a random loopback port to request the tool. Neither test starts a desktop or needs a paid model. An interrupted test can leave a temporary profile. Do not publish its contents.

### Measure a running desktop

Use PowerShell 7 and a dedicated installation. Run `./tests/Monitor.Tests.ps1` to check the sampler with synthetic counters. Start the workload manually. For a quick check, run `./tests/Monitor.ps1 -Bin $env:EGO_TEST_BIN -Mode Tray -SmokeSeconds 30`. For the full test, replace `-SmokeSeconds 30` with `-Hours 24`. Follow the [release checklist](readiness.md) for other modes.

The monitor follows the process in `host.pid` or the only running Ego Desktop host in that installation. To watch a specific dashboard, add `-WatchId` and its process ID. A restart interrupts the measurement. Check `artifacts/monitor-*/summary.json` and `samples.csv`. Only `Measured` indicates a full interval without detected gaps. Check the workload separately. CPU reflects processes visible at both ends of each interval. Short-lived processes can be missed. Memory includes private bytes for the watched host and a separate total across the installation. Measure VM costs separately.

## Run from source

Use Windows x64, PowerShell, Task Scheduler and the .NET 10 SDK with Windows Desktop. The scripts can use an SDK in `.dotnet`. The first build requires NuGet access. Run only one host at a time. Close the installed host before starting a development build.

Run these commands from the repository root. Approve elevation only for the machine setting. Start the host as a regular user.

```powershell
.\build.ps1
.\ChildSessions.ps1
.\Run.ps1 -ConnectOnly
```

The host starts hidden. Double-click the tray icon or run `.\Run.ps1 -Preview`. This example opens Character Map and reads its controls. Approve Character Map first in Restricted mode.

```powershell
.\Invoke-Child.ps1 @(
    @{op='launch';path="$env:windir\System32\charmap.exe"},
    @{op='snapshot'}
)
```

Host manages RDP and control transfer. Worker runs actions in the child session. Probe measures simultaneous input. Mcp exposes the local tools. Generated files and reports stay in `bin`. Disconnect the host before replacing files. For incremental builds, run `.\build.ps1 -Target Worker` or `.\build.ps1 -Target Mcp`.

## Interactive tests

- Run `.\Run.ps1 -WaitForInput`. Use your desktop for 21 seconds. After local activity, the probe tests 20 clicks and 20 keystrokes. It counts changes in input timestamps and foreground windows. It does not collect key values.
- Run `.\Test-WordPad.ps1` to test UI Automation, typing, saving, screenshots and RTF readback. Close the document before the next test.
- Run `node tests/mcp.mjs` to test MCP initialization, discovery, WordPad control and PNG delivery. Use the standard WordPad ribbon and an unobstructed editor. If WordPad is unavailable, use the dedicated fixture below.
- To test installed binaries, set `EGO_TEST_BIN` to the installation directory. Run `node tests/mcp.mjs 1280x720 1920x1080`.
- Run `.\Run.ps1 -Stop` to disconnect. Apps can remain open. Save your work and sign out of the child session. Run `.\ChildSessions.ps1 -Disable` to reverse the machine setting.

## Developer checks

```powershell
dotnet build src/Host -c Release
dotnet run --project tests/Local -c Release -- src/Host/bin/Release/net10.0-windows/EgoDesktop.dll
.\installer\Build.ps1
.\tests\Package.ps1
```

Run `.\tests\Soak.ps1 -Bin <published-directory>` in PowerShell 7 to sample a temporary MCP server during 2,400 read requests. The CSV under `artifacts/soak-*` reports cumulative CPU time, private memory, working set, handles and threads. This test excludes the host, live preview and recording.

The child test simulates cancellation, a handoff request and a policy change inside its own test directory. Set `EGO_TEST_BIN` to the published directory. Run `node tests/mcp.mjs --offline <fixture-directory>` to compare results. Use the directory that the child test prints. Only the completion markers and summaries are copied into the temporary MCP directory.

Connect an idle test desktop. Run `.\tests\ChildFixture.ps1 -ReadOnly` to start a temporary test app and check inspection and denials. For input and a masked screenshot, use `.\tests\ChildFixture.ps1 -IncludePointer -IncludeWindowCapture` on a clean test desktop. Outputs under artifacts may contain screen content.

For a separate MCP replay test, build the fixture with `-BuildOnly`. Create a new `artifacts/focus-<GUID>` directory. Copy the self-contained app build there. Add the `EgoFixture.*` files from `artifacts/fixture-stage`. Set `EGO_TEST_BIN` to that absolute directory. Use only this test host, with Restricted access allowing its EgoFixture.exe. Once connected, run `.\tests\ChildFixture.ps1 -NoBuild -McpReplay`. This saves a local scenario and checks two different inputs against the same editor. Use a new directory per trial.


## Release process

Use PowerShell 7, Node.js 22 or later, Inno Setup 6.7.3 and the [pinned SDK](../.github/actions/build-installer/action.yml). Each installer build uses a fresh directory to exclude personal reports and test data.

The [Windows workflow](../.github/workflows/windows.yml) builds and tests pushes to main and pull requests. It checks both setup languages and MCP discovery without a child desktop. Ordinary builds do not publish installers.

Complete interactive tests. Wait for main to pass. Confirm the version in `Directory.Build.props`. **Pushing the matching new stable tag at the tip of main publishes the release automatically.** See the [release checks](../SECURITY.md#release-maintainers).

## Test guest connections

The desktop build also publishes a self-contained x64 `GuestWorker.exe` and copies `GuestBridge.ps1`. The installed dashboard uses these files. The source scripts in `backends` remain separate.

Set `EGO_TEST_BIN` to the folder with the packaged binaries. Run the following commands on Windows in an interactive session. They do not connect to a VM, start Sandbox, inject input or capture your desktop.

```powershell
powershell.exe -NoProfile -File tests/GuestBridge.ps1
node tests/mcp.mjs --offline
node tests/GuestLoop.mjs
node tests/mcp.mjs --guest-loop
```

The bridge test runs the file exchange block locally under Windows PowerShell 5.1. Offline MCP tests simulate guest replies and revoke approval during replay. The loop tests run packaged workers in temporary directories. They check screen dimensions, pause and resume, a missing PID and comparison of two STOP results. These checks do not validate Windows authentication or rendering in a VM.

Before release, use [dedicated desktops](environments.md). On each, check connection, preview scaling, input, capture, pause during a batch, manual return and disconnect. Check that closing the dashboard stops guest work. Compare a successful and a deliberately failing assertion on different targets. Confirm that the VM stays running and that closing Sandbox removes guest state.

For a public beta, use a new `vX.Y.Z-beta.N` tag at the tip of main. N starts at 1. Match the project version. Pushing the tag publishes a GitHub pre-release and leaves the latest stable release in place.
