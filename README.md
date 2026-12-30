# ego-desktop

[![License MIT](https://img.shields.io/badge/license-MIT-2457E6.svg)](LICENSE)

**English** | [한국어](README.ko.md)

[Download for Windows](https://github.com/raeseoklee/ego-desktop/releases/latest) · [Privacy policy](PRIVACY.md)

The Windows installer is unsigned.

Let an MCP agent use Windows apps on a separate desktop while you keep working on yours. Preview the agent’s screen, take control when you need to, then hand it back.

![Agent desktop preview with the active task indicator](docs/media/dashboard.png)

The screenshots use sample session data. Click the preview to enlarge it. The dashboard and viewer show who has control.

| Status | What it means |
| --- | --- |
| Agent idle | Connected and waiting. The preview is read-only. |
| Agent active | A blue glow appears while the worker runs an automation batch, including waits. The glow stays out of screenshots captured inside the child session. |
| Take over | You control the desktop. The border turns yellow and automation pauses. |

The labels remain visible with Windows animations disabled. High contrast mode omits the glow.

<details>
<summary>Compare resolutions before connecting</summary>

The dashboard draws the monitor containing the dashboard and the requested agent desktop at the same scale. Change the resolution to see how they compare. Once connected, the diagram switches to a live preview.

![Dashboard monitor and agent desktop drawn to scale](docs/media/comparison.png)

</details>

<details>
<summary>See the dashboard when you take control</summary>

Select **Take over**. The agent pauses and the preview border and tray icon turn yellow. In the viewer, select **Return to agent** to hand control back.

![Manual control with resolution settings disabled](docs/media/manual.png)

</details>

**Experimental.** The child session uses your Windows account. It shares access to files, settings and credentials. Use trusted clients and test data. See [security considerations](SECURITY.md).

## Windows app

The local host embeds the Windows RDP ActiveX control and connects to a [Windows child session](https://learn.microsoft.com/windows/win32/termserv/child-sessions). A worker inside that session handles UI Automation, mouse and keyboard input, and screenshots.

Run the x64 installer and open **Ego Desktop** from Start. Setup is per user and includes the runtime. English is the default. Choose Korean during setup or select **한국어** in the dashboard’s upper-right corner. Select **English** to switch back. The app remembers your choice.

The **Enable child sessions** button requests Windows elevation only for the machine-wide child-session setting. Click **Start session**, then **Test connection** to verify the guest pixel dimensions without taking a screenshot. While the dashboard is open, it shows a read-only thumbnail of the child desktop. Click it for a larger view. Minimize or close the dashboard to stop the thumbnail. Closing the control panel leaves a running session available from the tray.

The dashboard shows a progress bar while connecting and retries automatically if the first frame is delayed. It skips duplicate frames and refreshes the thumbnail less often on battery power, in the background or when the screen is still.

Use the resolution picker or enter a size such as `1536x864`. The default is 1920×1080. The actual desktop can change while idle, so inspect the app again before using coordinates. **Fit to window** preserves aspect ratio. **Actual size (100%)** displays native pixels and may require scrolling. Resizing the preview alone never resizes the guest. Settings and local reports can remain after uninstall.

Under **MCP server · stdio**, choose the format your client accepts. Use **Copy JSON** for `mcpServers` clients such as Claude Desktop, **Copy TOML** for `[mcp_servers.ego-desktop]`, or **Copy path** to set the command for a local stdio server with no arguments. Merge the entry with existing servers and restart the client.

The installed version bundles the host, worker and MCP server. The developer scripts and optional guest adapters are distributed in source form.

## Build and connect

Tested on Windows 11 Pro for Workstations x64 from a local console sign-in. You need the .NET 10 SDK with Windows Desktop, PowerShell and Task Scheduler. The host uses the Remote Desktop ActiveX control installed with Windows. Run these commands in the repository root.

```powershell
.\build.ps1
.\ChildSessions.ps1
.\Run.ps1 -ConnectOnly
```

The setup script asks for UAC when changing the machine setting. Start the host as your regular desktop user. Windows may ask you to authenticate. If a new connection fails after enabling the feature, save your work, sign out and back in locally. A nested RDP login failed during testing. Do not relax authentication policy.

The host starts hidden. Double-click its notification area icon for a read-only preview. Choose **Take over** to interact. The worker stops at the next cancellation check and releases its lock before the desktop opens. **Return to agent** or closing the viewer hides it. Interrupted commands are discarded. Apps keep running.

## Run a task

```powershell
.\Invoke-Child.ps1 @(
    @{op='launch';path="$env:windir\System32\charmap.exe"},
    @{op='snapshot'}
)
```

Begin each batch with `launch` (absolute path) or `attach` (child PID). Inspect the UI with `snapshot`. Use a unique selector for clicks and assertions or use child-screen pixels for pointer actions. Elevated windows, single-instance launchers and apps with incomplete UI Automation support may require different workflows.

## Access and automation

Before connecting an agent, open **Access & privacy**. The compatibility default is **Full access**, including arbitrary launches with arguments and desktop capture. For testing, choose **Restricted** and approve only trusted programs. **Observe only** limits inspection to approved running apps. Both desktops share your Windows account.

![Observe only with images disabled](docs/media/access.png)

See the [automation guide](docs/automation.md) for mouse actions, element selectors, recording limits, scenario replay and run comparisons.

## Updates

While the dashboard or tray host is running, Ego Desktop checks GitHub daily for a newer stable version. Click the version at the bottom of the dashboard to check now, view release notes or disable automatic checks. New versions appear there and can also trigger a tray notification.

Disconnect the child desktop and stop the Ego Desktop MCP server in your client before choosing **Download & install**. The app checks the installer against the immutable GitHub release's size and SHA-256 digest, then closes the dashboard and opens the interactive installer. Windows may warn about the unsigned publisher. See [release verification](SECURITY.md#release-verification) for independent provenance checks.

## Connect an MCP client

Configure a local stdio server using the absolute path to the published executable. For a source build use the executable under bin. The packaged version runs directly from the install directory.

```json
{
  "mcpServers": {
    "ego-desktop": {
      "command": "C:\\projects\\ego-desktop\\bin\\EgoDesktop.Mcp.exe"
    }
  }
}
```

1. Call **session_status** to read parent and child IDs and control state. Call **session_start** if offline.
2. Send **desktop_run** an object such as `{"steps":[{"op":"attach","pid":1234},{"op":"snapshot"},{"op":"capture"}]}`. Replace 1234 with the child app PID. A batch accepts up to 64 steps and has a 50-second deadline. Results contain text and PNG content blocks.
3. Use **session_resize** with integer width and height while idle. **session_check** measures the desktop in the child and compares it to the reported resolution. You can also run `EgoDesktop.Mcp.exe --check`.
4. Call **session_handoff** to request manual interaction. Wait for the user to return control and inspect the app again before continuing.

## Verification and shutdown

- `.\Run.ps1 -WaitForInput` runs a 20-click and 20-key probe after detecting local activity. Keep using your desktop for 21 seconds. The summary counts changes in sampled last-input timestamps and foreground windows. It does not collect the actual keys.
- `.\Test-WordPad.ps1` checks UIA, typing, saving, screenshots and RTF readback. It leaves the test document open. Close it before running the next test.
- `node tests/mcp.mjs` exercises MCP initialization, tool discovery, real WordPad control and PNG delivery. Requires Node.js 22 and WordPad. WordPad tests assume the standard WordPad ribbon layout and an unobstructed editor. Some Windows installations do not include WordPad.
- `.\Run.ps1 -Stop` disconnects the host. A disconnected child can keep running. Save work before signing out. To undo the machine setting after the child session ends, run `.\ChildSessions.ps1 -Disable`.

## Project layout

Host manages the hidden RDP view and user handoff. Worker executes actions, Probe measures simultaneous input, and Mcp exposes the local tool contract. PowerShell scripts build the solution and run standalone tests. Runtime files stay under the ignored bin directory.

## License

Ego Desktop is available under the [MIT License](LICENSE). See [third-party notices](THIRD-PARTY-NOTICES.md) for dependency licenses.

## CS evidence

Choose **Preview** from the host tray menu or run `.\Run.ps1 -Preview` to view the child desktop with input disabled. Use **Take over** for manual input. The small preview appears automatically while the connected dashboard is visible.

Add `{"op":"record"}` after focusing the target and `{"op":"stop_record"}` before closing or switching apps. Recording samples the configured window or desktop at action boundaries and during waits, at most four frames per second and 240 frames per batch. A long blocking action can leave gaps. This is a silent sequence of JPEG frames with timed playback and seeking in **report.html**. No codec or web server is required. Keep the report beside its frames.

Each completed worker batch writes an outcome, elapsed times, attempted actions and failure details to its run directory. A timeout or process crash may leave only partial logs. The report omits typed text and launch arguments. Images and UIA logs are sensitive. Review evidence before sharing.

## Guest backends

The [guest guide](backends/README.md) covers one-shot Sandbox and Hyper-V runs. Guest execution is explicitly launched from PowerShell. MCP controls the local child session and does not accept VM credentials.

## Development

Use `.\build.ps1 -Target Worker` or `.\build.ps1 -Target Mcp` for incremental development. Disconnect the host before replacing its files. A local SDK in .dotnet is supported. Build output under bin is generated and excluded from version control. A clean build needs network access for NuGet packages. Build the self-contained setup with `.\installer\Build.ps1` and Inno Setup 6.7.3. The package script uses a fresh staging directory to exclude private reports and test outputs. To exercise the installed binaries, set EGO_TEST_BIN to the install directory and run `node tests/mcp.mjs 1280x720 1920x1080`. Do not run the development host and installed host simultaneously.

## Continuous integration

[Windows installer](https://github.com/raeseoklee/ego-desktop/actions/workflows/windows.yml) builds on pushes to main and pull requests. The workflow tests English and Korean setup in temporary directories and checks MCP discovery without opening a child session. Run the same checks locally with PowerShell 7, Node.js 22 or newer and the reviewed SDK version in the workflow.

```powershell
.\installer\Build.ps1
.\tests\Package.ps1
```

Run the interactive tests before tagging. After main passes, push a new stable tag like `v0.2.3` at the tip of main matching the version in Directory.Build.props. The workflow validates the installer, attests its SHA-256 digest and **publishes the release automatically**. Ordinary builds do not upload installers. See [verification and dependency updates](SECURITY.md#release-verification).
