# Ego Desktop 빌드와 검증

[English](development.md) | **한국어** · [처음으로](../README.ko.md) · [MCP 사용법](automation.ko.md)

## 개발 버전 검증

[출시 전 점검표](readiness.ko.md)에 따라 모의 테스트와 실제 환경에서 측정한 결과를 구분하세요. 로컬 검사를 두 번 실행하세요. 두 번째는 `$env:EGO_TEST_DARK='1'`을 설정하고 검사가 끝나면 이 환경 변수를 지우세요.

`artifacts` 폴더에 신뢰하는 두 버전의 설치 파일과 각각의 체크섬 파일을 준비하세요. PowerShell 7에서 `./tests/Upgrade.ps1 -From 0.4.0`을 실행하면 새 임시 폴더에 두 버전을 차례로 설치합니다. 실행 파일 버전을 확인하고 업그레이드 전후의 설정 파일을 바이트 단위로 비교합니다. 이 테스트에서는 바로 가기 생성, 제거 프로그램 등록과 앱 실행을 건너뜁니다. 일반 설치 과정은 따로 확인하세요.

### 설치된 MCP 서버를 CLI 클라이언트로 확인하기

신뢰할 수 있는 설치본과 클라이언트별 CLI를 준비하세요. 저장소 루트에서 PowerShell을 열고 설치 경로를 지정한 뒤 각 테스트를 실행하세요.

```powershell
$env:EGO_TEST_BIN = Join-Path $env:LOCALAPPDATA 'Programs\Ego Desktop'
node tests/Clients.mjs codex
node tests/Clients.mjs claude
```

테스트는 `artifacts` 아래에 임시 프로필을 만들고 도구 12개의 이름을 확인합니다. 이어서 `session_status`를 호출해 초기 권한과 연결 상태를 확인합니다. Codex는 앱 서버 프로토콜을 사용합니다. Claude Code는 이 PC에서만 접속할 수 있는 임시 HTTP 서버가 모델 대신 도구 호출을 요청합니다. 두 테스트 모두 별도 데스크톱을 시작하지 않으며 유료 모델이 필요 없습니다. 테스트를 중단하면 임시 프로필이 남을 수 있습니다. 그 안의 파일은 공개하지 마세요.

### 실행 중인 데스크톱의 자원 사용량 측정

PowerShell 7과 테스트 전용 설치본을 사용하세요. 먼저 `./tests/Monitor.Tests.ps1`로 모의 측정값을 처리하는 과정을 확인하세요. 측정할 작업을 시작하고 `./tests/Monitor.ps1 -Bin $env:EGO_TEST_BIN -Mode Tray -SmokeSeconds 30`으로 30초 동안 확인하세요. 본 측정에서는 `-SmokeSeconds 30`을 `-Hours 24`로 바꾸세요. 나머지 모드는 [출시 전 점검표](readiness.ko.md)를 참고하세요.

기본적으로 `host.pid`에 기록된 프로세스를 추적합니다. 이 파일이 없으면 해당 설치 폴더에서 실행 중인 Ego Desktop 프로세스가 하나여야 합니다. 특정 대시보드를 측정하려면 `-WatchId` 뒤에 프로세스 ID를 지정하세요. 대상이 재시작되면 측정을 중단합니다.

`artifacts/monitor-*/summary.json`과 `samples.csv`에서 결과를 확인하세요. 지정한 시간 동안 측정 공백이 감지되지 않아야 `Measured`로 표시됩니다. 그동안 작업이 정상적으로 실행됐는지는 별도로 확인하세요. CPU 사용량은 각 구간의 처음과 끝에 모두 실행 중이던 프로세스를 기준으로 계산하므로 잠깐 실행된 프로세스가 빠질 수 있습니다. 전용 메모리 사용량은 추적 대상과 설치 폴더 내 관련 프로세스 전체를 구분해 기록합니다. VM의 자원 사용량은 따로 측정하세요.

## 소스에서 실행하기

Windows x64에서 Windows Desktop 구성 요소가 있는 .NET 10 SDK, PowerShell과 작업 스케줄러를 준비하세요. 저장소의 `.dotnet`에 있는 SDK도 사용할 수 있습니다. 처음 빌드할 때는 NuGet에 접속해야 합니다. 설치한 호스트와 개발용 호스트를 동시에 실행하지 마세요.

