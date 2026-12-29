# Security considerations

[Code signing policy](CODE_SIGNING.md) · [Privacy policy](PRIVACY.md)

Treat access to the MCP server as permission to run programs with your Windows account. Connect only trusted local clients and review tool requests. There is no network listener. Child sessions separate input but share account privileges. Startup apps may run again and single-instance apps can affect an existing session. Do not use a child session to inspect untrusted binaries.

The worker starts through a temporary interactive Task Scheduler task. It verifies the process session before acting. The exclusive file lock coordinates cooperating workers and manual control. It is not a security boundary. A takeover cannot undo actions already submitted to an app.

An open dashboard automatically previews the child desktop over a current-user named pipe. A separate read-only worker runs without the input lock. Minimize or close the dashboard before sharing your screen.

The execution directory can contain full child-screen images, UI text, application paths, documents, and diagnostic logs. Step arguments are staged on disk until cleanup. Crashes may leave files or temporary tasks behind. Keep the checkout private, avoid secrets in commands, and review all evidence before sharing. Never attach unredacted customer data to issues.

For sensitive reports, contact the maintainer privately before posting technical details.

## Release verification

Starting with the first stable tag after v0.2.1, verify the Windows installer with the GitHub CLI before running it. Replace the example version with the one you downloaded.

```powershell
$version = '0.2.2'
$file = "EgoDesktop-$version-win-x64.exe"
gh attestation verify $file --repo raeseoklee/ego-desktop --signer-workflow raeseoklee/ego-desktop/.github/workflows/windows.yml --source-ref "refs/tags/v$version" --deny-self-hosted-runners
if ($LASTEXITCODE) { throw 'Provenance verification failed' }
```

The attestation binds a file digest to the repository, workflow and tag. It does not certify that the code is safe or provide a Windows Authenticode signature. Version 0.2.1 predates these controls. Its installer SHA-256 is `eb6d66acc7198bf4d12f07236d15e4b8e46a4f23dc7412fce80275ac7755cfb9`.

## Release maintainers

- Push a stable version tag only after checking the tip of main. Tags initiate automatic publication. Keep main at the same commit until publication completes. Use a new version for corrections to an immutable release.
- Keep build jobs read-only. Only the release job receives publishing and attestation permissions. It checks the transferred file against the build digest and never executes it. The tag build transfers its installer through a temporary Actions artifact with one-day retention.
- Review changes to workflows, SDK and installer pins, NuGet package hashes and [license notices](THIRD-PARTY-NOTICES.md) together. Use the SDK version selected by CI. Packaging restores the MCP single-file dependencies in locked mode and fails for high or critical NuGet advisories or audit source errors.
- When deliberately updating MCP dependencies, regenerate the lock file from the repository root and inspect the diff before committing.

```powershell
dotnet restore src/Mcp -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --force-evaluate --use-lock-file --lock-file-path "$PWD/installer/mcp.lock.json" --source https://api.nuget.org/v3/index.json
```
