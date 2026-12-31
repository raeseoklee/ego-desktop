# Windows 앱 자동화

[English](automation.md) | **한국어** · [설치 안내](../GUIDE.ko.md)

0.4.0에서 일반 명령은 대시보드에서 선택한 환경에만 적용됩니다. `session_status`로 `backend`, `control`, `resolution`, `resize`, `matrix`를 확인하세요. `scenario_matrix`로 같은 시나리오를 비교하는 방법은 [환경별 활용 사례와 시나리오 비교 방법](environments.ko.md)을 참고하세요.

대시보드에서 편집하고 이미지 차이를 확인하는 방법은 [시나리오 및 실행 기록](workspace.ko.md)을 참고하세요. `run_details`에 `runId`를 전달하면 이미지를 요청하지 않고도 실행 요약과 실패한 동작을 확인할 수 있습니다.

## 먼저 권한을 선택하세요

대시보드의 **권한 및 개인정보**에서 설치본별로 설정합니다. `session_status`로 access, images, recording, maskPasswords 값을 확인할 수 있습니다. MCP는 설정을 바꿀 수 없습니다. 설정을 변경하거나 **직접 제어**를 누르면 다음 확인 지점에서 중단됩니다. 이미 실행된 작업은 되돌아가지 않습니다.

- 0.9.0-beta.1 베타 버전에서 access.json 파일이 없으면 **제한 모드**로 시작합니다. **전체 허용**을 선택하면 임의의 프로그램에 인수를 전달해 실행할 수 있고 요청 시 전체 화면 캡처와 녹화가 가능합니다.
- **제한 모드**는 실행하거나 연결할 앱의 로컬 실행 파일 경로를 확인합니다. 실행 인수, 링크 경로, 주요 명령 실행 프로그램을 차단합니다. `press`는 영문자, D0–D9, 편집·탐색 키와 ControlKey 또는 ShiftKey 조합, 단독 Escape를 지원합니다. 허용된 앱도 파일이나 다른 프로그램을 열 수 있으므로 보호된 위치에 있는 신뢰하는 앱만 선택하세요.
- **관찰 전용**은 이미 실행 중인 허용 앱만 조회합니다. 실행, 입력 및 MCP 해상도 변경이 차단됩니다. 이미지가 필요 없으면 꺼두세요. 화면 요소의 이름에도 민감한 정보가 포함될 수 있습니다.

두 화면은 같은 계정을 사용합니다. 신뢰하기 어려운 코드는 별도 테스트 VM에서 예시 데이터로 시험하세요. 모델에 결과를 보내기 전에 [개인정보 처리방침](../PRIVACY.ko.md)을 확인하세요.

## UIA 지원 여부 확인

테스트를 맡기는 사람은 보통 UIA 코드를 작성할 필요가 없습니다. Ego Desktop의 워커가 Windows UI Automation(UIA)을 통해 대상 앱의 화면 요소를 조회합니다. 앱 개발자가 별도로 작업해야 하는지는 원하는 요소와 동작이 UIA에 제공되는지에 달려 있습니다.

### 저장 버튼을 누르지 않고 상태만 확인하려면

**관찰 전용**에서 이미 실행 중인 허용 앱을 대상으로 시험할 수 있습니다. 에이전트에게 “저장 버튼을 누르지 말고 활성화되어 있는지만 확인해 줘”라고 요청하세요. 아래 JSON은 에이전트가 `desktop_run`에 전달할 수 있는 예시입니다.

1. 선택한 환경에서 대상 앱의 프로세스 ID(PID)를 확인하세요. 아래 `1234`를 실제 PID로 바꾸세요. `snapshot`은 스크린샷 대신 화면 요소의 이름, ID, 종류, 위치와 활성 상태를 반환합니다.

```json
{
  "steps": [
    {"op":"attach","pid":1234},
    {"op":"snapshot"}
  ]
}
```

2. 결과에서 버튼을 찾으세요. 예를 들어 버튼의 `automationId`가 `submit`이고 종류가 `ControlType.Button`이면 다음처럼 확인할 수 있습니다. 실제 앱의 ID와 PID를 사용하세요.

```json
{
  "steps": [
    {"op":"attach","pid":1234},
    {"op":"find","selector":{"automationId":"submit","controlType":"Button"}},
    {"op":"assert_element","selector":{"automationId":"submit","controlType":"Button"},"state":"enabled"}
  ]
}
```

