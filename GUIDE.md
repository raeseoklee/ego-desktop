# Install and use Ego Desktop

> **Upgrading from an earlier version?** Before you connect a client, open **Access & privacy** in the dashboard. Review approved apps, capture and recording. Save to confirm the previous settings.

**English** | [한국어](GUIDE.ko.md) · [Overview](README.md) · [MCP reference](docs/automation.md)

In version 0.4.0, use **Execution environment** to select a desktop. The steps below use Child Session. For Sandbox or Hyper-V, see [Environment use cases and scenario comparison](docs/environments.md).

For the 0.9.0-beta.2 build, see [Quick setup](docs/workspace.md). Stop the client before you register it. The manual instructions below still apply.

## Install the Windows app

1. [Download the x64 beta installer](https://github.com/raeseoklee/ego-desktop/releases/tag/v0.9.0-beta.2). [Verify the build](SECURITY.md#release-verification) before opening the unsigned file.
2. Run setup with your Windows account. Setup includes the runtime. The default language is English.
3. Open **Ego Desktop** from Start. Select **한국어** or **English** to change the language. The app saves your choice.
4. Open **Access & privacy**. Select **Restricted** and add a trusted test executable. Disable images unless you need them.
5. Select **Enable child sessions** if available. Approve the Windows prompt only for this machine setting.
6. Select **Start session**. Enter credentials only in the Windows sign-in dialog.
7. Select **Test connection**. Check the actual resolution. This test sends no input and takes no screenshots.

> [!WARNING]
> In 0.9.0-beta.2, new installations use **Restricted** with no apps approved and images off. The **Full access** mode allows programs to run with your account privileges. Both desktops share data. Use a disposable test machine for untrusted software.

## Connect an MCP client

Under **MCP server · stdio**, select one format. Preserve your other server entries.

| Button | Destination |
| --- | --- |
| **Copy JSON** | Add the `ego-desktop` entry to `mcpServers` in clients such as Claude Desktop. |
| **Copy TOML** | Add the `[mcp_servers.ego-desktop]` section to your client's configuration, such as Codex `config.toml`. |
| **Copy path** | Set the server name to `ego-desktop`. Use the copied path as the stdio command. Leave arguments empty. |

For example, replace the path below with the actual path for your account. Keep the doubled backslashes in JSON.

```json
{
  "mcpServers": {
    "ego-desktop": {
      "command": "C:\\Users\\YourName\\AppData\\Local\\Programs\\Ego Desktop\\EgoDesktop.Mcp.exe"
    }
  }
}
```

Restart the client. Ask it to call `session_status` and `session_check`. The child ID must differ from the parent ID. Compare the returned dimensions with the dashboard.

## Set the test resolution

Before connecting, the dashboard compares the current monitor and the child screen at the same scale. Select **Desktop resolution** or enter a size such as `1536x864`. Select **Apply** when automation and manual control are idle.

- The default is 1920 × 1080. The minimum is 800 × 600. Each side can have up to 4096 pixels. The total limit is 8,847,360 pixels.
- Windows can reject a requested size. Read the actual dimensions again before using coordinates.
- **Fit to window** preserves the aspect ratio. **Actual size (100%)** displays native pixels. Scroll to see a larger desktop. Changing the preview size does not change the test resolution.

## Monitor and interrupt work

Click the live thumbnail to enlarge it. Minimize or close the dashboard to stop thumbnail updates. The host stays in the notification area. Double-click its icon to open **Preview**.

| Indicator | Meaning |
| --- | --- |
| Read-only preview | You can watch the child desktop without sending input. |
| Blue glow and tray dot | The worker is processing a batch, including waits. Connection checks and thumbnail refreshes do not activate the indicator. |
| Yellow border and tray icon | You have manual control. Resolution changes are disabled. |

The glow does not appear in child screenshots. High contrast mode omits it. Text labels remain available when animations are off. The dashboard skips duplicate frames. It reduces refreshes on battery power, in the background and on still screens.

Select **Take over** to interrupt a batch. Wait for the worker to release control. Select **Return to agent** or close the viewer to release manual control. Check the app state before continuing. The agent cannot resume interrupted commands automatically.

## Troubleshooting

- **No first frame.** The dashboard shows progress and retries automatically. After 20 seconds, check the Windows sign-in prompt and connection.
- **First connection fails.** Save your work and sign out. Sign in locally and try again. A nested RDP sign-in failed in testing. Keep authentication policies in place.
- **Lost foreground.** Confirm the PID and window. Use [the focus step](docs/automation.md) before input. A visible window can lack keyboard focus.
- **Cannot find a control.** Check for elevated dialogs, launchers that exit immediately and single-instance apps. Some apps expose few UI Automation controls.

## Updates

Versions through 0.2.3 require a manual upgrade. Download and [verify the installer](SECURITY.md#release-verification). Close the app and its MCP server. Run setup with the same Windows account.

From 0.3.0, click the version on the dashboard to check GitHub or disable daily checks. The tray can also show a notification. Disconnect all desktops and stop the MCP server before selecting **Download & install**. The app checks the size and SHA-256 digest. It then closes the dashboard and opens the unsigned installer. Complete setup and restart your client.

## Disconnect or uninstall

Save your work first. **Disconnect** closes the connection. Apps can keep running. Sign out inside the child desktop to end the session. See [data retention and removal](PRIVACY.md) for reports, preferences, client settings and the machine-wide setting.
