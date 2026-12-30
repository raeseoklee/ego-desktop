# Windows Sandbox와 Hyper-V에서 테스트하기

[English](README.md) | **한국어** · [Ego Desktop](../README.ko.md)

PowerShell 스크립트로 Windows Sandbox 또는 실행 중인 Hyper-V 테스트 VM에서 한 번에 한 묶음의 명령을 실행합니다. 이 문서는 저장소의 스크립트에만 해당합니다. 0.4.0 개발 버전의 앱에서 게스트를 연결하려면 [환경별 활용 사례와 시나리오 비교 방법](../docs/environments.ko.md)을 참고하세요. 신뢰하는 테스트 환경을 사용하세요. 호스트가 .NET SDK로 x64 워커와 런타임을 준비하므로 게스트에는 SDK를 설치하지 않아도 됩니다.

## Windows Sandbox

이 스크립트는 로컬 자식 세션의 워커로 Sandbox를 시작합니다. 로컬 워커가 제한 모드나 관찰 전용이면 이 실행 요청을 차단합니다. 게스트 워커는 대시보드의 앱 허용 목록과 이미지 설정을 물려받지 않습니다. 게스트에 전달할 명령과 캡처 대상을 별도로 검토하세요.

Windows Sandbox를 활성화하고 로컬 자식 세션을 먼저 구성하세요. 저장소 최상위 폴더에서 다음 명령을 실행하세요.

```powershell
.\tests\Sandbox.ps1
```

자식 세션 안에서 Sandbox를 시작한 뒤 문자표를 열어 문자를 클릭하고 화면 요소와 캡처 결과를 확인합니다. 기본 문자표 배치를 사용하세요. 기존 Sandbox는 자동으로 종료되지 않으므로 다시 테스트하기 전에 닫으세요.

```powershell
$steps = @(
  @{op='launch';path='C:\Windows\System32\charmap.exe'},
  @{op='wait';ms=3000},
  @{op='snapshot'}
)
.\backends\Invoke-Guest.ps1 -Backend Sandbox -Steps $steps -PrepareOnly
```

실제로 실행하려면 `-PrepareOnly`를 빼세요. 게스트 안에 실행 경로가 있어야 하며 시작하는 데 1분 이상 걸릴 수 있습니다. `.wsb` 설정은 네트워크와 클립보드 리디렉션을 끕니다. 읽기 전용 패키지 폴더와 쓰기가 가능한 새 결과 폴더만 공유합니다. 게스트에서 만든 파일은 신뢰하기 전에 검사하세요.

## Hyper-V

PowerShell Direct를 지원하는 전용 Windows 테스트 VM을 켜고 게스트 화면의 잠금을 해제하세요. 게스트에는 탐색기를 실행하는 대화형 사용자가 한 명만 있어야 합니다. 그 사용자의 계정에 PowerShell Direct 권한이 있어야 합니다. 위 예제처럼 `$steps`를 정의하고 Hyper-V 관리자 권한으로 실행하세요.

```powershell
$credentials = Get-Credential
.\backends\Invoke-Guest.ps1 -Backend HyperV -VMName 'Example-Test-VM' -Credential $credentials -Steps $steps
```

스크립트는 VM 이름과 전원 상태를 확인하고 새 임시 폴더에 워커를 복사합니다. 해당 사용자 세션에서 실행 시간을 제한한 작업을 시작합니다. 결과를 가져오면 임시 폴더를 삭제합니다. 전송이 중단되면 파일이 남을 수 있습니다. VM 전원 상태나 검사점은 바꾸지 않습니다. `tests/HyperV.ps1`은 게스트 자격 증명을 요청하고 `bin`에 결과를 기록합니다.

## 주의 사항

앱이 VM에 가한 변경은 테스트가 끝나도 남을 수 있습니다. 로컬 트레이에서 직접 제어를 시작해도 이미 실행 중인 게스트 작업은 계속됩니다. 실행 중에는 게스트를 조작하지 마세요. `bin/guests`에는 용량이 큰 패키지와 명령 인수가 남을 수 있습니다. 게스트를 닫고 필요한 결과를 보관한 뒤 정리하세요.
