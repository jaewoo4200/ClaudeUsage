# ClaudeUsage for Windows 1.8.2 — unsigned ZIP

## 한국어

Windows 11 x64용 **미서명 self-contained ZIP**입니다. 버전 1.8.2이며 macOS 1.8.2와 기능이 같습니다. ZIP 전체를 폴더에 압축 해제한 뒤 `ClaudeUsage.Windows.exe`를 실행하세요. 압축 파일 안에서 exe를 직접 실행하거나 exe 하나만 복사하면 안 됩니다.

### 포함 기능

- Claude와 Codex의 5시간·주간·동적 모델별 한도, Gemini 웹·앱의 5시간·주간 한도, 리셋 시간, Codex 리셋 크레딧, 오늘 토큰과 서비스별 상세
- 서비스별 표시 여부 선택(Gemini는 기본 숨김)과 Claude 주간 사용 내역
- 표시 중인 서비스마다 하나씩 표시되는 알림 영역 숫자 아이콘과 플라이아웃, 세로·가로·전환·분리 떠다니는 위젯
- 당근/토스/하이브리드/도넛/헤일로 바/오라 테마, 시스템/라이트/다크 모드, 한국어/영어
- 이 PC의 Codex에서 선택한 펫을 보여 주는 Codex Pet을 포함한 10종 펫
- 기본은 꺼져 있는 사용량·초기화·연결 알림과 새 버전 자동 확인
- 사용자가 켠 경우에만 저장되는 5분 간격·최대 14일/4,200개 로컬 기록
- Claude Code·Codex 로컬 JSONL의 시각·모델명·요청/메시지/턴 ID·숫자형 usage 필드만 사용하는 선택형 집계와 오늘 API 비용 추정

### 요구사항과 연결

- Windows 11 x64. `win-arm64` 패키지는 아직 없습니다.
- Codex: `codex app-server`를 지원하는 공식 앱/CLI 설치와 로그인. 필요하면 `codex login`을 실행합니다.
- Claude: 앱 안의 대화형 `claude.ai` 로그인, 동의한 Firefox 프로필의 세션 가져오기, 세션 직접 입력 중 하나.
- Gemini: **설정 → 표시할 서비스**에서 켠 뒤 **설정 → 계정 → Gemini 연결**에서 앱 로그인 창, 동의한 Firefox 프로필, 직접 입력 중 하나로 연결. 자동 재연결은 별도 선택 동의입니다.
- 앱의 Claude·Gemini 로그인 창에는 Microsoft Edge WebView2 Evergreen Runtime이 필요합니다. Chrome, Edge, Brave의 세션은 Windows App-Bound Encryption 때문에 읽을 수 없으며 앱도 읽으려고 시도하지 않습니다.
- 공급자 사용량을 새로고치고 업데이트를 확인할 네트워크 연결.

### 개인정보와 보안

- Codex 인증은 설치된 Codex가 소유합니다. ClaudeUsage는 `%USERPROFILE%\.codex\auth.json`을 읽거나 토큰을 저장하지 않습니다.
- Claude 로그인은 세션별 격리 WebView2 프로필을 사용합니다. Claude 세션 쿠키 헤더는 현재 Windows 사용자만 복호화할 수 있도록 DPAPI로 암호화해 `%LOCALAPPDATA%\ClaudeUsage\claude-session.dat`에 저장합니다.
- Gemini 연결에 쓰는 Google 세션은 같은 방식으로 `%LOCALAPPDATA%\ClaudeUsage\gemini-session.dat`에 저장합니다. 자동 재연결 동의와 최근 시도·실패 기록은 쿠키 없이 `%LOCALAPPDATA%\ClaudeUsage\gemini-connection.json`에 저장합니다. 앱 로그인 창의 브라우저 프로필 `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini`는 이 창을 통한 자동 재연결을 허용한 동안에만 유지합니다.
- Firefox 세션은 사용자가 동의한 연결과 Gemini 자동 재연결에서만 읽습니다. `%LOCALAPPDATA%\ClaudeUsage\tmp`의 임시 사본에서 읽은 뒤 사본을 삭제합니다.
- 설정은 `%LOCALAPPDATA%\ClaudeUsage\settings.json`, 선택형 기록은 `%LOCALAPPDATA%\ClaudeUsage\usage-history.json`, 알림 중복 방지 상태는 `%LOCALAPPDATA%\ClaudeUsage\notification-state.json`에 저장됩니다. 인증 쿠키는 이 파일들에 넣지 않습니다.
- 기록과 로컬 로그 스캔은 기본적으로 꺼져 있으며 하나의 설정으로 함께 켜집니다. 스캔 대상은 Claude Code의 `%USERPROFILE%\.claude\projects`와 Codex의 `%USERPROFILE%\.codex\sessions`·`archived_sessions` 아래 `*.jsonl`이며, `CLAUDE_CONFIG_DIR`이나 `CODEX_HOME`을 설정했다면 그 위치를 사용합니다. 프롬프트, 응답, 파일명, 프로젝트명은 기록하지 않습니다.
- 공급자 오류는 분리됩니다. Claude나 Gemini 로그인/endpoint 오류가 마지막 정상 Codex 스냅샷을 지우지 않으며 그 반대도 같습니다.

