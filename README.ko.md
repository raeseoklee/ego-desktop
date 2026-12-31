# Ego Desktop

[![Windows x64 정식 v0.4.0 다운로드](docs/media/stable.ko.svg)](https://github.com/raeseoklee/ego-desktop/releases/download/v0.4.0/EgoDesktop-0.4.0-win-x64.exe) [![Windows x64 베타 v0.9.0-beta.2 다운로드](docs/media/beta.ko.svg)](https://github.com/raeseoklee/ego-desktop/releases/download/v0.9.0-beta.2/EgoDesktop-0.9.0-beta.2-win-x64.exe)

[![Windows 빌드 상태](https://img.shields.io/github/actions/workflow/status/raeseoklee/ego-desktop/windows.yml?branch=main&label=build&style=flat)](https://github.com/raeseoklee/ego-desktop/actions/workflows/windows.yml) [![MIT 라이선스](https://img.shields.io/github/license/raeseoklee/ego-desktop?style=flat)](LICENSE) [![Windows 설치 파일 다운로드 수 (.exe만 집계)](https://raw.githubusercontent.com/raeseoklee/ego-desktop/badges/downloads.svg)](https://github.com/raeseoklee/ego-desktop/releases) [![GitHub Actions 빌드 출처 확인](https://img.shields.io/badge/provenance-GitHub%20Actions-116a52)](SECURITY.ko.md)

[![Windows x64](https://img.shields.io/badge/Windows-x64-0078D4)](GUIDE.ko.md) [![.NET 10](https://img.shields.io/badge/%2ENET-10-512BD4)](Directory.Build.props) [![MCP 표준 입출력](https://img.shields.io/badge/MCP-stdio-2563EB)](docs/automation.ko.md) [![영어와 한국어 지원](https://img.shields.io/badge/UI-English%20%7C%20%ED%95%9C%EA%B5%AD%EC%96%B4-00796B)](GUIDE.ko.md)

<details>
<summary>GitHub 활동과 저장소 통계</summary>

[![스타](https://img.shields.io/github/stars/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/stargazers) [![포크](https://img.shields.io/github/forks/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/forks) [![기여자](https://img.shields.io/github/contributors/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/graphs/contributors) [![열린 이슈](https://img.shields.io/github/issues/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/issues) [![열린 풀 리퀘스트](https://img.shields.io/github/issues-pr/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/pulls)

[![최근 커밋](https://img.shields.io/github/last-commit/raeseoklee/ego-desktop/main?style=flat)](https://github.com/raeseoklee/ego-desktop/commits/main/) [![월간 커밋 수](https://img.shields.io/github/commit-activity/m/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/graphs/commit-activity) [![주요 언어 C#](https://img.shields.io/github/languages/top/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/tree/main/src) [![저장소 크기](https://img.shields.io/github/repo-size/raeseoklee/ego-desktop?style=flat)](https://github.com/raeseoklee/ego-desktop/tree/main)

</details>

[English](README.md) | **한국어** · [최신 정식 릴리스](https://github.com/raeseoklee/ego-desktop/releases/latest) · [설치 안내](GUIDE.ko.md) · [MCP 사용법](docs/automation.ko.md) · [보안](SECURITY.ko.md) · [개인정보 처리방침](PRIVACY.ko.md) · [공식 사이트](https://raeseoklee.github.io/ego-desktop/ko/) · [MCP Registry](https://registry.modelcontextprotocol.io/v0.1/servers/io.github.raeseoklee%2Fego-desktop/versions/latest) · [llms.txt](llms.txt)

Ego Desktop은 AI 에이전트가 별도의 Windows 화면에서 앱을 조작할 수 있도록 해 주는 로컬 MCP(Model Context Protocol) 서버입니다. 기본 설정에서는 에이전트가 [Windows 자식 세션](https://learn.microsoft.com/windows/win32/termserv/child-sessions)에서 작업합니다. 그동안 사용자는 원래 화면에서 마우스와 키보드를 계속 쓸 수 있습니다.

예를 들어 에이전트가 재고 관리 앱에서 여러 품목의 수량을 조회하는 동안 사용자는 원래 화면에서 보고서를 작성할 수 있습니다.

> [!WARNING]
> **아직 실험 단계인 소프트웨어입니다.** 자식 세션과 원래 화면은 같은 Windows 계정을 사용하므로 파일, 설정, 자격 증명에 모두 접근할 수 있습니다. 베타는 저장한 설정이 없으면 **제한 모드**로 시작하며 캡처와 녹화는 꺼져 있습니다. 이전 버전에서 업그레이드했다면 연결 전에 **권한 및 개인정보**에서 기존 권한을 확인하고 다시 저장하세요. 공개된 0.4.0의 기본값은 **전체 허용**입니다. 신뢰하는 클라이언트만 연결하세요. 테스트에는 예시 데이터를 사용하세요.

> **[Windows x64 베타 다운로드 · v0.9.0-beta.2](https://github.com/raeseoklee/ego-desktop/releases/tag/v0.9.0-beta.2)** · [빠른 설정과 시나리오 편집](docs/workspace.ko.md) · [검증 현황](docs/readiness.ko.md)
>
> 베타는 직접 설치해야 합니다. 기존 설치본을 교체하므로 설정과 시나리오를 먼저 백업하세요. 자동 업데이트는 정식 버전만 안내합니다. Sandbox와 Hyper-V의 실환경 검증과 장시간 성능 측정이 남아 있습니다. [문제를 제보할 때](https://github.com/raeseoklee/ego-desktop/issues) 개인정보와 원본 로그는 제외하세요.

## 에이전트에게 어떤 일을 맡길 수 있나요?

테스트할 앱을 허용한 뒤 MCP 클라이언트에서 다음과 같이 요청해 보세요. 앱 이름과 예시 데이터는 테스트 환경에 맞게 바꾸세요.

| 용도 | 에이전트에게 보낼 요청 예시 |
| --- | --- |
| **입력 오류 검사** | “고객 등록 화면에서 이름을 비워 두고 저장을 눌러 줘. 이름을 입력하라는 안내가 뜨는지 확인하고, 등록에 성공하면 바로 멈춰 줘.” |
| **고객 문의 재현** | “1280×720에서 주문 상세 창을 열어 줘. 아래로 스크롤해야 환불 버튼이 보이는지 확인하고 창만 캡처해 줘. 환불 버튼은 누르지 마.” |
| **반복 업무** | “테스트용 재고 관리 앱에서 품목 A-100, A-200, A-300을 차례로 검색해 줘. 화면에 표시된 재고 수량을 표로 정리하고, 찾지 못한 품목은 따로 표시해 줘.” |
| **업데이트 후 회귀 테스트** | “저장해 둔 주문 검색 시나리오를 검토하고 새 버전에서 다시 실행해 줘. 이전 실행과 비교해서 어느 단계에서 실패했는지, 시간이 얼마나 달라졌는지 알려 줘.” |

연결한 에이전트가 요청을 해석하고 Ego Desktop의 MCP 도구를 호출합니다. 캡처에는 이미지 권한이 필요합니다. 화면 배치를 눈으로 판단해야 하는 작업에는 이미지를 읽을 수 있는 에이전트를 사용하세요.

![에이전트가 작업하는 동안 미리보기 가장자리에 푸른빛이 나타나는 대시보드](docs/media/dashboard.ko.png)

화면 예시에는 가상 데이터를 사용했습니다. 미리보기를 클릭하면 화면을 크게 볼 수 있습니다.

## 처음에는 어떻게 설정하나요?

1. [베타 릴리스](https://github.com/raeseoklee/ego-desktop/releases/tag/v0.9.0-beta.2)에서 `EgoDesktop-<버전>-win-x64.exe`를 내려받으세요. 설치 파일에는 코드 서명이 없으므로 실행 전에 [빌드 출처를 확인하세요](SECURITY.ko.md#설치-파일의-출처-확인).
2. 현재 사용자 계정에 설치한 뒤 시작 메뉴에서 **Ego Desktop**을 여세요. 설치 파일에는 .NET 런타임이 들어 있습니다.
3. **권한 및 개인정보**에서 에이전트가 사용할 앱과 캡처 범위를 선택하고 녹화를 허용할지 정하세요.
4. **실행 환경**에서 **Child Session**을 선택하세요. **기능 켜기**가 보이면 눌러 자식 세션을 활성화하세요. 이 설정은 PC 전체에 적용되므로 관리자 승인이 필요합니다. 게스트는 [환경별 활용 사례와 시나리오 비교 방법](docs/environments.ko.md)을 참고하세요.
5. **세션 시작**을 누르세요. Windows가 인증을 요청하면 Windows 창에서 직접 로그인하세요. **연결 테스트**를 눌러 실제 해상도를 확인하세요.
6. **MCP 서버 연결 · stdio**에서 JSON, TOML 또는 실행 경로를 복사하세요. [클라이언트에 등록한 뒤](GUIDE.ko.md#에이전트-앱에-연결) 클라이언트를 다시 시작하세요.

처음에는 화면 캡처나 키보드 입력이 필요 없는 작업부터 시도해 보세요.

> ego-desktop에서 session_status와 session_check를 호출해 줘. 지금 누가 화면을 제어하고 있는지, 실제 해상도는 얼마인지 알려 줘. 화면은 변경하지 마.

## 에이전트가 할 수 있는 일은 무엇인가요?

| 작업 | MCP 도구 | 기능 |
| --- | --- | --- |
| 연결 및 상태 확인 | `session_status`, `session_start`, `session_check` | 세션 ID와 권한, 제어 상태를 조회하고 실제 해상도를 확인합니다. |
| 테스트 해상도 변경 | `session_resize` | 작업이 없을 때 자식 화면의 픽셀 크기를 바꿉니다. |
| 앱 조작 | `desktop_run` | 앱을 실행하거나 실행 중인 앱에 연결합니다. 화면 요소 검색, 클릭, 입력, 스크롤, 드래그, 상태 검증, 캡처를 지원합니다. |
| 사용자에게 제어 요청 | `session_handoff` | 사용자에게 직접 조작을 요청합니다. 제어권은 사용자만 돌려줄 수 있습니다. |
| 테스트 반복 | `scenario_save`, `scenario_list`, `scenario_run` | 저장한 단계를 검토하고 실행할 때마다 입력값을 새로 지정합니다. |
| 환경별 비교 | `scenario_matrix` | 사용자가 허용한 환경에서 같은 시나리오를 차례로 실행하고 첫 결과와 비교합니다. |
| 결과 비교 | `compare_runs`, `run_details` | 실행 결과, 소요 시간, 프레임 수를 비교하고 실패한 동작을 확인합니다. |

[자동화 안내](docs/automation.ko.md)에서 단계별 명령과 재실행 예제를 확인할 수 있습니다. MCP 서버는 표준 입출력을 사용하며 네트워크 포트를 열지 않습니다. 연결한 클라이언트는 작업 결과를 외부 모델로 보낼 수 있습니다.

## 앱을 테스트하려면 UIA 코드를 직접 작성해야 하나요?

대부분의 경우에는 필요 없습니다. Ego Desktop에 Windows UI Automation(UIA)을 사용하는 워커가 들어 있습니다. 대상 앱이 버튼이나 입력란을 UIA에 제공하면 소스 코드를 수정하지 않고도 조작할 수 있습니다.

> 테스트 앱의 고객 등록 창에서 이름 입력란과 저장 버튼을 찾아 줘. 버튼이 활성화되어 있는지만 확인하고 아직 누르지 마.

에이전트는 `snapshot`으로 화면 요소를 조회하고 `find`로 대상을 찾은 뒤 `assert_element`로 상태를 확인할 수 있습니다. 이 과정에는 스크린샷이 필요하지 않습니다.

앱이 표 전체만 하나의 요소로 제공하면 개별 셀을 이름으로 찾기 어렵습니다. 이때는 창을 캡처해 좌표를 확인하거나, 앱 개발자가 셀마다 접근성 정보를 제공하도록 수정할 수 있습니다. [UIA 지원 여부를 확인하는 방법](docs/automation.ko.md#uia-지원-여부-확인)을 참고하세요.

## 어떤 권한을 선택해야 하나요?

| 모드 | 실행 및 조작 범위 | 캡처 범위 |
| --- | --- | --- |
| **관찰 전용** | 실행 중인 허용 앱만 조회합니다. 앱 실행, 입력, MCP를 통한 해상도 변경을 차단합니다. | 끄기 또는 대상 창 |
| **제한 모드**(새 기본값) | 허용한 실행 파일만 인수 없이 실행할 수 있습니다. 실행 중인 허용 앱에도 연결해 조작할 수 있습니다. | 끄기 또는 대상 창 |
| **전체 허용** | 프로그램에 인수를 전달해 실행하고 자식 세션의 앱을 조작할 수 있습니다. | 끄기, 대상 창 또는 전체 화면 |

녹화 권한은 별도로 설정합니다. 대상 창만 캡처해도 그 위에 겹친 다른 창이 보일 수 있습니다. 비밀번호 가림 기능은 Windows UI Automation이 감지한 비밀번호 입력란에만 적용됩니다. 결과를 공유하기 전에 [어떤 정보가 저장되는지](PRIVACY.ko.md) 확인하세요.

![관찰 전용을 선택하고 캡처를 끈 권한 및 개인정보 설정 화면](docs/media/access.ko.png)

## 에이전트가 작업하는 도중에 직접 조작할 수 있나요?

**직접 제어**를 누르면 워커가 다음에 중단 요청을 확인할 때 작업을 멈춥니다. 사용자가 제어권을 넘겨받으면 테두리가 노란색으로 바뀝니다. 직접 조작을 마치면 **에이전트에 반환**을 누르세요. 중단된 명령은 자동으로 이어서 실행되지 않습니다. 에이전트는 현재 화면을 다시 확인해야 합니다.

<details>
<summary>연결 전에 두 화면의 크기 비교하기</summary>

![같은 축척으로 표시한 현재 모니터와 에이전트 화면](docs/media/comparison.ko.png)

</details>

<details>
<summary>직접 제어 중인 대시보드 보기</summary>

![직접 제어 중에는 테두리가 노란색으로 바뀌고 해상도 설정이 잠깁니다](docs/media/manual.ko.png)

</details>

## 어떤 Windows 환경에서 테스트했나요?

Windows 11 Pro for Workstations x64에서 PC에 직접 로그인해 테스트했습니다. Windows 자식 세션, 원격 데스크톱 ActiveX 컨트롤, 작업 스케줄러가 필요합니다. 설치 파일은 Windows 빌드 19041 이상의 x64 호환 환경에서 실행할 수 있습니다. 다른 에디션과 빌드에서 모든 기능이 동작하는지는 별도로 확인해야 합니다.

**원격 연결을 끊어도 에이전트가 작업할 수 있나요?** 테스트에서는 부모 세션에 로그인한 채 연결만 끊은 상태에서 자식 세션에 접속했습니다. 마우스와 키보드 입력, 화면 캡처, 시나리오 두 차례 재실행을 확인했습니다. 로그아웃하거나 PC를 다시 시작하면 세션이 끝날 수 있습니다. [연결 문제 해결 방법](GUIDE.ko.md#연결-문제-해결)을 참고하세요.

## 자식 세션, Windows Sandbox, Hyper-V 중 무엇을 써야 하나요?

0.4.0부터 설치한 앱의 대시보드에서 환경을 선택할 수 있습니다. 0.3.0에서는 MCP로 자식 세션만 제어할 수 있습니다. 새 게스트 연결은 실제 환경에서 추가 검증이 필요합니다.

| 비교 항목 | Windows 자식 세션 | Windows Sandbox | Hyper-V |
| --- | --- | --- | --- |
| 활용 사례 | 작업 중에 재고 조회 반복 | 새 환경에서 앱 첫 실행 확인 | 고객과 같은 Windows 버전에서 오류 재현 |
| 연결 | 대시보드 또는 MCP | 대시보드에서 새 창 열기 | 대시보드에서 실행 중인 테스트 VM 선택 후 인증 |
| 직접 제어 | 미리보기 창에서 조작 | 일시 정지 확인 후 Sandbox 창에서 조작 | 일시 정지 확인 후 VM 콘솔에서 조작 |
| 해상도 | 앱 또는 MCP에서 지정 | 게스트에서 설정하고 앱에서 확인 | 게스트에서 설정하고 앱에서 확인 |
| 데이터 | 현재 계정의 파일과 설정 공유 | 창을 닫으면 게스트 변경 사항이 사라짐 | VM에 변경 사항이 남을 수 있음 |

**한 번 저장한 검사를 여러 환경에서 실행할 수 있습니다.** 두 환경 이상을 연결하고 **연결된 환경에서 시나리오 비교 허용**을 선택하세요. 예를 들어 “저장한 주문 조회 검사를 자식 세션과 테스트 VM에서 실행하고, 어느 단계에서 결과가 달라졌는지 알려 줘”라고 요청하세요. [환경별 활용 사례와 시나리오 비교 방법](docs/environments.ko.md)에서 실제 MCP 요청 예시를 확인하세요.

## 업데이트는 어떻게 하나요?

대시보드나 트레이 앱이 실행 중이면 매일 GitHub에서 새 정식 버전을 확인합니다. 대시보드 아래의 버전 번호를 누르면 바로 확인하거나 자동 확인을 끌 수 있습니다. 모든 환경의 연결을 종료하고 클라이언트에서 MCP 서버를 중지한 뒤 **다운로드 및 설치**를 선택하세요. 릴리스 정보와 설치 파일의 해시를 검증하면 설치 마법사가 열립니다. 이전 버전을 사용한다면 [업데이트 안내](GUIDE.ko.md#업데이트)를 참고하세요.

## 개발과 배포

[0.3.0 변경 사항과 이전 버전에서 업데이트하는 방법](docs/releases/v0.3.0.md)

[개발 안내](docs/development.ko.md)에서 빌드, 통합 테스트와 배포 절차를 확인하세요. 버전별 변경 사항은 [GitHub 릴리스](https://github.com/raeseoklee/ego-desktop/releases)에 있습니다. 보안 문제는 [비공개로 알려 주세요](SECURITY.ko.md).

Ego Desktop에는 [MIT 라이선스](LICENSE)가 적용됩니다. 외부 구성 요소에는 각각의 [라이선스 조건](THIRD-PARTY-NOTICES.md)이 적용됩니다.