버튼이 비활성 상태라면 마지막 단계에서 검증에 실패합니다. 버튼이 활성화되어 있어도 실제로 저장에 성공한다는 뜻은 아닙니다. 저장 결과를 시험하려면 테스트 데이터로 작업한 뒤 완료 문구나 저장된 값을 별도로 확인하세요.

### 화면에는 보이는데 요소를 찾지 못한다면

| 상황 | 확인할 사항 |
| --- | --- |
| 표준 Win32, Windows Forms, WPF 컨트롤 | Windows가 제공하는 [UIA 공급자](https://learn.microsoft.com/windows/win32/winauto/uiauto-providersoverview)를 통해 조회할 수 있습니다. 실제 앱의 `snapshot` 결과를 먼저 확인하세요. |
| 같은 이름의 버튼이 여러 개 있음 | 고유한 `automationId`를 사용하세요. 이름과 `controlType`을 함께 지정해도 여러 개가 일치하면 워커가 멈춥니다. |
| 버튼은 보이지만 `invoke`가 실패함 | 버튼이 활성 상태인지, 앱이 `InvokePattern`을 지원하는지 확인하세요. 클릭할 위치를 확인할 수 있으면 `focus` 후 요소를 지정해 `click`을 시도하세요. |
| 직접 그린 표나 캔버스가 하나의 요소로만 보임 | 캡처를 허용한 경우 `capture_window`로 위치를 확인하세요. 좌표를 클릭할 때는 선택한 화면의 왼쪽 위를 원점으로 계산하세요. |
| 직접 개발한 앱에서 셀 단위 검증이 필요함 | 앱에서 각 셀을 UIA 요소로 제공하고 고유한 ID와 필요한 동작을 구현하세요. [WPF 사용자 지정 컨트롤 예제](https://learn.microsoft.com/dotnet/desktop/wpf/controls/ui-automation-of-a-wpf-custom-control)를 참고하세요. |

먼저 대상 창과 스크롤 위치를 확인하세요. 워커는 화면 밖에 있는 요소와 비밀번호 입력란을 조회 대상에서 제외합니다. `snapshot`은 최대 512개까지만 기록합니다. Ego Desktop에는 자체 OCR 기능이 없습니다. 이미지 해석은 연결한 에이전트의 기능에 따라 달라집니다. 해상도나 창 위치가 바뀌면 좌표를 다시 확인하세요.

## 실행과 검증

`desktop_run`은 `runId`와 실행 로그를 텍스트로 반환합니다. 요청한 스크린샷은 PNG 이미지로 반환합니다. `attach`에 실행 파일의 절대 경로를 `path`로 함께 지정하면 워커가 해당 PID의 실행 파일과 경로가 일치하는지 확인합니다.

`desktop_run`에 1~64단계를 전달합니다. 첫 단계는 절대 경로를 지정하는 `launch` 또는 선택한 환경의 현재 PID를 지정하는 `attach`입니다. 아래는 테스트 앱 기준 예시입니다. 실제 PID와 `snapshot`에서 확인한 요소 ID로 바꾸세요. 요소를 조작하려면 대상 창이 앞에 있어야 합니다. 워커의 작업 묶음 제한 시간은 50초입니다.

0.9.0-beta.2 개발 버전에서 `wait` 한 번에 지정할 수 있는 최대 시간은 30,000ms입니다. `wait`의 합이 50,000ms 이상이면 시작 전에 거부합니다. 앱 실행과 입력 시간도 필요하므로 `wait_for`로 조건을 확인하거나 작업을 여러 번에 나눠 요청하세요. 연결 끊김, 사용 중 또는 정책 위반으로 거부되면 일회성 승인이 유지됩니다. 자식 세션에서 앱을 실행하거나 게스트에 요청을 전달하면 이후 단계가 실패해도 승인을 사용한 것으로 처리합니다.

전경 입력이 필요하면 앱 연결이나 실행 다음에 `{"op":"focus"}`를 넣으세요. 최소화된 창을 복원할 수 있으며 Windows가 활성화를 거부하면 대상 앱과 노출된 제목 표시줄을 확인한 뒤 한 번 클릭할 수 있습니다. 전경을 확인하지 못하면 중단합니다. 작업 도중 전경을 잃어도 입력을 중단합니다. 관찰 전용에서는 focus가 차단됩니다.

```json
{
  "steps": [
    {"op":"attach","pid":1234},
    {"op":"focus"},
    {"op":"wait_for","selector":{"automationId":"editor","controlType":"Edit"},"state":"enabled","ms":3000},
    {"op":"set_value","selector":{"automationId":"editor"},"text":"example"},
    {"op":"invoke","selector":{"automationId":"submit"}},
    {"op":"assert_element","selector":{"automationId":"result","name":"Passed"}}
  ]
}
```

- `snapshot`은 최대 512개 요소를 기록합니다. `find`는 정확한 automationId 또는 name으로 조회합니다. controlType에 Edit 또는 ControlType.Edit 등을 지정해 범위를 좁힐 수 있습니다. 여러 요소가 일치하면 실패합니다. 화면 밖이나 비밀번호 요소는 제외됩니다. absent는 UI 자동화로 접근할 수 없는 경우에도 성립합니다.
- `click`에는 selector 또는 x와 y를 지정합니다. `invoke`와 `set_value`는 앱에서 해당 UI 자동화 패턴을 지원해야 합니다. `assert_element`는 즉시 확인하고 `wait_for`는 기본 5초, 최대 30초 기다립니다. 상태는 visible, absent, enabled, disabled, checked, unchecked 또는 text와 함께 쓰는 value입니다.
- `move`, `right_click`, `double_click`, `scroll`, `drag`는 선택한 화면에서 픽셀 단위로 x와 y를 지정합니다. 스크롤할 때 `delta`에 휠 눈금 수를 지정하세요. 1부터 120까지는 위로, -1부터 -120까지는 아래로 움직입니다. 드래그는 같은 전경 창 안에서 `toX`, `toY`가 가리키는 지점까지 기본 350ms, 최대 5000ms 동안 이동합니다.
- maximize, minimize, restore, type(text), press(key), wait(ms), capture_window, capture, record, stop_record도 지원합니다. 전체 캡처에는 전체 화면 권한이 필요합니다. 창 영역 캡처에는 겹친 다른 창이 보일 수 있고 가림 처리는 감지된 비밀번호 칸에만 적용됩니다. 보관 기간이 0일이면 자동 정리를 끕니다. 완료 보고서와 관련 생성 파일만 정리합니다.

## 저장과 재실행

1. `scenario_save`에 `title`과 위 예제의 `steps`를 전달하세요. 서버는 명령을 실행하지 않고 저장합니다. 로컬 `scenarios` 폴더에 제목, 경로, 요소 선택 정보, 좌표가 남습니다. 민감한 이름은 피하고 불필요한 템플릿 JSON은 해당 폴더에서 별도로 삭제하세요.
2. 반환된 id를 `scenario_list`에 전달해 단계와 requiredInputs를 확인합니다. PID, 실행 인수, 키와 텍스트는 매번 새로 전달합니다. 예제는 `scenario_run`에 id와 `"inputs":[{"step":1,"value":"1234"},{"step":4,"value":"example"}]`을 전달합니다. 단계 번호는 1부터 시작하고 현재 권한을 다시 검사합니다.
3. 두 실행의 runId를 `compare_runs`의 baseline과 current에 지정합니다. summary.json의 결과, 시도한 동작 순서, 실패 단계, 시간과 프레임 수를 비교합니다. 화면 차이는 report.html에서 직접 확인하세요. 동작 순서가 같아도 결과는 다를 수 있어 검증 단계를 넣는 것이 좋습니다.

## 화면 기록과 보고서

대상 창이 입력을 받을 수 있을 때 `{"op":"record"}`를 실행하세요. 창을 바꾸거나 닫기 전에 `{"op":"stop_record"}`를 실행하세요. 워커는 각 동작 사이와 대기 중에 선택한 영역을 초당 최대 4장씩, 한 번의 작업에서 최대 240장까지 저장합니다. 한 동작이 오래 걸리면 일부 구간이 빠질 수 있습니다.

`report.html`과 JPEG 파일을 같은 폴더에 두세요. 별도 코덱이나 웹 서버 없이 녹화 화면을 소리 없이 재생하거나 원하는 시점으로 이동할 수 있습니다. 시간 초과나 비정상 종료 시 기록이 일부만 남을 수 있습니다. 공유하기 전에 [민감한 정보가 포함됐는지 확인하세요](../PRIVACY.ko.md).

## 세션 제어

먼저 `session_status`로 상태를 확인하세요. 연결이 끊겨 있으면 `session_start`를 호출하세요. 작업이 없을 때 `session_resize`에 정수형 `width`와 `height`를 전달하세요. `session_check` 또는 `EgoDesktop.Mcp.exe --check`로 실제 해상도를 확인하세요. `session_handoff`로 직접 제어를 요청한 뒤에는 사용자가 제어권을 돌려줄 때까지 기다리세요. 현재 상태를 다시 읽고 다음 작업을 정하세요.

[개발자용 검사와 통합 테스트](development.ko.md)
