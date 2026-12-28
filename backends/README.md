# Guest environments

Run batches of the same desktop actions in a disposable Windows Sandbox or an existing Windows Hyper-V test VM. Use only trusted test machines. The host stages a self-contained x64 worker using the .NET SDK. The guest does not require an SDK.

## Windows Sandbox

Enable Windows Sandbox and configure the local child session first. Run from the repository root.

```powershell
.\tests\Sandbox.ps1
```

This test starts Windows Sandbox inside the child desktop, opens Character Map, clicks a character, queries UI Automation and captures the result. It assumes the default Character Map layout. Close the test Sandbox before another run. No existing Sandbox is stopped automatically.

```powershell
$steps = @(
  @{op='launch';path='C:\Windows\System32\charmap.exe'},
  @{op='wait';ms=3000},
  @{op='snapshot'}
)
.\backends\Invoke-Guest.ps1 -Backend Sandbox -Steps $steps -PrepareOnly
```

Remove -PrepareOnly to execute. The .wsb configuration disables networking and clipboard redirection. Only the package (read-only) and a new results directory (writable) are mapped. Treat files written by the guest as untrusted. Guest paths must exist inside the guest. Startup may take over a minute.

## Hyper-V

Use a dedicated running Windows VM with PowerShell Direct, an unlocked interactive Windows desktop and a guest account authorized for PowerShell Direct. From a Hyper-V administrator shell run:

```powershell
$credentials = Get-Credential
.\backends\Invoke-Guest.ps1 -Backend HyperV -VMName 'Example-Test-VM' -Credential $credentials -Steps $steps
```

The credential must correspond to the single interactive user running Explorer. The script verifies the VM name and power state, copies the worker into a unique temporary directory, and starts a time-limited task in that interactive session. It collects evidence and removes the temporary directory on success. Interrupted transfers may leave staging files. No VM lifecycle or checkpoint changes are made. The smoke test in tests/HyperV.ps1 prompts for a guest credential and logs the result under bin.

## Limits

Both adapters run a finite batch. Test applications in a VM can change that VM permanently. The local tray takeover governs the local worker. Once a guest batch has started, it operates independently. Do not interact with the guest during execution. Staged packages under bin/guests contain arguments and can be large. Remove them after closing the guest and preserving any needed evidence.
