# Windows 앱 자동화

[English](automation.md) | **한국어** · [설치 안내](../GUIDE.ko.md)

## 먼저 권한을 선택하세요

대시보드의 **권한 및 개인정보**에서 설치본별로 설정합니다. `session_status`로 access, images, recording, maskPasswords 값을 확인할 수 있습니다. MCP는 설정을 바꿀 수 없습니다. 설정을 변경하거나 **직접 제어**를 누르면 다음 확인 지점에서 중단됩니다. 이미 실행된 작업은 되돌아가지 않습니다.

- **전체 허용**은 첫 사용을 포함해 access.json 파일이 없을 때 적용됩니다. 임의의 프로그램에 인수를 전달해 실행할 수 있고 요청 시 전체 화면 캡처와 녹화가 가능합니다.
- **제한 모드**는 실행하거나 연결할 앱의 로컬 실행 파일 경로를 확인합니다. 실행 인수, 링크 경로, 주요 명령 실행 프로그램을 차단합니다. `press`는 영문자, D0–D9, 편집·탐색 키와 ControlKey 또는 ShiftKey 조합, 단독 Escape를 지원합니다. 허용된 앱도 파일이나 다른 프로그램을 열 수 있으므로 보호된 위치에 있는 신뢰하는 앱만 선택하세요.
- **관찰 전용**은 이미 실행 중인 허용 앱만 조회합니다. 실행, 입력 및 MCP 해상도 변경이 차단됩니다. 이미지가 필요 없으면 꺼두세요. 화면 요소의 이름에도 민감한 정보가 포함될 수 있습니다.

두 화면은 같은 계정을 사용합니다. 신뢰하기 어려운 코드는 별도 테스트 VM에서 예시 데이터로 시험하세요. 모델에 결과를 보내기 전에 [개인정보 처리방침](../PRIVACY.ko.md)을 확인하세요.

## 실행과 검증

`desktop_run`에 1~64단계를 전달합니다. 첫 단계는 절대 경로를 지정하는 `launch` 또는 자식 세션의 현재 PID를 지정하는 `attach`입니다. 아래는 테스트 앱 기준 예시입니다. 실제 PID와 `snapshot`에서 확인한 요소 ID로 바꾸세요. 요소를 조작하려면 대상 창이 앞에 있어야 합니다. 워커의 작업 묶음 제한 시간은 50초입니다.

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
- `move`, `right_click`, `double_click`, `scroll`, `drag`는 자식 화면 픽셀 기준 x와 y를 사용합니다. 스크롤 delta는 휠 눈금 단위로 1~120은 위쪽, 음수는 아래쪽입니다. 드래그는 같은 전경 창 안에서 toX와 toY까지 기본 350ms, 최대 5000ms 동안 이동합니다.
- maximize, minimize, restore, type(text), press(key), wait(ms), capture_window, capture, record, stop_record도 지원합니다. 전체 캡처에는 전체 화면 권한이 필요합니다. 창 영역 캡처에는 겹친 다른 창이 보일 수 있고 가림 처리는 감지된 비밀번호 칸에만 적용됩니다. 보관 기간이 0일이면 자동 정리를 끕니다. 완료 보고서와 관련 생성 파일만 정리합니다.

## 저장과 재실행

1. `scenario_save`에 title과 위 steps를 전달하면 실행 없이 저장합니다. 로컬 scenarios 폴더에 제목, 경로, 요소 선택 정보, 좌표가 남습니다. 민감한 이름은 피하고 불필요한 템플릿 JSON은 해당 폴더에서 별도로 삭제하세요.
2. 반환된 id를 `scenario_list`에 전달해 단계와 requiredInputs를 확인합니다. PID, 실행 인수, 키와 텍스트는 매번 새로 전달합니다. 예제는 `scenario_run`에 id와 `"inputs":[{"step":1,"value":"1234"},{"step":4,"value":"example"}]`을 전달합니다. 단계 번호는 1부터 시작하고 현재 권한을 다시 검사합니다.
3. 두 실행의 runId를 `compare_runs`의 baseline과 current에 지정합니다. summary.json의 결과, 시도한 동작 순서, 실패 단계, 시간과 프레임 수를 비교합니다. 화면 차이는 report.html에서 직접 확인하세요. 동작 순서가 같아도 결과는 다를 수 있어 검증 단계를 넣는 것이 좋습니다.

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
