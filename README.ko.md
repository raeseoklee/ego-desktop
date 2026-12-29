# ego-desktop

[![License MIT](https://img.shields.io/badge/license-MIT-2457E6.svg)](LICENSE)

[English](README.md) | **한국어**

[Windows 다운로드](https://github.com/raeseoklee/ego-desktop/releases/latest) · [코드 서명 정책 (Code signing policy)](CODE_SIGNING.ko.md) · [개인정보 처리방침](PRIVACY.ko.md)

Windows 설치 파일은 현재 미서명 상태입니다. SignPath Foundation 신청을 준비하고 있습니다.

에이전트가 별도 Windows 화면에서 앱을 조작하는 동안 내 PC에서 계속 일할 수 있습니다. 미리보기로 진행 상황을 보다가 필요한 순간에 직접 조작하고, 작업을 마치면 에이전트에 제어권을 돌려주세요.

![작업 중인 에이전트의 화면 미리보기](docs/media/dashboard.ko.png)

스크린샷에는 예시 데이터를 사용했습니다. 미리보기를 클릭하면 화면이 커집니다. 대시보드와 큰 미리보기에서 제어 상태를 확인할 수 있습니다.

| 상태 | 화면 표시와 동작 |
| --- | --- |
| 에이전트 대기 중 | 연결된 상태로 다음 작업을 기다립니다. 미리보기는 읽기 전용입니다. |
| 에이전트 작업 중 | 자동화 작업을 실행하는 동안 가장자리에 푸른빛이 나타납니다. 작업에 포함된 대기 시간에도 유지되며, 자식 세션에서 캡처한 이미지에는 들어가지 않습니다. |
| 직접 제어 | 테두리가 노란색으로 바뀌고 자동화가 멈춥니다. 사용자가 마우스와 키보드를 조작할 수 있습니다. |

Windows 애니메이션을 꺼도 상태 문구가 표시됩니다. 고대비 모드에서는 빛 효과가 생략됩니다.

<details>
<summary>연결 전 화면 크기 비교</summary>

내 PC의 주 모니터와 에이전트 화면을 같은 축척으로 표시합니다. 해상도를 바꾸면 그림에 바로 반영되고, 연결하면 실시간 미리보기로 전환됩니다.

![주 모니터와 에이전트 화면의 해상도 비교](docs/media/comparison.ko.png)

</details>

<details>
<summary>직접 제어 중인 화면 보기</summary>

**직접 제어**를 누르면 에이전트가 멈추고 미리보기 테두리와 트레이 아이콘이 노란색으로 바뀝니다. 제어 화면에서 **에이전트에 반환**을 누르면 다시 에이전트가 조작할 수 있습니다.

![직접 제어 중에는 해상도 설정이 잠깁니다](docs/media/manual.ko.png)

</details>

**실험 단계입니다.** 자식 세션은 같은 Windows 계정의 파일, 설정, 자격 증명에 접근할 수 있습니다. 신뢰하는 클라이언트와 테스트 데이터만 사용하세요. [보안 안내](SECURITY.md)를 확인하세요.

## Windows 앱 설치

[한국어 설치 및 사용 안내](GUIDE.ko.md)

x64 설치 파일을 실행한 뒤 시작 메뉴에서 **Ego Desktop**을 엽니다. 런타임이 포함되어 있으며 현재 사용자 계정에 설치됩니다. 기본 언어는 영어입니다. 설치 중 한국어를 선택하거나 대시보드 오른쪽 위의 **한국어**를 누르세요. **English**를 누르면 영어로 돌아갑니다. 앱은 선택한 언어를 기억합니다.

**기능 켜기**를 누르면 Windows가 자식 세션 기능을 활성화하기 위해 관리자 승인을 요청합니다. **세션 시작** 후 **연결 테스트**로 화면 캡처 없이 실제 해상도를 확인하세요. 대시보드에서 에이전트 화면을 누르면 읽기 전용 미리보기가 크게 열립니다. 대시보드를 최소화하거나 닫으면 작은 미리보기가 중지됩니다. 설정 창을 닫아도 트레이에서 연결을 관리할 수 있습니다.

기본 해상도는 1920×1080입니다. 목록에서 선택하거나 `1536x864`처럼 입력하세요. **창에 맞춤**은 비율을 유지하며, **원본 100%**는 실제 픽셀 크기로 표시합니다. 미리보기 창 크기를 변경해도 자식 세션의 해상도는 바뀌지 않습니다. 좌표를 사용하기 전에 실제 화면을 다시 확인하세요.

**MCP 서버 연결 · stdio**에서 앱에 맞는 형식을 선택하세요. Claude Desktop처럼 `mcpServers`를 사용하는 앱에는 **JSON 복사**, `[mcp_servers.ego-desktop]` 형식에는 **TOML 복사**를 사용하세요. 기존 서버 목록에 항목을 합친 뒤 앱을 다시 시작하세요. 직접 등록할 때는 **경로 복사**로 로컬 stdio 서버의 명령어를 지정하고 인수는 비워 두세요.

## 빌드와 연결

Windows 11 Pro for Workstations x64의 로컬 로그인 환경에서 테스트했습니다. .NET 10 SDK와 Windows Desktop, PowerShell, 작업 스케줄러가 필요합니다. 호스트는 Windows에 설치된 RDP ActiveX 컨트롤을 사용합니다. 저장소 루트에서 다음 명령을 실행하세요.

```powershell
.\build.ps1
.\ChildSessions.ps1
.\Run.ps1 -ConnectOnly
```

설정 스크립트는 시스템 설정을 변경할 때 관리자 승인을 요청합니다. 호스트는 일반 사용자 권한으로 실행하세요. 최초 연결에 실패하면 작업을 저장하고 로그아웃한 뒤 이 PC에서 직접 다시 로그인하세요. 인증 정책을 완화하지 마세요.

호스트는 숨김 상태로 실행됩니다. 트레이 아이콘을 두 번 클릭하면 읽기 전용 미리보기가 열립니다. **직접 제어**를 누르면 워커가 다음 중단 지점에서 잠금을 해제합니다. **에이전트에 반환**을 누르거나 제어 창을 닫으면 화면이 숨겨집니다. 중단된 명령은 재생되지 않으며 실행 중인 앱은 유지됩니다.

## 작업 실행

```powershell
.\Invoke-Child.ps1 @(
    @{op='launch';path="$env:windir\System32\charmap.exe"},
    @{op='snapshot'}
)
```

각 작업은 절대 경로로 앱을 여는 `launch` 또는 자식 세션의 PID를 지정하는 `attach`로 시작합니다. UI 구조와 최신 화면을 확인하고 좌표를 선택하세요. `maximize`, `minimize`, `click`, `type`, `press`, `wait`, `capture`를 지원합니다. 키 입력과 캡처에는 대상 창이 앞에 있어야 합니다. 클릭 전에는 해당 좌표의 창을 확인합니다. 관리자 권한 창이나 UI 자동화를 지원하지 않는 앱에는 제약이 있습니다.

## MCP 클라이언트 연결

설치 경로 또는 빌드 결과의 실행 파일 절대 경로로 로컬 stdio 서버를 등록하세요.

```json
{
  "mcpServers": {
    "ego-desktop": {
      "command": "C:\\projects\\ego-desktop\\bin\\EgoDesktop.Mcp.exe"
    }
  }
}
```

1. `session_status`로 세션 ID와 제어 상태를 확인합니다. 연결되어 있지 않으면 `session_start`를 호출합니다.
2. `desktop_run`에 `{"steps":[{"op":"attach","pid":1234},{"op":"snapshot"},{"op":"capture"}]}`를 전달합니다. PID는 실제 값으로 바꾸세요. 한 번에 최대 64단계, 50초까지 실행하며 텍스트와 PNG를 반환합니다.
3. 작업이 없을 때 `session_resize`로 너비와 높이를 지정하고 `session_check`로 실제 크기를 확인합니다. `EgoDesktop.Mcp.exe --check`도 사용할 수 있습니다.
4. `session_handoff`로 사용자에게 제어권을 요청합니다. 반환 후에는 앱 상태를 다시 확인합니다.

## 검증과 종료

- `.\Run.ps1 -WaitForInput`은 사용자가 PC를 쓰는 동안 클릭과 키 입력을 각각 20회 시험합니다. 21초간 평소처럼 PC를 사용하세요. 입력 시각 및 활성 창 변화를 집계하며 실제 키 값은 수집하지 않습니다.
- `.\Test-WordPad.ps1`은 입력, 저장, 캡처와 RTF 결과를 검사합니다. 테스트 문서는 다음 실행 전에 닫으세요.
- `node tests/mcp.mjs`는 MCP 초기화, 도구 검색, WordPad 조작과 PNG 전달을 확인합니다. Node.js 22와 기본 리본 레이아웃의 WordPad가 필요합니다.
- `.\Run.ps1 -Stop`은 호스트 연결을 끊습니다. 자식 세션이 계속 실행될 수 있습니다. 작업을 저장하고 자식 세션을 종료한 뒤 `.\ChildSessions.ps1 -Disable`로 기능을 끌 수 있습니다.

## 프로젝트 구성

Host는 RDP 화면과 제어권 전환을 관리하고 Worker는 자식 세션에서 명령을 실행합니다. Probe는 동시 입력을 측정하며 Mcp는 도구를 제공합니다. 실행 결과는 Git에서 제외한 `bin`에 저장합니다.

## 라이선스

Ego Desktop은 [MIT 라이선스](LICENSE)로 배포합니다. 의존성별 조건은 [제3자 라이선스 안내](THIRD-PARTY-NOTICES.md)를 참고하세요.

## 테스트 기록

트레이의 **미리보기** 또는 `.\Run.ps1 -Preview`로 입력이 차단된 화면을 엽니다. 직접 조작하려면 **직접 제어**를 누르세요.

대상 창을 활성화한 후 `{"op":"record"}`를 추가하고 창을 전환하거나 닫기 전에 `{"op":"stop_record"}`를 넣으세요. 작업 경계와 대기 중에 초당 최대 4장, 작업 묶음당 최대 240장을 기록합니다. 작업이 길어지면 기록에 공백이 생길 수 있습니다. JPEG 프레임을 **report.html**과 함께 보관하면 소리 없이 재생하고 원하는 시점으로 이동할 수 있습니다.

보고서에는 실행 결과, 경과 시간, 시도한 명령과 오류가 남습니다. 시간 초과나 비정상 종료 시 일부만 기록될 수 있습니다. 입력 문자열과 실행 인자는 보고서에서 제외되지만 이미지와 UI 자동화 로그에는 민감한 정보가 있을 수 있습니다. 공유 전에 검토하세요.

## 게스트 환경

[게스트 안내](backends/README.md)를 참고해 PowerShell에서 Windows Sandbox 또는 Hyper-V 테스트를 실행할 수 있습니다. MCP는 로컬 자식 세션을 제어하며 VM 자격 증명을 받지 않습니다.

## 개발

`.\build.ps1 -Target Worker` 또는 `.\build.ps1 -Target Mcp`로 필요한 구성 요소만 빌드할 수 있습니다. 파일을 교체하기 전에 호스트 연결을 끊으세요. 로컬 `.dotnet` SDK를 지원하며 처음 빌드할 때 NuGet 연결이 필요합니다. Inno Setup 6.7.3과 `.\installer\Build.ps1`로 독립 실행형 설치 파일을 만듭니다. 설치본을 시험하려면 `EGO_TEST_BIN`을 설치 경로로 지정하고 `node tests/mcp.mjs 1280x720 1920x1080`을 실행하세요. 개발용 호스트와 설치된 호스트를 동시에 실행하지 마세요.

## 지속적 통합과 배포

[Windows 설치 파일 워크플로](https://github.com/raeseoklee/ego-desktop/actions/workflows/windows.yml)는 main 푸시와 풀 리퀘스트마다 설치 파일을 빌드합니다. 임시 폴더에 영어와 한국어로 각각 설치하고 자식 세션을 열지 않고 MCP 도구 목록을 확인합니다. 로컬에서는 PowerShell 7, Node.js 22 이상, 워크플로에 명시된 SDK 버전으로 같은 검사를 실행할 수 있습니다.

```powershell
.\installer\Build.ps1
.\tests\Package.ps1
```

태그를 만들기 전에 실제 Windows 환경에서 설치와 자식 세션을 테스트하세요. main 검증이 끝나면 최신 커밋에 Directory.Build.props의 버전과 일치하는 정식 태그(예: `v0.2.2`)를 푸시하세요. 설치 파일 검증과 출처 증명이 끝나면 **정식 릴리스가 자동으로 공개됩니다.** 일반 빌드는 설치 파일을 업로드하지 않습니다. [출처 확인과 의존성 업데이트 안내](SECURITY.md#release-verification)를 참고하세요.
