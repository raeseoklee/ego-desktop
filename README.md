# Ego Desktop

**English** | [한국어](README.ko.md) · [Windows x64 installer](https://github.com/raeseoklee/ego-desktop/releases/latest) · [Setup](GUIDE.md) · [MCP reference](docs/automation.md) · [Security](SECURITY.md) · [Privacy](PRIVACY.md) · [llms.txt](llms.txt)

Ego Desktop is a local Model Context Protocol (MCP) server for Windows desktop automation. An AI agent operates apps in a separate [Windows child session](https://learn.microsoft.com/windows/win32/termserv/child-sessions). You can keep typing and using your mouse on your own desktop.

Use it to test desktop software, reproduce support issues or repeat a task in an app without an API. You can watch the agent, take control and review the results.

> [!WARNING]
> **Experimental.** Both desktops use the same Windows account. They share access to files, settings and credentials. The default **Full access** mode permits arbitrary programs and arguments. Select **Restricted** before connecting a trusted client. Use test data.

![Ego Desktop dashboard with a live preview and a blue border during agent activity](docs/media/dashboard.png)

The screenshots use sample data. Click the preview to enlarge it.

## How do I get started?

1. Download `EgoDesktop-<version>-win-x64.exe` from [GitHub Releases](https://github.com/raeseoklee/ego-desktop/releases/latest). The installer is unsigned. [Verify its origin](SECURITY.md#release-verification) before you run it.
2. Install Ego Desktop for your account. The installer includes the .NET runtime. Open **Ego Desktop** from Start.
3. Open **Access & privacy**. Select the apps that the agent can use. Set the capture and recording permissions.
4. Select **Enable child sessions** if necessary. This changes a machine setting and requires administrator approval.
5. Select **Start session**. If Windows asks you to sign in, use the Windows dialog. Select **Test connection** to check the resolution.
6. Copy the JSON, TOML or command path from **MCP server · stdio**. [Configure your MCP client](GUIDE.md#connect-an-mcp-client) and restart it.

Try this request first. It does not require a screenshot or keyboard input.

> Use ego-desktop to call session_status and session_check. Report the control owner and the measured resolution. Do not change the desktop.

## What can an agent do?

| Task | MCP tools | Result |
| --- | --- | --- |
| Check or connect | `session_status`, `session_start`, `session_check` | Read permissions, session IDs and control state. Verify the actual resolution. |
| Change the test display | `session_resize` | Set the pixel dimensions while the session is idle. |
| Operate an app | `desktop_run` | Launch or attach, find controls, click, type, scroll, drag, assert conditions and capture evidence. |
| Ask for user input | `session_handoff` | Request manual control. Only the user can return control to the agent. |
| Repeat a test | `scenario_save`, `scenario_list`, `scenario_run` | Review saved steps and supply fresh inputs for each run. |
| Compare results | `compare_runs` | Compare outcomes, steps, duration and frame counts. Review images separately. |

See the [step reference and replay example](docs/automation.md). The server uses local standard input and output. It opens no network listener. Your MCP client can send results to a remote model.

## Which access mode should I use?

| Mode | Programs and input | Images |
| --- | --- | --- |
| **Observe only** | Inspect approved running apps. Launch, input and MCP resize are blocked. | Off or target window |
| **Restricted** | Launch approved executables without arguments. Attach to approved apps and operate their controls. | Off or target window |
| **Full access** (default) | Launch programs with arguments and control apps in the child session. | Off, target window or desktop |

Recording requires separate permission. Window capture can include overlapping windows. Optional masking covers password fields that Windows UI Automation detects. [Check what the app stores](PRIVACY.md) before sharing results.

![Access and privacy settings with Observe only selected](docs/media/access.png)

## Can I take control while the agent works?

Yes. Select **Take over**. The worker stops at its next cancellation check. The border turns yellow when you have control. Select **Return to agent** when you finish. The agent must inspect the app again. Interrupted steps do not resume automatically.

<details>
<summary>Compare the two screen sizes before connecting</summary>

![Monitor and agent desktop at the same scale](docs/media/comparison.png)

</details>

<details>
<summary>See the dashboard during manual control</summary>

![Yellow border and disabled resolution settings during manual control](docs/media/manual.png)

</details>

## Which Windows systems have you tested?

We tested Windows 11 Pro for Workstations x64 with a local sign-in. Windows must provide child sessions, the Remote Desktop ActiveX control and Task Scheduler. The installer accepts x64-compatible Windows builds from 19041. Other editions and builds need separate testing.

**Can the agent work after I disconnect?** In our test, the parent session remained signed in but disconnected. The child session connected, accepted input and returned screenshots. We also replayed a scenario twice. Signing out or restarting Windows can end this setup. See [connection limits and troubleshooting](GUIDE.md#troubleshooting).

**Do I need a VM?** The local MCP server uses one child session without a VM. Use an isolated test machine for untrusted software. The optional [Windows Sandbox and Hyper-V scripts](backends/README.md) run separate, finite tasks.

## How do updates work?

The dashboard and tray host check GitHub daily. Click the dashboard version to check now or disable automatic checks. Choose **Download & install** to start an update. First disconnect the session and stop the MCP server in your client. The app verifies the release and installer digest before opening the setup wizard. [Update instructions](GUIDE.md#updates) cover older versions.

## Build, test and contribute

[Changes and upgrade instructions for 0.3.0](docs/releases/v0.3.0.md)

See the [developer guide](docs/development.md) for builds, integration tests and the release workflow. See [release notes](https://github.com/raeseoklee/ego-desktop/releases) for published versions. Report security concerns [privately](SECURITY.md).

Ego Desktop uses the [MIT license](LICENSE). Dependencies retain their own [license terms](THIRD-PARTY-NOTICES.md).
