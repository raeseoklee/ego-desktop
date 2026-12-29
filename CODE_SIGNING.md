# Code signing policy

**English** | [한국어](CODE_SIGNING.ko.md) · [Privacy policy](PRIVACY.md) · [Security](SECURITY.md)

**Current status — unsigned.** Ego Desktop v0.2.2 has no Windows Authenticode signature. SignPath signing is not active. This project is preparing an application to the [SignPath Foundation](https://signpath.org/). No approval or sponsorship is implied.

Download the installer only from [GitHub Releases](https://github.com/raeseoklee/ego-desktop/releases). The release notes identify signing status. See the [verification instructions](SECURITY.md#release-verification) for checksums and GitHub build attestations. Windows publisher verification is a separate check.

## Responsibility

| Role | Maintainer | Responsibility |
| --- | --- | --- |
| Committer | [@raeseoklee](https://github.com/raeseoklee) | Maintain the source, dependencies and build definitions. |
| Reviewer | [@raeseoklee](https://github.com/raeseoklee) | Review all external contributions before merging, including changes to CI and installer scripts. |
| Signing approver | [@raeseoklee](https://github.com/raeseoklee) | Check each proposed release against the reviewed commit and manually approve or reject each production signing request. |

One maintainer currently holds all three roles. Anyone with these responsibilities must use MFA on GitHub and SignPath before taking part in signing. Never put signing credentials in source files, pull requests, logs or release assets.

## Scope and release controls

The [Windows workflow](https://github.com/raeseoklee/ego-desktop/blob/main/.github/workflows/windows.yml) builds from this repository on GitHub-hosted runners. Today a matching stable version tag on main triggers automatic publication after the package tests. Pull requests cannot publish releases.

The following rules apply **before any SignPath-signed release**.

1. Accept only artifacts produced by the trusted workflow from a reviewed version tag in this repository. Check the source revision, release version, dependency changes, workflow, test results and artifact identities.
2. Limit requests to the Ego Desktop x64 installer and the project's own EgoDesktop.exe, EgoDesktop.Mcp.exe and Worker.exe. Enforce the product name **Ego Desktop** and a common release version in SignPath. Exclude local builds, third-party binaries, runtime files and user-supplied programs. Bundled dependencies retain their [own licenses](THIRD-PARTY-NOTICES.md).
3. Require a maintainer's manual approval for every production signing request. If signing or verification fails, stop publication. Do not fall back to an unsigned release.
4. Verify Authenticode signatures and the approved publisher, repeat package tests, then calculate the checksum and generate provenance for the final signed installer. Publish only those verified bytes.

If approved, releases signed through the program will carry this attribution and list SignPath Foundation as the Windows publisher.

> Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

## Report a suspicious release

Stop using the file. Contact the [maintainer](https://github.com/raeseoklee) privately with the release URL, file name, SHA-256 and observed publisher. Omit screenshots, credentials and customer data. For a suspected misuse of a Foundation signature, also follow the [Foundation reporting instructions](https://signpath.org/terms). The maintainer will investigate, suspend affected signing requests and cooperate with the Foundation on remediation.
