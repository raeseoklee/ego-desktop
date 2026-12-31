# Set up a test workspace

> **Upgrading from an earlier version?** Before you connect a client, open **Access & privacy** in the dashboard. Review approved apps, capture and recording. Save to confirm the previous settings.

**English** | [한국어](workspace.ko.md) · [1.0 checklist](readiness.md)

These steps apply to the 0.9.0-beta.2 build. Use a test account and sample data.

1. Open **Quick setup**. Run diagnostics. Check the selected environment before you connect. A child session uses your Windows account. A guest needs its own test app.
2. Review access. With no saved policy, Restricted blocks launch arguments and starts with an empty list. Approve a trusted executable for each target. Review a changed local binary again. For a pending launch, approve once or for the connection and retry. Temporary consent expires. Use the saved list for repeated tests.
3. Select a client and check both paths before you confirm. The list uses configuration directories for Claude Desktop, Cursor, VS Code and Codex. It cannot verify installation. Close the client before registration. Use manual configuration for custom profiles, JSON with comments or complex TOML. To undo registration, close the client and remove only the Ego Desktop entry. Restore the adjacent backup only if you can discard later changes.
4. Restart the client. Start the session. Run **Test connection**. Ask the client to call `session_status` and `session_check`. Check the target and size before you send input.

## Run the same test twice

![Scenario editor in dark mode](media/library.png)

Open **Scenarios & runs**. Create a test or import a trusted template. Check the executable path, selectors, keys and coordinates. For example, attach to a test editor, type sample text and inspect the result. Supply the current PID and text at run time. Keep secrets out of templates.

Save, select the connected targets and review the values for each. Enable comparison on the dashboard for multiple targets. Runs are sequential. If the file or connection changes, review again. Disable comparison afterward.

Select two completed runs. Pixel comparison needs an image in each run. Enable capture only if needed. The viewer compares the first captures at equal dimensions up to 10 million pixels. A change in focus, time or theme can change pixels. Check the steps before you report a defect. Protect exported reports separately.

## Stop and recover

Use the dashboard pause button or Ctrl+Alt+Pause while the dashboard has registered the shortcut. Review each desktop before returning control. A pause cannot undo completed input.

Export settings in **Quick setup**. Close connections and MCP servers before you restore. Check permissions in any backup. Restore changes access, resolution, language and update checks. Keep separate copies of scenarios and reports. If an update stops early, check the version at restart. Retry the update or restore settings. Settings recovery does not reinstall the previous executable.
