# ClaudeUsage for Windows

<div align="right">
  <b>한국어</b> · <a href="#english">English</a>
</div>

Windows 11 x64에서 Claude, Codex, Gemini 사용량을 알림 영역 플라이아웃과 떠다니는 WPF 위젯으로 확인하는 앱입니다. 현재 버전은 1.8.2이며 macOS 1.8.2와 기능이 같습니다. ZIP은 **코드 서명되지 않았습니다**.

## 현재 범위

- Claude, Codex, Gemini를 독립적으로 60초마다 갱신하고 한쪽 오류 시 다른 서비스와 마지막 정상 값을 유지
- 서비스별 표시 여부 선택. 기본은 Claude와 Codex 표시, Gemini 숨김이며 숨긴 서비스는 조회하지 않음
- 5시간·주간·서버 제공 모델별 한도, 리셋 시간, Codex 리셋 크레딧, 오늘 토큰과 서비스별 상세 표시
- Claude 주간 사용량을 Code·채팅·Cowork·기타 비율로 나눈 주간 사용 내역. 위젯에서는 펼친 상태로 고정 가능
- 세로·가로·화살표 전환·서비스별 분리 위젯과 위젯 창별 위치·모니터 저장
- 항상 위, Windows 시작 시 실행, 다크/라이트/시스템 모드, 당근/토스/하이브리드/도넛/헤일로 바/오라 테마
- 한국어/영어와 Mimo, Lumi, Kumo, Dot, Navi, Bori, Muru, Tori, Pico, 그리고 이 PC의 Codex에서 선택한 펫을 보여 주는 Codex Pet까지 10종 펫
- 사용량 70%·90%, 초기화, 로그인 만료·조회 실패 알림과 새 버전 자동 확인. 모두 기본은 꺼짐
- 명시적으로 켠 경우에만 5분 간격, 최대 14일/4,200개의 로컬 사용량 기록과 오늘 토큰의 API 비용 추정

macOS 앱과 다른 점은 다음과 같습니다.

- 메뉴바 라벨 대신 알림 영역에 표시 중인 서비스마다 숫자 아이콘을 하나씩 표시합니다.
- Chrome, Edge, Brave의 세션은 Windows App-Bound Encryption 때문에 읽을 수 없으며 앱도 읽으려고 시도하지 않습니다. 앱 자체 창에서 로그인하거나, 동의한 뒤 Firefox 세션을 가져오거나, 세션을 직접 입력합니다.
- Windows 글꼴과 Windows 알림을 사용합니다. Claude나 Codex 데스크톱 앱의 아이콘을 찾지 못하면 앱에 포함된 서비스 아이콘을 표시합니다.
- Windows 시작 시 실행은 ZIP에서는 현재 사용자 Run 키, MSIX에서는 Startup Task로 동작합니다.

## 설치 — Windows 11 x64

### 요구사항

- Windows 11 x64. `win-arm64`는 실제 장치 검증 전까지 배포하지 않습니다.
- 앱의 Claude·Gemini 로그인 창: [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)이 필요합니다. Windows 11에는 보통 포함되어 있지만 앱이 찾지 못하면 별도로 설치해야 합니다. Firefox 세션 가져오기와 세션 직접 입력에는 필요하지 않습니다.
- Codex 사용량: `codex app-server`를 지원하는 공식 Codex 앱/CLI가 설치되고 로그인되어 있어야 합니다.
- 새로고침 중 `claude.ai`, Codex가 사용하는 OpenAI 서비스, `gemini.google.com`에 연결할 네트워크. 업데이트를 확인할 때는 `api.github.com`에도 연결합니다.

### ZIP 실행