저장소 최상위 폴더에서 다음 명령을 실행하세요. 자식 세션 기능을 켤 때만 관리자 승인이 필요합니다. 호스트는 일반 사용자로 실행하세요.

```powershell
.\build.ps1
.\ChildSessions.ps1
.\Run.ps1 -ConnectOnly
```

호스트는 창을 띄우지 않고 시작합니다. 트레이 아이콘을 두 번 클릭하거나 `.\Run.ps1 -Preview`를 실행하세요. 다음 예제는 자식 세션에서 문자표를 열고 화면 요소를 조회합니다. 제한 모드에서는 문자표를 먼저 허용하세요.

```powershell
.\Invoke-Child.ps1 @(
    @{op='launch';path="$env:windir\System32\charmap.exe"},
    @{op='snapshot'}
)
```

Host는 RDP 연결과 제어권 전환을 담당합니다. Worker는 자식 세션에서 명령을 실행합니다. Probe는 동시 입력을 측정하며 Mcp는 로컬 도구를 제공합니다. `bin`에는 빌드 결과와 실행 기록이 남습니다. 파일을 교체하기 전에 호스트 연결을 종료하세요. `.\build.ps1 -Target Worker` 또는 `.\build.ps1 -Target Mcp`로 한 구성 요소만 빌드할 수 있습니다.

## 실제 PC에서 확인하기

- `.\Run.ps1 -WaitForInput`을 실행하고 21초 동안 평소처럼 PC를 사용하세요. 사용자 입력이 감지되면 클릭과 키 입력을 각각 20회 시험합니다. 입력 시각과 활성 창의 변화만 집계하며 실제 키 값은 수집하지 않습니다.
- `.\Test-WordPad.ps1`은 UI 자동화, 입력, 저장, 캡처와 RTF 파일 내용을 확인합니다. 다음 시험 전에 열린 문서를 닫으세요.
- `node tests/mcp.mjs`는 MCP 초기화, 도구 검색, 워드패드 조작과 PNG 전달을 확인합니다. 기본 리본과 가려지지 않은 편집 영역이 필요합니다. 워드패드가 없으면 아래 전용 테스트 앱을 사용하세요.
- 설치본을 시험할 때는 `EGO_TEST_BIN`에 설치 경로를 지정하고 `node tests/mcp.mjs 1280x720 1920x1080`을 실행하세요.
- `.\Run.ps1 -Stop`으로 연결을 종료해도 앱이 계속 실행될 수 있습니다. 작업을 저장하고 자식 세션에서 로그아웃하세요. 기능을 끄려면 `.\ChildSessions.ps1 -Disable`을 실행하세요.

## 개발자 검사

```powershell
dotnet build src/Host -c Release
dotnet run --project tests/Local -c Release -- src/Host/bin/Release/net10.0-windows/EgoDesktop.dll
.\installer\Build.ps1
.\tests\Package.ps1
```

PowerShell 7에서 `.\tests\Soak.ps1 -Bin <빌드된-실행파일-폴더>`를 실행하면 임시 MCP 서버에 2,400회 조회를 요청합니다. `artifacts/soak-*` 아래 CSV에 누적 CPU 시간, 전용 메모리, 작업 집합, 핸들과 스레드 수를 기록합니다. 호스트, 실시간 미리보기, 녹화는 측정 범위에서 제외됩니다.

자식 세션 테스트는 전용 폴더에서 취소, 직접 제어 요청, 권한 변경을 모의합니다. 실제 시험 결과를 비교하려면 `EGO_TEST_BIN`에 빌드된 실행 파일 폴더를 지정하고 `node tests/mcp.mjs --offline <테스트-결과-폴더>`를 실행하세요. 자식 세션 테스트가 출력한 폴더에서 완료 표시와 요약 파일만 임시 MCP 폴더로 복사합니다.

연결된 테스트용 자식 세션이 유휴 상태일 때 `.\tests\ChildFixture.ps1 -ReadOnly`를 실행하면 임시 테스트 앱을 열어 조회와 차단 동작을 검사합니다. 입력과 비밀번호 가림 캡처는 민감한 정보가 없는 테스트 화면에서 `.\tests\ChildFixture.ps1 -IncludePointer -IncludeWindowCapture`로 확인합니다. artifacts 아래에 화면 내용이 남을 수 있습니다.