### 제한 사항

- Claude 한도는 Anthropic이 문서화하지 않은 `claude.ai/api/organizations/.../usage`에, Gemini 한도는 Google이 공식 지원하지 않는 `gemini.google.com` 웹 요청에 의존하므로 예고 없이 변경·차단될 수 있습니다.
- 비용은 이 PC의 로그를 Standard API 단가로 환산한 참고 금액이며 실제 청구액이 아닙니다. 다른 기기와 클라우드 세션, Gemini는 포함하지 않습니다.
- 이 ZIP은 코드 서명되지 않아 SmartScreen이 경고할 수 있습니다. 저장소에는 MSIX/App Installer, SPDX SBOM, SHA-256, 라이선스 고지, 클린 머신 검증 도구가 있지만, 영구 배포 ID와 신뢰할 수 있는 서명 인증서가 검증을 통과하기 전까지 서명된 설치 프로그램/MSIX는 제공하지 않습니다.
- `win-arm64`와 공급자별 다중 계정은 지원하지 않습니다. App Installer 자동 업데이트는 서명되고 HTTPS로 호스팅된 프로덕션 채널에서만 사용할 수 있습니다. 앱의 업데이트 확인은 프리릴리즈가 아니고 버전에 접미사가 없는 릴리즈만 안내하며 자동으로 설치하지 않습니다.
- 실제 계정 로그인, 실제 Windows 알림, Windows 대비 테마, 배율이 서로 다른 모니터, Windows 10, MSIX 설치, 서명된 릴리스는 아직 시험하지 않았습니다.
- Windows 자동 시작은 포터블 ZIP에서 현재 사용자 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`을 사용하고, MSIX에서는 업데이트 후에도 유지되는 패키지 ID 기반 Startup Task를 사용합니다. ZIP 폴더 삭제나 MSIX 제거만으로 로컬 설정·기록이나 공급자 데이터가 삭제되지는 않습니다.

### 다운로드 검증

```powershell
Get-FileHash .\ClaudeUsage-Windows-*-win-x64.zip -Algorithm SHA256
Get-Content .\ClaudeUsage-Windows-*-win-x64.zip.sha256
```

압축 해제 전에 두 16진수 값이 일치하는지 확인하세요.

---

## English

This is the **unsigned, self-contained ZIP for Windows 11 x64**, version 1.8.2 with the same features as macOS 1.8.2. Extract the entire ZIP before running `ClaudeUsage.Windows.exe`; do not launch it from inside the archive or copy only the executable.

### Included

- Claude and Codex five-hour, weekly, and dynamic model limits; Gemini Apps five-hour and weekly limits; reset times; Codex reset credits; and today's tokens with details per service.
- A choice of visible services (Gemini is hidden by default) and Claude's weekly breakdown.
- One number icon per visible service in the notification area, a flyout, and stacked, horizontal, paged, and separate floating widgets.
- Daangn, Toss, Hybrid, Donut, Halo Bar, and Aura themes; system/light/dark appearance; Korean and English.
- Ten companions, including Codex Pet, which shows the pet selected in Codex on this PC.
- Usage, reset, and connection notifications and a daily update check, all off by default.
- Opt-in local history sampled every five minutes, bounded to 14 days/4,200 entries.
- Opt-in aggregation and API cost estimate for today from timestamps, model names, request/message/turn IDs, and numeric usage fields in local Claude Code and Codex JSONL files.

### Requirements and sign-in

- Windows 11 x64. No `win-arm64` package is published yet.
- Codex: an installed and signed-in official app/CLI with `codex app-server`; run `codex login` if needed.
- Claude: interactive `claude.ai` sign-in inside the app, a Firefox session taken over after consent, or a session entered by hand.
- Gemini: turn it on under **Settings → Services**, then connect under **Settings → Account → Connect Gemini** through the app's sign-in window, a Firefox session taken over after consent, or manual entry. Automatic reconnection is a separate, optional consent.
- The app's Claude and Gemini sign-in windows need Microsoft Edge WebView2 Evergreen Runtime. Sessions of Chrome, Edge, and Brave cannot be read (Windows App-Bound Encryption), and the app does not try to.
- Network access to provider endpoints while refreshing, and to GitHub for update checks.

### Privacy and security

- Codex owns its authentication. ClaudeUsage does not read `%USERPROFILE%\.codex\auth.json` or store its token.
- Claude sign-in uses a per-session isolated WebView2 profile. The Claude session cookie header is encrypted with Windows DPAPI for the current user at `%LOCALAPPDATA%\ClaudeUsage\claude-session.dat`.
- The Google session for Gemini is encrypted the same way at `%LOCALAPPDATA%\ClaudeUsage\gemini-session.dat`. Reconnection consent and the latest attempt and failure are kept without cookies in `%LOCALAPPDATA%\ClaudeUsage\gemini-connection.json`. The sign-in window's browser profile `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini` is kept only while automatic reconnection through that window is allowed.
- A Firefox session is read only for a connection you approved or for Gemini's automatic reconnection, from a temporary copy under `%LOCALAPPDATA%\ClaudeUsage\tmp` that is deleted afterwards.
- Settings live at `%LOCALAPPDATA%\ClaudeUsage\settings.json`; opt-in history lives at `%LOCALAPPDATA%\ClaudeUsage\usage-history.json`; duplicate protection for notifications lives at `%LOCALAPPDATA%\ClaudeUsage\notification-state.json`. Auth cookies are not written into any of these files.
- History and local log scanning are off by default and share one setting. The scan reads `*.jsonl` under Claude Code's `%USERPROFILE%\.claude\projects` and Codex's `%USERPROFILE%\.codex\sessions` and `archived_sessions`, or under `CLAUDE_CONFIG_DIR` and `CODEX_HOME` if set. Prompts, responses, filenames, and project names are not retained.
- Provider failures are isolated: a Claude or Gemini sign-in/endpoint failure does not erase the last good Codex snapshot, and vice versa.

### Limitations

- Claude quota retrieval uses Anthropic's undocumented `claude.ai/api/organizations/.../usage` endpoint, and Gemini limits come from a `gemini.google.com` web request that is not a supported public API. Anthropic or Google may change or restrict them without notice.
- The cost is a reference amount that applies Standard API rates to the logs on this PC, not your bill. It excludes other devices, cloud sessions, and Gemini.
- This ZIP is unsigned, so SmartScreen can warn. The repository has gated MSIX/App Installer, SPDX SBOM, SHA-256, license-notice, and clean-machine smoke tooling, but no signed installer or MSIX is offered until the permanent identity and trusted signing certificate pass that gate.
- There is no `win-arm64` package or multiple-account support per provider. App Installer auto-update is available only for a signed, HTTPS-hosted production channel. The in-app update check offers only releases that are not prereleases and have no version suffix, and it never installs them.
- Real sign-ins, real Windows notifications, a real contrast theme, monitors with different scaling, Windows 10, MSIX installation, and a signed release have not been tested yet.
- Optional auto-start uses the current-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` key for the portable ZIP and an update-safe, identity-based Startup Task for MSIX. Removing the ZIP folder or uninstalling MSIX does not delete local settings/history or provider-owned data.

### Verify the download

```powershell
Get-FileHash .\ClaudeUsage-Windows-*-win-x64.zip -Algorithm SHA256
Get-Content .\ClaudeUsage-Windows-*-win-x64.zip.sha256
```

The hexadecimal values must match before extraction.