`windows-v<version>` 릴리스가 게시된 경우 [GitHub Releases](https://github.com/jaewoo4200/ClaudeUsage/releases)에서 다음 두 파일을 함께 받습니다. 버전 1.8.2의 릴리스 이름은 `windows-v1.8.2`, ZIP 이름은 `ClaudeUsage-Windows-1.8.2-win-x64.zip`입니다.

```text
ClaudeUsage-Windows-<version>-win-x64.zip
ClaudeUsage-Windows-<version>-win-x64.zip.sha256
```

PowerShell에서 체크섬을 확인합니다.

```powershell
Get-FileHash .\ClaudeUsage-Windows-*-win-x64.zip -Algorithm SHA256
Get-Content .\ClaudeUsage-Windows-*-win-x64.zip.sha256
```

두 해시가 같으면 ZIP **전체를 폴더에 압축 해제**하고 `ClaudeUsage.Windows.exe`를 실행합니다. 실행에 별도 .NET 설치는 필요하지 않습니다. 압축 파일 내부에서 exe만 직접 실행하거나 exe 하나만 복사하면 안 됩니다.

현재 ZIP과 실행 파일은 코드 서명되지 않았으므로 SmartScreen이 첫 실행을 경고할 수 있습니다. 신뢰할 수 있는 태그·체크섬·소스와 일치하는 빌드인지 확인한 뒤에만 실행하세요. 서명된 설치 프로그램/MSIX는 아직 제공하지 않습니다.

### 첫 연결

Codex가 로그인되지 않았다면 터미널에서 다음을 실행합니다.

```powershell
codex login
```

Codex GUI는 계속 켜 둘 필요가 없습니다. ClaudeUsage가 새로고칠 때 설치된 실행 파일의 로컬 `codex app-server`를 시작합니다. Claude는 플라이아웃의 **로그인하기**나 알림 영역 메뉴의 **Claude 로그인**에서 WebView2로 `claude.ai`에 직접 로그인합니다. 로그인 창의 **브라우저 연결**에서는 동의한 뒤 Firefox 프로필의 세션을 가져오거나 **고급: 세션 직접 입력**에 `sessionKey` 값을 넣을 수 있습니다.

Gemini는 **설정 → 표시할 서비스**에서 켜고 **설정 → 계정**의 Gemini 행에 있는 링크 아이콘 단추(**Gemini 연결**)로 연결 창을 엽니다. 이 창에서 앱 로그인 창을 열어 Google 계정으로 로그인하거나, 동의한 뒤 Firefox 프로필의 세션을 가져오거나, Gemini 요청의 Cookie 헤더와 Google 계정 번호를 직접 입력합니다. Google이 앱 창의 로그인을 거부하면 나머지 두 방법을 사용하세요. 저장된 세션이 만료됐을 때 같은 브라우저 프로필과 계정에서 세션을 다시 읽는 자동 재연결은 별도로 동의한 경우에만 동작하며 언제든 끌 수 있습니다.

세 서비스는 독립적이므로 Claude 로그인을 건너뛰고 Codex만 사용할 수도 있습니다.

## 데이터 출처와 개인정보

| 기능 | 출처/동작 | 저장 또는 접근 경로 |
|---|---|---|
| Codex 한도·오늘 토큰 | 설치된 Codex의 `account/rateLimits/read`, `account/usage/read` | Codex 인증 소유권을 유지하며 `%USERPROFILE%\.codex\auth.json`을 직접 읽거나 토큰을 저장하지 않음 |
| Claude 한도 | 격리된 WebView2 로그인, 동의한 Firefox 프로필, 직접 입력 중 하나로 연결한 본인 세션으로 `claude.ai` 사용량 조회 | Claude 세션 쿠키 헤더를 `%LOCALAPPDATA%\ClaudeUsage\claude-session.dat`에 Windows DPAPI `CurrentUser`로 암호화 |
| Gemini 웹·앱 한도 | 앱 로그인 창, 동의한 Firefox 프로필, 직접 입력 중 하나로 연결한 본인 Google 세션으로 `gemini.google.com`의 5시간·주간 한도 조회 | 세션: `%LOCALAPPDATA%\ClaudeUsage\gemini-session.dat`에 DPAPI `CurrentUser`로 암호화. 자동 재연결 동의와 최근 시도·실패 기록: `%LOCALAPPDATA%\ClaudeUsage\gemini-connection.json`, 쿠키 없음. 앱 로그인 창의 브라우저 프로필: `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini`, 이 창을 통한 자동 재연결을 허용한 동안에만 유지 |
| Firefox 세션 가져오기 | 사용자가 동의한 연결과 Gemini 자동 재연결에서만 선택한 프로필의 `claude.ai` 또는 Google 로그인 쿠키를 읽음 | `%LOCALAPPDATA%\ClaudeUsage\tmp\firefox-*`에 만든 임시 사본에서 읽은 뒤 삭제. Chrome·Edge·Brave 세션은 읽지 않음 |
| 일반 설정 | 위젯, 테마, 언어, 실행 경로 등 | `%LOCALAPPDATA%\ClaudeUsage\settings.json`; 인증 쿠키 없음 |
| 선택형 사용량 기록 | 세 서비스의 5분 간격 퍼센트와 모델 식별자/이름·오늘 토큰·시각 | `%LOCALAPPDATA%\ClaudeUsage\usage-history.json`; 최대 14일 또는 4,200개 샘플 |
| 선택형 Claude Code 집계 | 오늘 수정된 `%USERPROFILE%\.claude\projects\**\*.jsonl`에서 시각, 모델명, 요청·메시지 ID, 숫자형 usage 필드만 사용해 오늘 토큰과 API 비용 추정액을 합산. `CLAUDE_CONFIG_DIR`을 설정했다면 그 아래 `projects` 사용 | 읽기 전용 집계이며 JSONL 내용, 프롬프트, 응답, 파일명, 프로젝트명을 기록 파일에 복사하지 않음 |
| 선택형 Codex 비용 추정 | 오늘 수정된 `%USERPROFILE%\.codex\sessions`와 `archived_sessions`의 `*.jsonl`에서 시각, 모델명, 요청·턴 ID, 숫자형 usage 필드만 사용해 API 비용을 추정. `CODEX_HOME`을 설정했다면 그 폴더 사용 | 읽기 전용이며 로그 내용이나 비용을 기록 파일에 저장하지 않음 |
| Codex Pet | Codex에서 선택한 펫의 설정과 이미지를 `%USERPROFILE%\.codex` 또는 `CODEX_HOME`, 설치된 Codex 데스크톱 앱에서 읽음 | 읽기 전용이며 복사본을 저장하지 않음 |
| Windows 자동 시작 | ZIP은 현재 사용자 Run 키, MSIX는 패키지 ID 기반 Startup Task | ZIP: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`; MSIX: Windows 시작 앱 |
| 선택형 알림 | 사용자가 켠 경우에만 한도·초기화·연결 알림을 Windows 알림으로 표시 | 중복 방지 상태: `%LOCALAPPDATA%\ClaudeUsage\notification-state.json`(한도 식별자·퍼센트·시각·실패 횟수). ZIP은 첫 알림을 보내거나 권한을 요청할 때 `HKCU\Software\Classes\AppUserModelId\ClaudeUsage.Windows`와 `%LOCALAPPDATA%\ClaudeUsage\notification-icon.png`를 만들고, MSIX는 레지스트리를 쓰지 않음 |
| 업데이트 확인 | 직접 누르거나 자동 확인을 켠 경우 GitHub 공개 릴리즈 목록 조회(자동은 24시간에 한 번) | 앱 버전만 `User-Agent`로 전송하며 쿠키·사용량은 보내지 않음. 프리릴리즈가 아니고 버전에 접미사가 없는 `windows-v<major.minor.patch>` 릴리즈만 안내하며, 다운로드·설치는 하지 않고 릴리즈 페이지만 엶 |

사용량 기록과 Claude Code·Codex JSONL 스캔은 **기본적으로 꺼져 있으며 동일한 사용자의 선택으로만 켜집니다**. 로컬 추이 파일은 일반 JSON이고, JSONL은 Claude Code와 Codex가 이미 만든 로컬 로그의 입력 소스입니다. 둘은 같은 파일이 아닙니다. 비용은 이 PC의 로그를 Standard API 단가로 환산한 참고 금액이며 구독 요금이나 실제 청구액이 아닙니다. 다른 기기와 클라우드 세션, Gemini는 포함하지 않습니다.

Windows 앱은 이 기록으로 최근 추이와 펫 상태를 계산하며, macOS 앱과 같은 별도 사용량 기록 창에서 1시간·24시간·7일·14일 범위와 Claude·Codex·Gemini 필터, 오늘 비용 추정을 제공합니다.

Claude 로그인은 매번 `%TEMP%\ClaudeUsage\WebView2\login-*` 아래에 독립 프로필을 만들며 비밀번호 자동 저장과 자동 완성을 끕니다. 세션 쿠키를 DPAPI 파일로 옮긴 뒤 로그인 프로필과 브라우징 데이터를 삭제하려고 시도합니다. 로그아웃하거나 `claude.ai`가 저장된 세션을 거부하면 `claude-session.dat`을 지웁니다. DPAPI 파일은 같은 Windows 사용자 컨텍스트에서만 복호화할 수 있습니다.

Gemini 연결에 쓰는 앱 로그인 창은 `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini` 프로필을 사용합니다. 이 창을 통한 자동 재연결을 허용하지 않았다면 연결을 마치거나 **Gemini 연결** 창을 닫을 때 프로필을 삭제하고, 남은 데이터가 있으면 다음에 앱을 시작할 때 다시 지웁니다. 자동 재연결을 허용하면 Google 로그인이 이 프로필에 남으며, 자동 재연결을 끄면 삭제합니다. **연결 해제**는 저장된 Gemini 세션과 연결 기록, 프로필을 모두 삭제합니다.

앱 자체 분석/광고 SDK는 없으며 사용량 샘플을 별도 ClaudeUsage 서버로 업로드하지 않습니다. 공급자 조회에는 당연히 해당 공급자의 서버와 통신합니다.

### 비공식 Claude·Gemini endpoint 주의

Claude 클라우드 한도는 Anthropic이 공개 문서화하지 않은 `claude.ai/api/organizations`와 `claude.ai/api/organizations/.../usage`에 의존합니다. Gemini 한도는 `gemini.google.com` 웹 화면이 사용하는 요청으로 조회하며 Google이 공식 지원하는 외부 API가 아닙니다. Anthropic이나 Google이 이를 변경·차단하거나 정책을 바꾸면 Claude 또는 Gemini 조회가 예고 없이 중단될 수 있습니다. Codex 공급자는 이 경로와 분리되어 있으므로 Claude나 Gemini 오류가 Codex 인증이나 마지막 정상 스냅샷을 지우지 않습니다. 배포·사용 전 [사용량 기록 및 정책 문서](../docs/USAGE_HISTORY_AND_POLICY.md)와 각 공급자의 최신 약관을 확인하세요.

## 소스에서 빌드

개발에는 Windows 11 x64, PowerShell 7(`pwsh`), 저장소의 `global.json`에 고정된 .NET 10 SDK가 필요합니다. 저장소 루트에서 실행합니다.

```powershell
dotnet restore windows/ClaudeUsage.Windows.sln --runtime win-x64 --configfile windows/NuGet.Config
dotnet test windows/ClaudeUsage.Windows.sln -c Release --no-restore
dotnet run --project windows/src/ClaudeUsage.Windows/ClaudeUsage.Windows.csproj
```

Codex 연결만 점검하려면 원문 RPC 응답이나 토큰을 출력하지 않는 진단 도구를 사용할 수 있습니다.

```powershell
dotnet run --project windows/tools/ClaudeUsage.Probe/ClaudeUsage.Probe.csproj
```

## ZIP·SBOM·MSIX 만들기

전체 restore·test·publish·zip·checksum 과정을 실행합니다.

```powershell
pwsh -File windows/scripts/package.ps1 -Runtime win-x64
```

이미 restore와 test를 통과했다면 다음처럼 중복 실행을 건너뛸 수 있습니다.

```powershell
pwsh -File windows/scripts/package.ps1 -Runtime win-x64 -SkipRestore -SkipTests
```

기본 결과는 `windows/artifacts/` 아래의 self-contained ZIP, SPDX 2.3 SBOM, 제3자 라이선스 고지, 산출물별 `.sha256`, `SHA256SUMS.txt`입니다. Windows SDK가 있으면 `-IncludeMsix -RequireMsix`로 MSIX를 만들 수 있고, 안정적인 App Installer URL과 버전별 MSIX URL을 함께 주면 2021 스키마의 `.appinstaller`도 생성합니다. 두 URL 경로의 파일 이름은 생성되는 App Installer·MSIX 파일 이름과 정확히 같아야 합니다. 업데이트 빌드에 `-PreviousPublicPackageVersion <네 부분 버전>`을 주면 같거나 낮은 버전을 거부하고, 생략하면 이 검사를 건너뛰었다고 표시합니다. 서명 검증은 ZIP에 든 모든 `.exe`·`.dll`과 MSIX를 SignTool로 확인합니다. 실제 배포 ID·코드 서명·업데이트 호스팅 방법은 [패키징 및 서명 정책](packaging/README.md)을 따릅니다.

### ZIP 창 이동 스모크

잠금 해제된 대화형 Windows 데스크톱의 **일반 사용자(관리자 아님)** PowerShell에서 먼저 정적 안전 검사를 실행한 뒤, 배포할 정확한 ZIP을 검사합니다. 실행 중 Settings, History, Widget 창과 마우스 포인터가 잠시 움직입니다. 스크립트는 테스트 전 포인터와 전경 창을 복원하고, 실제 사용자 설정의 해시·수정 시각이 바뀌지 않았는지와 테스트 프로세스·임시 디렉터리가 남지 않았는지를 확인합니다. 패키지를 설치하거나 인증서·레지스트리를 변경하지 않습니다.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File windows/scripts/test-portable-movement-smoke-static.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File windows/scripts/test-portable-movement-smoke.ps1 `
  -ZipPath windows/artifacts/ClaudeUsage-Windows-<version>-win-x64.zip
```

개발 중 압축을 푼 빌드는 두 번째 명령에서 `-ZipPath` 대신 `-ExecutablePath .\portable\ClaudeUsage.Windows.exe`로 검사할 수 있습니다. 릴리스 승인은 반드시 최종 ZIP 형식을 사용합니다.

GitHub Actions의 `Windows` workflow는 고정 .NET SDK와 해시로 고정한 Microsoft SDK BuildTools를 사용해 테스트, 구조 검증용 미서명 MSIX/App Installer, SBOM·라이선스·체크섬, 결정적 ZIP 재빌드를 검사합니다. 공개 배포는 태그 push로 자동 게시되지 않습니다. 별도의 `Windows signed release candidate` workflow가 기존 `windows-v<semver>` 태그, 보호된 영구 패키지 ID, PFX 해시·비밀번호, 인증서 subject 일치, RFC 3161 타임스탬프, SignTool 검증을 모두 요구합니다. 공개 게시는 기본값이 꺼진 명시적 선택이며, 저장소의 [공개 MSIX 버전 원장](packaging/public-msix-version-ledger.json)과 버전이 맞아야 하고 별도 승인을 거칩니다. 서명된 산출물과 그 GitHub 릴리스는 서명 전용 릴리스 노트를 사용합니다. 이 workflow가 만드는 Windows 릴리스는 GitHub의 "Latest"로 지정되지 않으며, 버전에 프리릴리스 접미사가 있는 태그는 프리릴리스로 표시됩니다. 게시 전에 [클린 머신 점검 목록](packaging/CLEAN_MACHINE_SMOKE.md)을 따르세요.

## 제한 사항

- 실제 계정 로그인, 실제 Windows 알림, Windows 대비 테마, 배율이 서로 다른 모니터, Windows 10, MSIX 설치, 서명된 릴리스는 아직 시험하지 않았습니다.
- MSIX/App Installer 파이프라인은 준비됐지만 영구 배포 ID·신뢰할 수 있는 인증서·HTTPS 업데이트 위치·[클린 머신 검증](packaging/CLEAN_MACHINE_SMOKE.md)이 끝나기 전에는 공개 설치 프로그램으로 간주하지 않습니다. `win-arm64` 패키지도 아직 없습니다.
- 공급자별 한도와 일별 토큰 버킷은 서버 반영 시점에 따라 현재 작업과 차이가 날 수 있습니다.
- Claude 세션 만료 시 다시 로그인해야 하고, Gemini도 자동 재연결을 허용하지 않았거나 자동 재연결에 실패하면 다시 연결해야 합니다. 비공식 endpoint 변경은 앱 업데이트가 필요할 수 있습니다.
- 서비스별 한 번에 한 계정만 지원합니다.

---

<a id="english"></a>

## English

ClaudeUsage for Windows shows Claude, Codex, and Gemini usage on Windows 11 x64 in a notification-area flyout and floating WPF widgets. The current version is 1.8.2 with the same features as macOS 1.8.2. The ZIP is **unsigned**.

### Current scope

- Claude, Codex, and Gemini refresh every 60 seconds on their own; an error in one leaves the other services and the last good values in place
- A choice of visible services. Claude and Codex are shown and Gemini is hidden by default, and a hidden service is not queried
- Five-hour, weekly, and server-provided model limits, reset times, Codex reset credits, today's tokens, and details per service
- Claude's weekly breakdown into Code, chats, Cowork, and other, which can stay expanded in the widgets
- Stacked, horizontal, paged (arrows), and separate widgets; each widget window remembers its position and monitor
- Always on top, Start with Windows, dark/light/system appearance, and the Daangn, Toss, Hybrid, Donut, Halo Bar, and Aura themes
- Korean/English UI and ten companions: Mimo, Lumi, Kumo, Dot, Navi, Bori, Muru, Tori, Pico, and Codex Pet, which shows the pet selected in Codex on this PC
- Alerts at 70% and 90% usage, for resets, and for an expired sign-in or failed queries, plus automatic checks for new versions; all off by default
- Only if you turn it on: local usage history every five minutes, up to 14 days or 4,200 samples, and an API cost estimate for today's tokens

It differs from the macOS app in these points:

- One number icon per visible service in the notification area instead of a menu bar label.
- Sessions of Chrome, Edge, and Brave cannot be read (Windows App-Bound Encryption), and the app does not try to. Sign in through the app's own window, take over a Firefox session after consent, or enter the session by hand.
- Windows fonts and Windows notifications. When the icon of the Claude or Codex desktop app cannot be found, a bundled service icon is shown.
- Start with Windows uses the current-user Run key for the ZIP and a Startup Task for MSIX.

### Install — Windows 11 x64

- The release target is Windows 11 x64 only. There is no `win-arm64` release. The repository can build an MSIX/App Installer channel, but no public installer is release-ready until the permanent identity and trusted signing certificate pass the clean-machine gate.
- The self-contained ZIP includes the .NET runtime. The app's own Claude and Gemini sign-in windows still require the [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), normally present on Windows 11. Taking over a Firefox session or entering a session by hand works without it.
- Codex usage requires an installed and signed-in official Codex app/CLI with `codex app-server`; run `codex login` if needed.
- Refreshing needs network access to `claude.ai`, the OpenAI service through Codex, and `gemini.google.com`; update checks use `api.github.com`.

When a `windows-v<version>` release exists, download both `ClaudeUsage-Windows-<version>-win-x64.zip` and `.zip.sha256` from [GitHub Releases](https://github.com/jaewoo4200/ClaudeUsage/releases). For version 1.8.2 the release is named `windows-v1.8.2` and the ZIP `ClaudeUsage-Windows-1.8.2-win-x64.zip`. Compare the two values below, extract the **entire** ZIP, and then run `ClaudeUsage.Windows.exe`.

```powershell
Get-FileHash .\ClaudeUsage-Windows-*-win-x64.zip -Algorithm SHA256
Get-Content .\ClaudeUsage-Windows-*-win-x64.zip.sha256
```

Do not launch the executable from inside the archive. SmartScreen may warn because the ZIP is unsigned; only proceed after verifying the source, tag, and checksum. A signed installer or MSIX is not offered yet.

The Codex GUI does not have to stay open: ClaudeUsage starts the local `codex app-server` of the installed executable when it refreshes. For Claude, choose **Sign in** in the flyout or **Sign in to Claude** in the notification-area menu and sign in to `claude.ai` in the app's isolated WebView2 window. Its **Browser connection** sheet can instead take over a Firefox profile's session after consent or accept a `sessionKey` value under **Advanced: enter session manually**.

Turn Gemini on under **Settings → Services** and open the connection window with the link icon button (**Connect Gemini**) in the Gemini row under **Settings → Account**. There, sign in to Google in the app's own window, take over a Firefox profile's session after consent, or enter the Cookie header of a Gemini request and the Google account index. If Google refuses the sign-in in the app's window, use one of the other two. Automatic reconnection rereads the session of the same browser profile and account when the saved one expires; it is a separate, optional consent that you can turn off at any time.

The three services are independent, so Codex-only use does not require a Claude session.

### Data sources and privacy

| Feature | Source/behavior | Local storage or access |
|---|---|---|
| Codex limits and tokens | Installed Codex `account/rateLimits/read` and `account/usage/read` | Does not read `%USERPROFILE%\.codex\auth.json` or copy its token |
| Claude limits | Your authenticated `claude.ai` session from an isolated WebView2 sign-in, an approved Firefox profile, or manual entry | Claude session cookie header encrypted for the current user with DPAPI at `%LOCALAPPDATA%\ClaudeUsage\claude-session.dat` |
| Gemini Apps limits | Five-hour and weekly limits from `gemini.google.com` with your Google session from the app's sign-in window, an approved Firefox profile, or manual entry | Session: encrypted for the current user with DPAPI at `%LOCALAPPDATA%\ClaudeUsage\gemini-session.dat`. Reconnection consent and the latest attempt and failure: `%LOCALAPPDATA%\ClaudeUsage\gemini-connection.json`, no cookies. Browser profile of the sign-in window: `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini`, kept only while automatic reconnection through that window is allowed |
| Firefox session import | Reads the `claude.ai` or Google sign-in cookies of the selected profile, only for a connection you approved or for Gemini's automatic reconnection | Read from a temporary copy under `%LOCALAPPDATA%\ClaudeUsage\tmp\firefox-*` that is deleted afterwards. Chrome, Edge, and Brave sessions are not read |
| Settings | Widget, theme, language, executable path | `%LOCALAPPDATA%\ClaudeUsage\settings.json`; no auth cookie |
| Optional history | Percentages of all three services, model IDs/names, today's tokens, timestamps every five minutes | `%LOCALAPPDATA%\ClaudeUsage\usage-history.json`; up to 14 days or 4,200 samples |
| Optional Claude Code aggregation | Today's tokens and estimated API cost from timestamps, model names, request/message IDs, and numeric usage fields in today's `%USERPROFILE%\.claude\projects\**\*.jsonl`, or `projects` under `CLAUDE_CONFIG_DIR` if set | Read-only aggregation; prompts, responses, filenames, and project names are not copied into history |
| Optional Codex cost estimate | Estimated API cost from timestamps, model names, request/turn IDs, and numeric usage fields in today's `*.jsonl` under `sessions` and `archived_sessions` of `%USERPROFILE%\.codex`, or of `CODEX_HOME` if set | Read-only; neither log content nor cost is copied into history |
| Codex Pet | Settings and image of the pet selected in Codex, from `%USERPROFILE%\.codex` or `CODEX_HOME` and the installed Codex desktop app | Read-only; no copy is stored |
| Optional auto-start | ZIP: current-user Run key; MSIX: identity-based Startup Task | ZIP: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`; MSIX: Windows Startup Apps |
| Optional notifications | Limit, reset, and connection alerts shown as Windows notifications, only when switched on | Duplicate protection: `%LOCALAPPDATA%\ClaudeUsage\notification-state.json` (limit IDs, percentages, times, and failure counts). The ZIP build creates `HKCU\Software\Classes\AppUserModelId\ClaudeUsage.Windows` and `%LOCALAPPDATA%\ClaudeUsage\notification-icon.png` when it first sends a notification or requests permission; MSIX writes no registry key |
| Update check | Reads the public GitHub release list when you press the button, or once every 24 hours if automatic checks are on | Sends only the app version as `User-Agent`, no cookies or usage. Offers only `windows-v<major.minor.patch>` releases that are not prereleases and have no version suffix. It never downloads or installs; it only opens the release page |

History and Claude Code/Codex JSONL scanning are **off by default and share the same explicit opt-in**. The app's history is a regular JSON file; JSONL refers only to the pre-existing Claude Code and Codex logs used as an input source. The cost is a reference amount that applies Standard API rates to the logs on this PC, not your subscription price or bill; it excludes other devices, cloud sessions, and Gemini.

The Windows app uses these samples for recent trends and companion state, and includes the macOS-style standalone usage-history dashboard with 1-hour, 24-hour, 7-day, and 14-day ranges, Claude, Codex, and Gemini filters, and today's cost estimate.

Each Claude sign-in creates a temporary profile under `%TEMP%\ClaudeUsage\WebView2\login-*`, disables password saving/autofill, and attempts to delete the profile and browsing data when the window closes. The captured session cookie is stored only in the DPAPI `CurrentUser` file, not in `settings.json`. That file is removed when you log out or when `claude.ai` refuses the saved session.

Gemini's sign-in window uses the profile `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini`. Unless you allow automatic reconnection through that window, the profile is deleted after connecting or when the **Connect Gemini** window closes, and the next app start removes any leftovers. If you allow it, the Google sign-in stays in this profile until you turn automatic reconnection off. **Disconnect** removes the saved Gemini session, the connection record, and the profile.

No ClaudeUsage analytics or advertising SDK uploads usage samples to a separate project server. Usage queries themselves go to the servers of each provider.

Claude quota retrieval depends on Anthropic's undocumented `claude.ai/api/organizations` and `claude.ai/api/organizations/.../usage` endpoints. Gemini limits come from the request that the `gemini.google.com` web page uses, which is not a supported public API. Either may change or be restricted without notice. Codex is isolated from both paths, so a Claude or Gemini error does not remove its authentication or last good snapshot. Review [usage-history and policy notes](../docs/USAGE_HISTORY_AND_POLICY.md) and the providers' current terms before distribution or use.

### Build, test, and package

Install PowerShell 7 (`pwsh`) and the .NET 10 SDK pinned by the repository's `global.json`, then run from the repository root:

```powershell
dotnet restore windows/ClaudeUsage.Windows.sln --runtime win-x64 --configfile windows/NuGet.Config
dotnet test windows/ClaudeUsage.Windows.sln -c Release --no-restore
dotnet run --project windows/src/ClaudeUsage.Windows/ClaudeUsage.Windows.csproj
pwsh -File windows/scripts/package.ps1 -Runtime win-x64
```

The last command restores, tests, publishes, and packages. Add `-SkipRestore -SkipTests` if restore and tests have already passed.

The packaging script always writes a self-contained ZIP, SPDX 2.3 SBOM, generated third-party notices, per-artifact `.sha256` files, and `SHA256SUMS.txt` to `windows/artifacts/`. With the Windows SDK installed, `-IncludeMsix -RequireMsix` also creates an MSIX; supplying both HTTPS update URIs creates a 2021-schema `.appinstaller`. Update builds accept `-PreviousPublicPackageVersion <four-part-version>` and reject equality or downgrades; omission is reported as an explicit skip. URI path basenames must exactly match the generated App Installer and MSIX asset names. Signed validation checks every deployed ZIP `.exe`/`.dll` plus the MSIX with SignTool. See [the packaging/signing policy](packaging/README.md). The optional redaction-safe Codex probe is:

```powershell
dotnet run --project windows/tools/ClaudeUsage.Probe/ClaudeUsage.Probe.csproj
```

Run the portable movement smoke from an unlocked, interactive Windows desktop in a **standard-user (non-administrator)** PowerShell session. It briefly moves the pointer and the Settings, History, and Widget windows through real pointer drags, then restores the original pointer/foreground window and verifies unchanged user settings plus zero test-process/temp-directory residue. It does not install a package or mutate certificates or the registry.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File windows/scripts/test-portable-movement-smoke-static.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File windows/scripts/test-portable-movement-smoke.ps1 `
  -ZipPath windows/artifacts/ClaudeUsage-Windows-<version>-win-x64.zip
```

For an unpacked development build, replace `-ZipPath ...` with `-ExecutablePath .\portable\ClaudeUsage.Windows.exe`. Release approval requires the exact final ZIP form.

The regular `Windows` GitHub Actions workflow tests and produces unsigned structural verification artifacts on `windows-latest`; it also checks deterministic ZIP reproduction. Public releases are **not** published automatically on tag push. The protected release-candidate workflow requires an existing `windows-v<semver>` tag, permanent package identity, trusted certificate secrets, exact publisher matching, RFC 3161 timestamping, and SignTool verification. Publication is a separate choice that is off by default; it also requires a version that fits the checked-in [public MSIX version ledger](packaging/public-msix-version-ledger.json) and an explicit approval. Signed artifacts and their GitHub release use dedicated signed-release notes; Windows releases created by this workflow never become GitHub's "Latest" release, and prerelease SemVer tags are classified as prereleases. Follow the [clean-machine smoke checklist](packaging/CLEAN_MACHINE_SMOKE.md) before publication.

Known limits include the still-unfulfilled production certificate/identity and clean-machine gates, no ARM64 package, one account per provider, possible server-bucket lag, and the risk of Claude's or Gemini's unofficial endpoints changing, which can require an app update. An expired Claude session needs a new sign-in, and Gemini has to be connected again when automatic reconnection is off or fails. Real sign-ins, real Windows notifications, a real contrast theme, monitors with different scaling, Windows 10, MSIX installation, and a signed release have not been tested yet.
