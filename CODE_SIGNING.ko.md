# 코드 서명 정책

[English](CODE_SIGNING.md) | **한국어** · [개인정보 처리방침](PRIVACY.ko.md) · [보안 안내](SECURITY.md)

**현재 서명 상태는 미서명입니다.** Ego Desktop v0.2.2에는 Windows Authenticode 서명이 없습니다. [SignPath Foundation](https://signpath.org/) 신청 준비 단계이며, 재단의 승인이나 후원을 받은 상태가 아닙니다.

설치 파일은 [GitHub 릴리스](https://github.com/raeseoklee/ego-desktop/releases)에서 받으세요. 릴리스 설명에 서명 여부를 표시합니다. [체크섬 및 GitHub 출처 증명 확인](SECURITY.md#release-verification)과 Windows 게시자 확인은 별개의 절차입니다.

## 담당자

현재 [@raeseoklee](https://github.com/raeseoklee)가 아래 세 역할을 맡습니다.

- **커밋 담당자**는 소스, 의존성, 빌드 구성을 관리합니다.
- **검토자**는 외부 기여를 병합하기 전에 CI와 설치 스크립트 변경을 포함해 검토합니다.
- **서명 승인자**는 검토한 커밋과 릴리스를 대조하고 프로덕션 서명 요청마다 직접 승인 또는 거부합니다.

서명에 참여하기 전에 모든 담당자는 GitHub와 SignPath에 다중 인증을 적용해야 합니다. 서명 자격 증명을 코드, 풀 리퀘스트, 로그, 릴리스에 포함하지 않습니다.

## 서명 대상과 공개 절차

현재 [Windows 워크플로](https://github.com/raeseoklee/ego-desktop/blob/main/.github/workflows/windows.yml)는 GitHub 제공 러너에서 빌드합니다. main 최신 커밋에 버전과 일치하는 정식 태그를 푸시하면 패키지 검사 후 자동으로 공개합니다. 풀 리퀘스트에서는 공개할 수 없습니다.

**SignPath 서명 릴리스를 시작하기 전**에 다음 절차를 적용합니다.

1. 검토한 태그에서 공식 워크플로가 만든 파일만 허용합니다. 커밋, 버전, 의존성 변경, 워크플로, 테스트 결과와 파일을 대조합니다.
2. 서명 대상은 프로젝트의 x64 설치 파일, EgoDesktop.exe, EgoDesktop.Mcp.exe, Worker.exe로 제한합니다. SignPath에서 제품명 **Ego Desktop**과 동일한 릴리스 버전을 강제합니다. 로컬 빌드, 외부 프로그램, 런타임, 사용자가 제공한 파일은 서명하지 않습니다. [제3자 라이선스](THIRD-PARTY-NOTICES.md)는 그대로 유지합니다.
3. 프로덕션 서명 요청마다 담당자가 직접 승인합니다. 서명이나 검증이 실패하면 배포를 중단하며 미서명 파일로 대체하지 않습니다.
4. Authenticode 서명과 승인된 게시자를 확인하고 패키지 테스트를 다시 실행합니다. 서명이 끝난 설치 파일로 체크섬과 출처 증명을 생성한 뒤 검증한 파일만 공개합니다.

승인 후 재단을 통해 서명한 릴리스에는 다음 문구를 넣습니다. Windows 게시자는 SignPath Foundation으로 표시됩니다.

> Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

## 의심스러운 파일 신고

실행을 중단하고 [관리자](https://github.com/raeseoklee)에게 릴리스 주소, 파일명, SHA-256, 표시된 게시자를 비공개로 알려주세요. 화면 캡처나 인증 정보, 고객 데이터는 제외하세요. 재단 서명 오용이 의심되면 [재단 신고 절차](https://signpath.org/terms)도 이용하세요. 관리자는 관련 서명 요청을 중단하고 재단과 함께 조사합니다.