MCP 재실행 시험은 `-BuildOnly`로 테스트 앱을 빌드한 뒤 진행합니다. 새 `artifacts/focus-<GUID>` 폴더에 독립 실행형 앱 빌드와 `artifacts/fixture-stage`의 `EgoFixture.*` 파일을 복사하고 `EGO_TEST_BIN`에 해당 폴더의 절대 경로를 지정하세요. 이 테스트 호스트만 실행하고 제한 모드에서 해당 EgoFixture.exe를 허용하세요. 연결 후 `.\tests\ChildFixture.ps1 -NoBuild -McpReplay`로 시나리오를 저장하고 같은 입력란에서 서로 다른 값 두 개를 검증합니다. 시험마다 새 폴더를 사용하세요.


## 배포

PowerShell 7, Node.js 22 이상, Inno Setup 6.7.3과 [빌드 작업에 지정한 SDK](../.github/actions/build-installer/action.yml)를 사용하세요. 설치 파일을 만들 때마다 새 폴더를 사용하므로 개인 보고서와 테스트 결과가 섞이지 않습니다.

[Windows 설치 파일 워크플로](../.github/workflows/windows.yml)는 main에 변경 사항을 푸시하거나 풀 리퀘스트를 열면 빌드와 임시 설치 검사를 실행합니다. 이때는 설치 파일을 공개하지 않습니다. 실제 세션 시험을 마치고 main 검사가 통과하면 최신 커밋과 `Directory.Build.props`의 버전을 확인하세요. **버전에 맞는 새 정식 태그를 푸시하면 릴리스가 자동으로 공개됩니다.** [배포 전 확인 사항](../SECURITY.ko.md)을 참고하세요.

## 게스트 연결 검증

데스크톱 앱을 빌드하면 x64 런타임을 포함한 `GuestWorker.exe`와 `GuestBridge.ps1`이 함께 생성됩니다. 설치한 앱은 이 파일들을 사용합니다. 저장소의 `backends` 스크립트는 별도로 실행합니다.

`EGO_TEST_BIN`에 패키지의 실행 파일이 있는 폴더를 지정하세요. Windows에 로그인한 상태에서 아래 명령을 실행하세요. VM에 연결하거나 Sandbox를 시작하지 않습니다. 사용자 화면에 입력을 보내거나 화면을 캡처하지도 않습니다.

```powershell
powershell.exe -NoProfile -File tests/GuestBridge.ps1
node tests/mcp.mjs --offline
node tests/GuestLoop.mjs
node tests/mcp.mjs --guest-loop
```

첫 번째 테스트는 Windows PowerShell 5.1에서 파일 교환 부분을 실행합니다. MCP 오프라인 테스트는 게스트 응답을 모의로 만들어 실행 도중 권한을 해제했을 때의 동작을 확인합니다. 나머지 두 테스트는 임시 폴더에서 패키지의 워커를 실행합니다. 해상도 측정, 일시 정지와 재개, 존재하지 않는 프로세스 ID 처리, 실패 결과 두 건의 비교를 확인합니다. 이 테스트만으로 VM 인증이나 실제 화면 표시를 검증할 수는 없습니다.

배포 전에는 [테스트 전용 환경](environments.ko.md)에서 각 환경의 연결, 미리보기 비율, 입력과 캡처, 실행 도중 직접 제어, 제어권 반환과 연결 종료를 확인하세요. 대시보드를 닫으면 게스트 작업이 멈추는지도 확인하세요. 한 환경에서만 의도적으로 검사를 실패하게 만든 뒤 결과를 비교하세요. 연결을 끊어도 VM은 계속 실행되고 Sandbox 창을 닫으면 그 안의 변경 사항이 사라져야 합니다.

새 베타 태그의 형식은 `vX.Y.Z-beta.N`입니다. N은 1부터 시작합니다. main의 최신 커밋에 태그를 붙이고 프로젝트 버전과 일치하는지 확인하세요. 태그를 푸시하면 GitHub에 사전 릴리스로 공개됩니다. 기존 최신 정식 버전은 유지됩니다.
