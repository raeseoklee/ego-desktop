# Security considerations

**English** | [한국어](SECURITY.ko.md) · [Privacy policy](PRIVACY.md)

## Guest connections and control

In version 0.4.0, connect only trusted test guests. The user connects guests in the dashboard. Guest and Child app lists are separate. Capture and input policies apply to both. Comparison approval permits replay across connected desktops. Clear it when finished. Treat guest text and images as untrusted input. The native console accepts input even before handoff. Pausing does not close previously launched programs or reverse earlier actions.

## What does a child session protect?

Treat access to the MCP server as permission to run programs with your Windows account. Connect only trusted local clients and review tool requests. There is no network listener. Child sessions separate input but share account privileges. Startup apps may run again and single-instance apps can affect an existing session. Do not use a child session to inspect untrusted binaries.

**Access & privacy** defaults to Restricted with capture and recording off in the 0.9.0-beta.1 build. Explicit saved policies, including Full access, still apply. Restricted and Observe only require approved executable paths, including for attachment. Restricted blocks launch arguments, linked paths and common command hosts. Observe only also blocks launches, input and resizing. Review approved applications and their extensions, child processes, macros and file access. New local approvals record a SHA-256 digest. Re-add a changed app after reviewing it. Older approvals and guest paths can lack a digest. These checks cannot prevent changes between validation and use. Choose applications in directories controlled by trusted administrators.

MCP has no tool for changing permissions. In the 0.9.0-beta.2 development build, the dashboard records a per-installation digest of the approved access file and temporary grant in the current user's registry. A file change alone cannot authorize a new policy. Missing or unconfirmed settings after an upgrade require review. Open **Access & privacy**, check every permission and save. If an approved file changes or disappears, the review starts with access locked. A fresh installation without a saved policy starts in Restricted mode.

This check only covers the cooperative tools. Programs running as the same Windows user can modify registry values, coordination files and executables. Use a disposable guest for untrusted workloads. Other installations, the diagnostic probe and standalone scripts have separate policies.

Treat saved scenarios, UI labels and report contents as untrusted input. Inspect the executable paths and actions before replay. Never reuse a PID without verifying the target. Disable images and recording for sensitive work. A window crop may contain overlapping windows and masking depends on the application exposing password fields through Windows UI Automation.

The worker starts through a temporary interactive Task Scheduler task. It verifies the process session before acting. The exclusive file lock coordinates cooperating workers and manual control. It is not a security boundary. A takeover cannot undo actions already submitted to an app.

An open dashboard automatically previews the child desktop over a current-user named pipe. A separate read-only worker runs without the input lock. Minimize or close the dashboard before sharing your screen.

The execution directory can contain child-screen images, UI text, application paths, documents and diagnostic logs. The server writes step arguments to disk until cleanup. Crashes may leave files or temporary tasks behind. Keep the checkout private, avoid secrets in commands, and review all evidence before sharing. Never attach unredacted customer data to issues.

## Report a security problem

Contact the [maintainer](https://github.com/raeseoklee) privately before posting technical details. Include the app version, Windows edition and steps with test data. Do not publish credentials, customer data or raw logs.

## Release verification

Use these instructions for 0.2.2 and later. Download the installer and the matching `.sha256` file into the same directory. Open PowerShell there. Set the version to match your download. Verify the digest and GitHub build attestation before starting setup.

```powershell
$version = '0.9.0-beta.1'
$file = "EgoDesktop-$version-win-x64.exe"
$expected = ((Get-Content "$file.sha256" -Raw) -split '\s+')[0]
if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $expected) { throw 'Digest mismatch' }
gh attestation verify $file --repo raeseoklee/ego-desktop --signer-workflow raeseoklee/ego-desktop/.github/workflows/windows.yml --source-ref "refs/tags/v$version" --deny-self-hosted-runners
if ($LASTEXITCODE) { throw 'Provenance verification failed' }
```

The attestation binds a file digest to the repository, workflow and tag. It does not certify that the code is safe or provide a Windows Authenticode signature. Version 0.2.1 predates these controls. Its installer SHA-256 is `eb6d66acc7198bf4d12f07236d15e4b8e46a4f23dc7412fce80275ac7755cfb9`.

## What does the updater verify?

The updater accepts newer stable releases from this repository only. It requires an immutable release and an exact x64 installer name. It checks the file size and SHA-256 against GitHub metadata before launch. The file and digest come from the same provider. The updater does not check the build attestation. Use the command above to verify it separately.

## Release maintainers

- Push a stable or beta version tag only after checking the tip of main. Tags initiate automatic publication. Keep main at the same commit until publication completes. Use a new version for corrections to an immutable release.
- Keep build jobs read-only. Only the release job receives publishing and attestation permissions. It checks the transferred file against the build digest and never executes it. The tag build transfers its installer through a temporary Actions artifact with one-day retention.
- Review workflow changes, SDK and installer versions, NuGet hashes and [license notices](THIRD-PARTY-NOTICES.md) together. Use the SDK version selected by CI. Packaging restores the MCP single-file dependencies in locked mode and fails for high or critical NuGet advisories or audit source errors.
- When deliberately updating MCP dependencies, regenerate the lock file from the repository root and inspect the diff before committing.

```powershell
dotnet restore src/Mcp -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --force-evaluate --use-lock-file --lock-file-path "$PWD/installer/mcp.lock.json" --source https://api.nuget.org/v3/index.json
```
