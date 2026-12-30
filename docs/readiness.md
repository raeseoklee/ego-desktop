# Ego Desktop 1.0 release checklist

**English** | [한국어](readiness.ko.md) · [Development tests](development.md)

The 0.9.0 development build is for evaluation. Keep a test record with the commit, installer SHA-256, OS build, DPI, locale, client version, expected result and actual result. Use synthetic data. Remove paths, account names and screenshots before sharing logs.

## Local evidence

- Codex CLI 0.178.0 and Claude Code 2.1.358 discovered all 12 named tools and called `session_status` against the packaged server. Claude Code used a local model fixture. Both tests confirmed Restricted access and offline control. No live input or cloud model was tested.
- English and Korean package tests passed. A temporary 0.4.0 to 0.9.0 upgrade preserved access, locale, resolution and update settings. Two local worker processes passed the MCP comparison test. No VM was involved.
- Release build and local checks passed in light and dark themes. Offscreen rendering covers English and Korean. It cannot verify Narrator, keyboard navigation or real monitor scaling.
- Offline MCP tests covered restricted defaults, temporary consent, pause, stale review, revocation during replay and comparison.
- `node tests/mcp.mjs --endurance` passed 1,000 scenario runs and 100 route cycles with simulated guest responses. This does not measure real desktop reliability.
- The read-only MCP soak ran 2,400 requests. It excludes preview, recording and the guest OS.

## Required before release

- [ ] Use a clean Windows test account. Install, upgrade from the public version, interrupt an update, recover settings and uninstall. Verify consent, preserved preferences and remaining data.
- [ ] Run a real Child Session, Windows Sandbox and Hyper-V guest. Compare one scenario across all three. Check disconnection, sleep, lock, reconnection, stale files and loss of foreground during input. Confirm no input reaches the parent or wrong app. Verify pause and handoff under load.
- [ ] Record supported Windows builds, display scales (100%, 125%, 150%, 200%), resolutions, keyboard layouts and app frameworks. Include Win32, WPF, WinForms, a browser and an app without UI Automation. Test keyboard-only operation, Narrator and high contrast.
- [ ] Check discovery and tool use in each supported client. Include Codex, Claude Desktop, Claude Code, VS Code, Cursor and Gemini CLI before claiming compatibility.
- [ ] Run `./tests/Monitor.ps1 -Bin <test-installation> -Hours 24 -Mode Tray` on a dedicated system. Repeat with IdlePreview and Active. Use a 72-hour run to check stability. Record CPU, memory growth, gaps, power source and separate VM costs. The monitor labels a workload. It does not create it.
- [ ] Complete independent security review, installer signature and provenance checks, and an external beta. Resolve critical issues. Retest the exact candidate before publishing a stable tag.
