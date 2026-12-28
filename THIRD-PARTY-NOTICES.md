# Third-party notices

The [MIT license](LICENSE) covers original Ego Desktop code, documentation and artwork. Dependencies keep their own terms. The Windows installer places this file, LICENSE and a licenses folder beside EgoDesktop.exe. See licenses/Packages.txt in the installed application for exact versions, copyright notices and license references.

## Distributed components

- .NET and Windows Desktop runtimes, Microsoft.Extensions and System packages use MIT terms. The installer includes the runtime license texts and package notices from the restored NuGet packages. Microsoft.Extensions.AI.Abstractions also includes the [upstream license](licenses/Extensions-LICENSE) and [notices](licenses/Extensions-THIRD-PARTY-NOTICES.TXT) from [dotnet/extensions](https://github.com/dotnet/extensions/tree/ec513f282588f3913b27da41b51bca01c333b3a7).
- ModelContextProtocol and ModelContextProtocol.Core 2.5.0 declare Apache-2.0. The [SDK license](licenses/MCP-LICENSE) also describes legacy MIT contributions. Both terms and the [upstream notices](licenses/MCP-THIRD-PARTY-NOTICES.txt) are preserved from the [package source revision](https://github.com/modelcontextprotocol/csharp-sdk/tree/4e4544d127659e0966aeaa404c12932cc0e1572f).
- The installer uses [Inno Setup](https://jrsoftware.org/) by Jordan Russell and Martijn Laan. See the [Inno Setup license](licenses/Inno-Setup.txt).

## Windows components

Ego Desktop hosts the [Remote Desktop ActiveX control](https://learn.microsoft.com/windows/win32/termserv/remote-desktop-activex-control) registered on the user's PC. Windows and its components remain subject to the user's Windows license. The package does not ship mstscax.dll, AxImp.exe, MSTSCLib.dll or AxMSTSCLib.dll.

## Release checks

Build with installer/Build.ps1. It checks the published dependency manifests, including the single-file MCP server, and copies notices from the NuGet cache. When upgrading packages, review their license metadata, source revision and third-party notices before extending the approved revisions in installer/Notices.ps1. Review the compiler license when changing Inno Setup versions. Keep the licenses folder and notices with binary distributions.
