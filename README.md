# Ego Desktop

[![Download Stable v0.4.0 for Windows x64](docs/media/stable.svg)](https://github.com/raeseoklee/ego-desktop/releases/download/v0.4.0/EgoDesktop-0.4.0-win-x64.exe) [![Download Beta v0.9.0-beta.2 for Windows x64](docs/media/beta.svg)](https://github.com/raeseoklee/ego-desktop/releases/download/v0.9.0-beta.2/EgoDesktop-0.9.0-beta.2-win-x64.exe)

[![Windows build status](https://img.shields.io/github/actions/workflow/status/raeseoklee/ego-desktop/windows.yml?branch=main&label=build&style=flat)](https://github.com/raeseoklee/ego-desktop/actions/workflows/windows.yml) [![MIT license](https://img.shields.io/github/license/raeseoklee/ego-desktop?style=flat)](LICENSE) [![Windows installer downloads (.exe only)](https://raw.githubusercontent.com/raeseoklee/ego-desktop/badges/downloads.svg)](https://github.com/raeseoklee/ego-desktop/releases) [![Verify GitHub Actions provenance](https://img.shields.io/badge/provenance-GitHub%20Actions-116a52)](SECURITY.md)

[![Windows x64](https://img.shields.io/badge/Windows-x64-0078D4)](GUIDE.md) [![.NET 10](https://img.shields.io/badge/%2ENET-10-512BD4)](Directory.Build.props) [![MCP over stdio](https://img.shields.io/badge/MCP-stdio-2563EB)](docs/automation.md) [![English and Korean UI](https://img.shields.io/badge/UI-English%20%7C%20%ED%95%9C%EA%B5%AD%EC%96%B4-00796B)](GUIDE.md)

<details>
<summary>GitHub activity and repository stats</summary>

[![Stars](https://img.shields.io/github/stars/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/stargazers) [![Forks](https://img.shields.io/github/forks/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/forks) [![Contributors](https://img.shields.io/github/contributors/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/graphs/contributors) [![Open issues](https://img.shields.io/github/issues/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/issues) [![Open pull requests](https://img.shields.io/github/issues-pr/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/pulls)

[![Last commit](https://img.shields.io/github/last-commit/raeseoklee/ego-desktop/main?style=flat)](https://github.com/raeseoklee/ego-desktop/commits/main/) [![Monthly commits](https://img.shields.io/github/commit-activity/m/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/graphs/commit-activity) [![Top language C#](https://img.shields.io/github/languages/top/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/tree/main/src) [![Repository size](https://img.shields.io/github/repo-size/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/tree/main)

</details>

**English** | [한국어](README.ko.md) · [Latest stable release](https://github.com/raeseoklee/ego-desktop/releases/latest) · [Setup](GUIDE.md) · [MCP reference](docs/automation.md) · [Security](SECURITY.md) · [Privacy](PRIVACY.md) · [Website](https://raeseoklee.github.io/ego-desktop/) · [MCP Registry](https://registry.modelcontextprotocol.io/v0.1/servers/io.github.raeseoklee%2Fego-desktop/versions/latest) · [llms.txt](llms.txt)

Ego Desktop is a local Model Context Protocol (MCP) server for Windows desktop automation. By default, an AI agent operates apps in a separate [Windows child session](https://learn.microsoft.com/windows/win32/termserv/child-sessions). You can keep typing and using your mouse on your own desktop.

For example, the agent can look up stock levels in an inventory app while you write a report.

> [!WARNING]
> **Experimental.** Child and parent desktops use the same Windows account. They share access to files, settings and credentials. The beta starts in **Restricted** mode when no policy is saved. It blocks capture and recording by default. After upgrading from an earlier version, review and save your permissions in **Access & privacy** before connecting. The public 0.4.0 installer defaults to **Full access**, which permits arbitrary programs and arguments. Use test data.

> **[Download the Windows x64 beta · v0.9.0-beta.2](https://github.com/raeseoklee/ego-desktop/releases/tag/v0.9.0-beta.2)** · [Quick setup and scenarios](docs/workspace.md) · [Verification status](docs/readiness.md)
>
> Install the beta manually. Back up settings and scenarios first. Setup replaces the installed version. The updater offers stable releases only. Sandbox, Hyper-V and long sessions still need real-world testing. [Report issues](https://github.com/raeseoklee/ego-desktop/issues) without private data or raw logs.

## What can I ask my agent to do?

Approve the test app first. Send a request like these to your MCP client. Replace the sample names and data with your test values.

| Use case | Example request |
| --- | --- |
| **Check form validation** | “Leave the customer name blank. Select Save. Check for a message that asks for a name. Stop if the app creates a customer.” |
| **Reproduce a support issue** | “Open Order Details at 1280 × 720. Check whether I must scroll to see Refund. Capture only the window. Do not select Refund.” |
| **Repeat a lookup** | “Search the test inventory app for A-100, A-200 and A-300. Put the displayed stock counts in a table. List missing items separately.” |
| **Test an app upgrade** | “Review the saved order search scenario. Run it on the new version. Compare it with the previous run. Report the failed step and the time difference.” |

Your agent interprets the request and calls Ego Desktop tools. Screenshots require image permission. Use an agent that can inspect images for visual layout checks.

![Ego Desktop dashboard with a live preview and a blue border during agent activity](docs/media/dashboard.png)

The screenshots use sample data. Click the preview to enlarge it.

## How do I get started?

1. Download `EgoDesktop-<version>-win-x64.exe` from [the beta release](https://github.com/raeseoklee/ego-desktop/releases/tag/v0.9.0-beta.2). The installer is unsigned. [Verify its origin](SECURITY.md#release-verification) before you run it.
2. Install Ego Desktop for your account. The installer includes the .NET runtime. Open **Ego Desktop** from Start.
3. Open **Access & privacy**. Select the apps that the agent can use. Set the capture and recording permissions.
4. Select **Child Session** under **Execution environment**. Select **Enable child sessions** if necessary. This changes a machine setting and requires administrator approval. For guests, see [Environment use cases and scenario comparison](docs/environments.md).
5. Select **Start session**. If Windows asks you to sign in, use the Windows dialog. Select **Test connection** to check the resolution.
6. Copy the JSON, TOML or command path from **MCP server · stdio**. [Configure your MCP client](GUIDE.md#connect-an-mcp-client) and restart it.

Try this request first. It does not require a screenshot or keyboard input.

> Use ego-desktop to call session_status and session_check. Report the control owner and the measured resolution. Do not change the desktop.

## What can an agent do?

| Task | MCP tools | Result |
| --- | --- | --- |
| Check or connect | `session_status`, `session_start`, `session_check` | Read permissions, session IDs and control state. Verify the actual resolution. |
| Change the test display | `session_resize` | Set the pixel dimensions of an idle Child Session. |
| Operate an app | `desktop_run` | Launch or attach, find controls, click, type, scroll, drag, assert conditions and capture evidence. |
| Ask for user input | `session_handoff` | Request manual control. Only the user can return control to the agent. |
| Repeat a test | `scenario_save`, `scenario_list`, `scenario_run` | Review saved steps and supply fresh inputs for each run. |
| Compare desktops | `scenario_matrix` | Replay a saved scenario across approved connections. Compare each result with the first. |
| Compare results | `compare_runs`, `run_details` | Compare outcomes, steps, duration and frame counts. Inspect the failed operation. |

See the [step reference and replay example](docs/automation.md). The server uses local standard input and output. It opens no network listener. Your MCP client can send results to a remote model.

## Do I need to write UI Automation code?

Usually, no. The Ego Desktop worker includes a Windows UI Automation (UIA) client. If the target app exposes its controls through UIA, you can test them without changing the app.

> Find the Name field and Save button in the test app's customer form. Check whether Save is enabled. Do not click it.

The agent can inspect controls with `snapshot`, locate the button with `find` and check its state with `assert_element`. This check needs no screenshot.

A custom grid might expose only the whole table. In that case, the agent cannot select a cell by name. Use a window capture to locate the cell, or ask the app developer to expose individual cells. See [how to check UIA support](docs/automation.md#check-uia-support).

## Which access mode should I use?

| Mode | Programs and input | Images |
| --- | --- | --- |
| **Observe only** | Inspect approved running apps. Launch, input and MCP resize are blocked. | Off or target window |
| **Restricted** (new default) | Launch approved executables without arguments. Attach to approved apps and operate their controls. | Off or target window |
| **Full access** | Launch programs with arguments and control apps in the child session. | Off, target window or desktop |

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

## Should I use a child session, Windows Sandbox or Hyper-V?

Version 0.4.0 adds an environment selector to the installed dashboard. Version 0.3.0 supports Child through MCP. Real guest connections still need end-to-end validation.

| Compare | Windows child session | Windows Sandbox | Hyper-V |
| --- | --- | --- | --- |
| Use case | Repeat a stock check while you work | Check the first launch on a clean desktop | Reproduce a customer issue on a specific Windows build |
| Connect | Dashboard or MCP | Open a new Sandbox from the dashboard | Choose a running test VM and sign in |
| Take over | Use the viewer | Wait for pause, then use the Sandbox window | Wait for pause, then use the VM console |
| Resolution | Set in the dashboard or MCP | Set in guest, read in dashboard | Set in guest, read in dashboard |
| Data | Shares your account and files | Closing Sandbox discards guest changes | Changes can persist in the VM |

**Save the test once and run it on several desktops.** Connect at least two and allow scenarios across connected desktops. Ask your agent, “Run the saved order search test on Child and the test VM. Compare the failed step and duration.” See [Environment use cases and scenario comparison](docs/environments.md) for MCP examples.

## How do updates work?

The dashboard and tray host check GitHub daily. Click the dashboard version to check now or disable automatic checks. Choose **Download & install** to start an update. First disconnect the session and stop the MCP server in your client. The app verifies the release and installer digest before opening the setup wizard. [Update instructions](GUIDE.md#updates) cover older versions.

## Build, test and contribute

[Changes and upgrade instructions for 0.3.0](docs/releases/v0.3.0.md)

See the [developer guide](docs/development.md) for builds, integration tests and the release workflow. See [release notes](https://github.com/raeseoklee/ego-desktop/releases) for published versions. Report security concerns [privately](SECURITY.md).

Ego Desktop uses the [MIT license](LICENSE). Dependencies retain their own [license terms](THIRD-PARTY-NOTICES.md).
