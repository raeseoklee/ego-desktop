# ego-desktop

Automate a Windows app in a separate interactive desktop while you keep working in your own session. The local host embeds the Windows RDP ActiveX control and connects to a [Windows child session](https://learn.microsoft.com/windows/win32/termserv/child-sessions). A worker inside that session handles UI Automation, mouse and keyboard input, and screenshots.

**Experimental.** The child session uses your Windows account. It shares access to files, settings and credentials. Use trusted clients and test data. See [security considerations](SECURITY.md).

## Windows app

[한국어 설치 및 사용 안내](GUIDE.ko.md)

Open the x64 setup executable, then launch **Ego Desktop** from Start. Setup is per user and includes the runtime. The **기능 켜기** button requests Windows elevation only for the machine-wide child-session setting. Click **세션 시작**, then **연결 테스트** to verify the guest pixel dimensions without taking a screenshot. The desktop stays hidden until you request a preview. Closing the control panel leaves a running session available from the tray.

Use the resolution picker or enter a size such as `1536x864`. The default is 1920×1080. The actual desktop can change while idle, so inspect the app again before using coordinates. **창에 맞춤** preserves aspect ratio. **원본 100%** displays native pixels and may require scrolling. Resizing the preview alone never resizes the guest. Settings and local reports can remain after uninstall.

Copy the Codex TOML or JSON snippet into your client config and restart the client. The installed version bundles the host, worker and MCP server. The developer scripts and optional guest adapters are distributed in source form.

## Build and connect

Tested on Windows 11 Pro for Workstations x64 from a local console sign-in. You need the .NET 10 SDK with Windows Desktop, PowerShell, Task Scheduler, and the .NET Framework 4.8 SDK tools for AxImp.exe. The build generates COM wrappers locally from Windows. Run these commands in the repository root.

```powershell
.\build.ps1
.\ChildSessions.ps1
.\Run.ps1 -ConnectOnly
```

The setup script asks for UAC when changing the machine setting. Start the host as your regular desktop user. Windows may ask you to authenticate. If a new connection fails after enabling the feature, save your work, sign out and back in locally. A nested RDP login failed during testing. Do not relax authentication policy.

The host starts hidden. Double-click its notification area icon or choose **Take over**. The worker stops at the next cancellation check and releases its lock before the desktop opens. **Return to agent** or closing the viewer hides it. Interrupted commands are discarded. Apps keep running.

## Run a task

```powershell
.\Invoke-Child.ps1 @(
    @{op='launch';path="$env:windir\System32\charmap.exe"},
    @{op='snapshot'}
)
```

Start each batch with launch (absolute executable path, optional args) or attach (child PID). Use the resulting UI tree and a fresh screenshot to choose coordinates. Additional operations include maximize, minimize, click (x, y in child screen pixels), type (text), press (WinForms key names such as ControlKey+S), wait (ms), and capture. Keyboard input and capture require foreground ownership. Click checks the window at the target point. Single-instance apps, launchers that exit immediately, elevated dialogs and apps with incomplete UIA support may require different workflows.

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

No license has been selected. Review redistribution rights and dependency licenses before publishing a release.

## CS evidence

Choose **Live preview** from the host tray menu or run `.\Run.ps1 -Preview` to view the child desktop with input disabled. Use **Take over** for manual input. The preview is opt-in.

Add `{"op":"record"}` after focusing the target and `{"op":"stop_record"}` before closing or switching apps. Recording samples the primary desktop at action boundaries and during waits, at most four frames per second and 240 frames per batch. A long blocking action can leave gaps. This is a silent sequence of JPEG frames with timed playback and seeking in **report.html**. No codec or web server is required. Keep the report beside its frames.

Each completed worker batch writes an outcome, elapsed times, attempted actions and failure details to its run directory. A timeout or process crash may leave only partial logs. The report omits typed text and launch arguments. Images and UIA logs are sensitive. Review evidence before sharing.

## Guest backends

The [guest guide](backends/README.md) covers one-shot Sandbox and Hyper-V runs. Guest execution is explicitly launched from PowerShell. MCP controls the local child session and does not accept VM credentials.

## Development

Use `.\build.ps1 -Target Worker` or `.\build.ps1 -Target Mcp` for incremental development. Disconnect the host before replacing its files. A local SDK in .dotnet is supported. Build output under bin is generated and excluded from version control. A clean build needs network access for NuGet packages. Build the self-contained setup with `.\installer\Build.ps1` and Inno Setup 6.7.3. The package script uses a fresh staging directory to exclude private reports and test outputs. To exercise the installed binaries, set EGO_TEST_BIN to the install directory and run `node tests/mcp.mjs 1280x720 1920x1080`. Do not run the development host and installed host simultaneously.
