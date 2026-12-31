# Privacy policy

**English** | [한국어](PRIVACY.ko.md)

This policy covers the Ego Desktop Windows application, local MCP server and optional guest scripts. The project does not operate a telemetry endpoint, receive automatic crash reports or upload your sessions to its maintainer.

## Settings copies and activity

The 0.9.0-beta.2 development build stores SHA-256 digests of approved settings and temporary grants under `HKCU\Software\Ego Desktop\Approvals`, grouped by installation path digest. These records can remain after uninstall. They contain no screenshots or passwords.

If you confirm client registration, Quick setup backs up the entire existing MCP configuration beside the file. It can include credentials for other servers. App settings backups and recovery copies can contain allowed paths, file hashes, mask areas and permissions. Restore only trusted copies.

Launch approval files can include application paths. Activity events remain in `control.log` and its previous file. Report cleanup does not remove settings backups, activity logs or exported results. Protect the copies that you need and delete unused copies.

## Dashboard guest connections

The dashboard saves the selected environment and connection metadata in `environments.json` in the app directory. The `guests` folder carries steps, input values, guest policy, status, preview frames and results. Hyper-V uses PowerShell Direct to copy the worker and task files to a guest temporary folder. The app does not save the Windows prompt password in settings or send it to MCP. Live previews are unmasked. Interrupted connections can leave temporary files. Report cleanup does not cover transfer directories or guest temporary files.

## Who can see your data

- Automatic update checks are enabled by default. The dashboard and tray host share a local cache of public release metadata for 24 hours. Checks contact GitHub with your IP address and the EgoDesktop user agent. They send no screenshots, account identifiers or task data. Click the dashboard version to disable automatic checks. Manual checks still contact GitHub. Choosing to install downloads the installer to a temporary folder from GitHub and its asset hosts.

- A temporary task sends the child desktop through a local pipe for the current user. The stream includes other visible windows. It stops when you minimize or close the dashboard. The dashboard keeps these frames in memory and does not save them or forward them to MCP.
- The host connects to the Windows child session on localhost. It disables RDP clipboard and drive redirection. Both desktops use your Windows account and share access to its files, settings and credentials. Signing in can start other Windows applications.
- The bundled MCP server communicates over standard input and output. A client you authorize can start programs, send input, inspect UI text and receive results including logs and requested PNG screenshots. A full-screen capture can show unrelated windows. The client may send this data to a remote model or another service under its own policy. Check its permissions and retention settings before connecting.
- Applications you launch may access the network, save documents or sync data under their own settings. Copying an MCP configuration places the executable path on the Windows clipboard, which may have history or sync enabled.
- Optional PowerShell scripts can transfer commands and files to a selected Hyper-V VM or Windows Sandbox and copy results back. The Hyper-V adapter uses the supplied credential through PowerShell Direct. The supplied Sandbox configuration disables network and clipboard redirection. See the [guest guide](https://github.com/raeseoklee/ego-desktop/blob/main/backends/README.md).
- GitHub hosts the repository, downloads and issue discussions under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement). Windows services follow [Microsoft's privacy statement](https://privacy.microsoft.com/privacystatement).

## What stays on disk

The default installation folder is `%LOCALAPPDATA%\Programs\Ego Desktop`. Source builds normally use `bin` in the checkout.

| Data | Purpose and lifetime |
| --- | --- |
| Language, resolution, host log and session files | Restore preferences, coordinate control and diagnose connections. Some files persist after exit. |
| Task and step files | A temporary Windows scheduled task runs a batch in the child session. The MCP server writes commands to a run folder. The input file can include typed text and launch arguments. After each run, the server tries to remove the task and input file. A crash can leave them behind. |
| Run folders | Logs, UI labels, paths, process IDs, errors and reports can remain beside the executables. Reports omit typed text and launch arguments from the action list. Visible text and screenshots can still contain them. |
| Images and recordings | Allowed requests save PNGs or silent JPEG frames of the selected area. Window mode crops the visible screen. Overlapping windows can appear. Optional masking covers UI Automation password fields detected in that window. It cannot identify all sensitive content. |
| Access and privacy | `access.json` contains the chosen permissions, approved app paths and retention period. These settings apply to this installation. They do not hide the live preview or filter UI labels. |
| Updates | `updates.json` caches public release information. `updates.off` disables daily checks. The installer can remain in the Windows temporary folder after launch. |
| Saved scenarios | `scenarios` stores local templates when requested. Titles, paths, selectors, coordinates and actions can identify data. Replays require fresh PIDs, input text, key combinations and arguments. Treat templates as sensitive and remove unwanted JSON files manually. |
| Reports | Completed runs include an HTML report and a JSON summary. The default retention period of zero keeps reports. Set a positive number of days to expire completed reports. Cleanup runs when you open the dashboard, start MCP or save settings. **Delete reports** removes completed reports, logs and media in this installation. Partial runs and templates require separate cleanup. |

## Control and removal

Use only trusted clients and test data. **Take over** pauses automation at a cancellation point. **Disconnect** can leave applications running. Remove the MCP entry from your client and restart it to stop that integration. Save work and sign out of the child session to end it.

To uninstall, exit the app and remove Ego Desktop from Windows Settings → Apps → Installed apps. After checking for files you need, delete unwanted run folders, logs and preferences. Uninstalling does not remove copies held by other applications, guests, clients or backups. To reverse the machine setting, end the child session. Run `.\ChildSessions.ps1 -Disable` from the source repository with administrator approval.

For privacy concerns, contact the [maintainer](https://github.com/raeseoklee) privately. Never post personal data, screenshots, credentials or unredacted logs in public issues.
