# PadPilot

PadPilot은 XInput 게임패드로 Windows 데스크톱을 조작하는 트레이 앱입니다.

## 설치와 실행

1. [GitHub Releases](https://github.com/sh-yu/padpilot-windows/releases/latest)에서 `PadPilot-*-win-x64.zip`을 내려받습니다.
2. ZIP을 풀고 `PadPilot.exe`를 실행합니다. .NET 런타임이 포함되어 있습니다.
3. Xbox 계열 또는 다른 XInput 호환 패드를 연결합니다. 설정 창 상단에서 연결 상태를 확인할 수 있습니다.

Windows x64용 패키지입니다. Microsoft가 .NET 10을 지원하는 Windows 버전이 필요합니다. [지원 버전](https://learn.microsoft.com/dotnet/core/install/windows#supported-versions)

## 기본 조작

| 입력 | 동작 |
| --- | --- |
| 왼쪽 스틱 | 마우스 포인터 이동 |
| 오른쪽 스틱 | 상하·좌우 스크롤 |
| A / B / X | 왼쪽 클릭 / 오른쪽 클릭 / 휠 클릭 |
| Y | Esc |
| LB / RB | Backspace / Enter |
| LT / RT | 볼륨 낮추기 / 높이기 |
| 방향 패드 | 키보드 방향키 |
| 보기 / 메뉴 | Tab / 재생·일시정지 |
| 두 스틱 클릭 | 제어 일시정지 / 다시 시작 |

왼쪽 클릭을 누른 채 스틱을 움직이면 드래그할 수 있습니다. 설정에서 버튼 동작, 커서·스크롤 속도와 데드존을 바꾼 뒤 **저장**을 누르세요. 화상 키보드를 쓰려면 원하는 버튼에 **화상 키보드 열기**를 할당하세요.

설정 창을 닫으면 트레이에서 계속 실행됩니다. 아이콘을 두 번 클릭하면 설정 창이 열리고, 오른쪽 클릭 메뉴에서 제어를 일시정지하거나 앱을 종료할 수 있습니다. 로그인 시 실행을 켠 뒤 앱을 옮겼다면 새 위치에서 실행해 설정을 다시 저장하세요.

## 지원 범위

- 한 번에 패드 한 대를 사용합니다. 연결된 패드가 끊어지면 다른 XInput 슬롯을 검색합니다.
- 연결 또는 제어 재개 직후에는 버튼을 놓고 스틱을 가운데로 돌려야 합니다.
- 일반 HID·DirectInput 전용 패드는 XInput 장치로 인식되는 경우에 사용할 수 있습니다.
- 전체 화면 자동 일시정지는 기본값이 꺼짐입니다. 켜면 현재 창이 모니터 전체를 덮을 때 데스크톱 입력 변환을 멈춥니다. 게임에서 읽는 패드 입력은 계속 전달됩니다.
- Windows의 입력 권한 격리로 관리자 권한 창과 보안 데스크톱의 입력이 제한됩니다. [Windows 입력 API](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-sendinput)
- 설정 파일은 `%LOCALAPPDATA%\PadPilot\settings.json`에 저장됩니다.

## 개발

Windows와 .NET 10 SDK에서 실행합니다.

```powershell
dotnet build PadPilot/PadPilot.csproj -c Release
dotnet run --project tests/PadPilot.Tests.csproj -c Release
.\scripts\pack.ps1
```

패키지와 SHA-256 체크섬은 `dist`에 생성됩니다.
