# Guest environments

**English** | [한국어](README.ko.md) · [Ego Desktop](../README.md)

The PowerShell adapters run one batch in Windows Sandbox or a running Hyper-V test VM. This page covers the source scripts only. For guest control through the 0.4.0 dashboard, see [Environment use cases and scenario comparison](../docs/environments.md). Use only trusted test machines. The host stages a self-contained x64 worker using the .NET SDK. The guest does not require an SDK.

## Windows Sandbox

The local child worker starts Sandbox. Restricted and Observe only modes block this launch. Guest workers do not inherit the dashboard app list or image settings. Review the guest steps and capture scope separately.

Enable Windows Sandbox and configure the local child session first. Run from the repository root.

```powershell
.\tests\Sandbox.ps1
```

The test starts Windows Sandbox inside the child desktop. It opens Character Map and clicks a character. It queries UI Automation and captures the result. It assumes the default Character Map layout. Close the test Sandbox before another run. No existing Sandbox is stopped automatically.

```powershell
$steps = @(
  @{op='launch';path='C:\Windows\System32\charmap.exe'},
  @{op='wait';ms=3000},
  @{op='snapshot'}
)
.\backends\Invoke-Guest.ps1 -Backend Sandbox -Steps $steps -PrepareOnly
```

Remove `-PrepareOnly` to execute. The .wsb configuration disables networking and clipboard redirection. Only the package (read-only) and a new results directory (writable) are mapped. Treat files written by the guest as untrusted. Guest paths must exist inside the guest. Startup may take over a minute.

## Hyper-V

Use a dedicated Windows VM with PowerShell Direct. Unlock the guest desktop. Use an account authorized for PowerShell Direct. Define `$steps` as in the example above. Run these commands as a Hyper-V administrator.

```powershell
$credentials = Get-Credential
.\backends\Invoke-Guest.ps1 -Backend HyperV -VMName 'Example-Test-VM' -Credential $credentials -Steps $steps
```

The credential must correspond to the single interactive user running Explorer. The script checks the VM name and power state. It copies the worker into a new temporary directory. It starts a time-limited task in the interactive session. It collects evidence and removes the temporary directory on success. Interrupted transfers may leave staging files. The adapter leaves VM power and checkpoints unchanged. The smoke test in tests/HyperV.ps1 prompts for a guest credential and logs the result under bin.

## Limits

Both adapters run a finite batch. Test applications in a VM can change that VM permanently. The local tray takeover governs the local worker. Once a guest batch has started, it operates independently. Do not interact with the guest during execution. Staged packages under bin/guests contain arguments and can be large. Remove them after closing the guest and preserving any needed evidence.
