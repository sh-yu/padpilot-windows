# PadPilot

PadPilot은 XInput 게임패드로 Windows 데스크톱과 웹 브라우저를 조작하는 트레이 앱입니다.

## 설치와 실행

1. [GitHub Releases](https://github.com/sh-yu/padpilot-windows/releases/latest)에서 **PadPilot-*-win-x64.zip**을 내려받습니다.
2. ZIP을 풀고 **PadPilot.exe**를 실행합니다. .NET 런타임이 포함되어 있습니다.
3. Xbox 계열 또는 다른 XInput 호환 패드를 연결합니다. 설정 창 상단에서 패드와 현재 적용된 프로필을 확인할 수 있습니다.

Windows x64용 패키지입니다. Microsoft가 .NET 10을 지원하는 Windows 버전이 필요합니다. [지원 버전](https://learn.microsoft.com/dotnet/core/install/windows#supported-versions)

## 웹서핑 기본 조작

Chrome, Edge, Firefox, Brave, Vivaldi, Opera, Waterfox 또는 Zen이 앞에 오면 **웹서핑** 프로필로 전환됩니다. 브라우저 확장 설치 없이 키보드 단축키와 Windows 입력을 사용합니다.

| 입력 | 짧게 누르거나 움직이기 | 길게 누르기 |
| --- | --- | --- |
| 왼쪽 스틱 | 커서 이동 | 스틱을 누른 채 움직이면 정밀 이동 |
| 오른쪽 스틱 | 세로 스크롤 | |
| A / X | 왼쪽 클릭 / 휠 클릭(링크를 새 탭으로 열기) | A를 누른 채 스틱 이동으로 드래그 |
| B | 뒤로 가기 | 오른쪽 클릭 |
| Y | 주소창 포커스 | 주소창 포커스와 Windows 화상 키보드 열기 |
| LB / RB | 이전 탭 / 다음 탭 | |
| LT / RT | 한 페이지 위 / 아래 | 페이지 이동 반복 |
| 방향 패드 ← / → | 뒤로 / 앞으로 가기 | |
| 방향 패드 ↑ / ↓ | 위 / 아래 방향키 | |
| 보기 | 페이지에서 찾기 | 닫은 탭 다시 열기 |
| 메뉴 | 새 탭 | 현재 탭 닫기 |
| 두 스틱 클릭 | 제어 일시정지 / 다시 시작 | |

길게 누르기 동작이 있는 버튼은 짧게 눌렀다가 뗄 때 기본 동작이 실행됩니다. 앱이나 입력란에 따라 페이지 이동과 일부 단축키의 동작이 달라질 수 있습니다. 화상 키보드는 Windows 기능을 사용합니다. [Chrome 단축키](https://support.google.com/chrome/answer/157179) · [Firefox 단축키](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly)

## 프로필 편집

- **버튼**에서 기본 동작과 길게 누르기 동작을 지정합니다. 누르는 동안 유지, 한 번 실행, 반복을 선택할 수 있으며 길게 누르는 기준과 반복 타이밍을 밀리초로 조절합니다.
- **스틱 · 트리거**에서 각 스틱의 속도, 데드존, 반응 곡선과 Y축 반전을 설정합니다. 좌우 스크롤, 작은 단위 스크롤, L3 정밀 이동 속도와 트리거 작동점도 조절할 수 있습니다.
- **앱 연결**에 실행 파일 이름을 한 줄에 하나씩 입력해 전환 규칙을 만듭니다. 자동 전환을 끄거나 연결되지 않은 앱을 사용할 때는 기본 프로필이 적용됩니다. 특정 앱에서 출력을 멈추려면 해당 앱과 연결한 프로필의 **이 프로필에서 Windows 제어**를 끄세요.
- **입력 테스트**가 앞에 있는 동안에는 Windows로 입력을 보내지 않고 스틱·트리거 값과 버튼 상태를 표시합니다.
- 추가, 복제, 가져오기, 내보내기로 프로필을 관리합니다. JSON으로 공유할 수 있으며, 편집 내용은 **변경 저장**을 눌러 적용합니다.

트레이의 **프로필** 메뉴에서 재실행하기 전까지 특정 프로필을 고정하거나 **자동 / 기본 프로필**로 돌아갈 수 있습니다. 설정 창을 닫아도 트레이에서 계속 실행됩니다. 트레이에서 앱을 종료할 수 있습니다.

## 기존 설정과 지원 범위

- 1.0에서 저장한 버튼 매핑, 속도, 데드존과 옵션은 **데스크톱** 프로필로 불러옵니다. **웹서핑** 프로필과 브라우저 자동 전환이 추가됩니다.
- 기본 데스크톱 조작은 좌우 스틱으로 커서와 스크롤, A/B/X로 클릭, Y로 Esc, 방향 패드로 방향키, LT/RT로 볼륨 제어입니다.
- 한 번에 XInput 패드 한 대를 사용합니다. 연결 또는 프로필 전환 직후에는 버튼을 놓고 스틱을 가운데로 돌려야 합니다.
- 전체 화면 자동 일시정지는 프로필별 옵션입니다. 게임이 읽는 패드 입력은 계속 전달됩니다. 관리자 권한 창과 보안 데스크톱 입력은 Windows 입력 권한 격리의 영향을 받습니다. [Windows 입력 API](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-sendinput)
- 설정 파일은 **%LOCALAPPDATA%\PadPilot\settings.json**에 저장됩니다. 로그인 시 실행을 켠 뒤 프로그램을 옮겼다면 새 위치에서 실행해 설정을 다시 저장하세요.

## 개발

Windows와 .NET 10 SDK에서 실행합니다.

~~~powershell
dotnet build PadPilot/PadPilot.csproj -c Release
dotnet run --project tests/PadPilot.Tests.csproj -c Release
.\scripts\pack.ps1
~~~

패키지와 SHA-256 체크섬은 **dist**에 생성됩니다.
