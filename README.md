<div align="right">
  <b>🇰🇷 한국어</b> · <a href="README.en.md">🇺🇸 English</a>
</div>

# ClaudeUsage

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/app-icon-dark.png">
    <img src="docs/screenshots/app-icon-light.png" width="120" alt="App Icon">
  </picture>
</p>

<p align="center">
  <b>Claude·Codex·Gemini 사용량을 한눈에 — macOS 메뉴바 + 떠다니는 위젯</b>
</p>

<p align="center">
  <img alt="macOS" src="https://img.shields.io/badge/macOS-13.0%2B-blue">
  <img alt="SwiftUI" src="https://img.shields.io/badge/SwiftUI-Native-orange">
  <img alt="Universal" src="https://img.shields.io/badge/Universal-Intel%20%2B%20Apple%20Silicon-brightgreen">
  <img alt="Size" src="https://img.shields.io/badge/dmg-6.5MB-blueviolet">
</p>

<p align="center">
  <b>👉 <a href="https://jaewoo4200.github.io/ClaudeUsage/">공식 사이트</a> · <a href="https://github.com/jaewoo4200/ClaudeUsage/releases/download/v1.8.3/ClaudeUsage-1.8.3.dmg">v1.8.3 다운로드</a> · <a href="#-처음-실행할-때-읽어주세요">처음 실행 가이드</a></b>
</p>

---

## ✨ Claude Usage란?

Claude.ai, ChatGPT/Codex, Gemini 웹·앱 구독 사용량을 **메뉴바와 떠다니는 위젯**으로 확인하는 macOS 앱입니다. 각 서버가 제공하는 5시간·주간·모델별 한도를 함께 표시하며, Ultra처럼 5시간 한도가 없는 계정은 실제로 존재하는 한도만 보여줍니다.

- 🤖 **Claude + Codex + Gemini**: 켠 서비스의 계정 상태를 독립적으로 조회하고 한 화면에 표시. Gemini는 선택 연결
- 👁️ **표시할 서비스**: 하나만 쓴다면 다른 쪽을 끄세요. 끈 서비스는 메뉴바·드롭다운·위젯에서 빠지고 조회도 하지 않습니다
- 🎨 **6가지 테마**: 기존 당근 / 토스 / 하이브리드 유지 + 도넛 / 헤일로 바 / 오라 추가. 이전 테마 선택값도 유지합니다.
- 🪟 **4가지 위젯 배치**: 세로 / 가로 / 화살표 전환 / 서비스별 독립 위젯 중 선택, 끌어서 옮긴 위치를 기억
- **Claude 주간 사용 구성**: 7일 줄의 "구성"을 펼치면 Claude Code·채팅·Cowork 등의 비중이 게이지 색과 비율로 표시
- 🧭 **새 모델 자동 대응**: 서버가 내려주는 모델별 한도를 이름 고정 없이 표시하며 GPT-5.3-Codex-Spark는 기본 숨김·선택 표시
- 🧡 **9종 선택형 펫**: Mimo, Lumi, Kumo, Dot, Navi, Bori, Muru, Tori, Pico 중 하나를 고르고 반응 민감도와 애니메이션 조절
- 📈 **로컬 사용량 그래프**: 5분 간격 사용량을 이 Mac에만 14일 보관하고 기간·서비스별 추이를 별도 창에서 분석; 기본값은 꺼짐
- 🪶 **적응형 네이티브 애니메이션**: 편안할 때는 저주기로 움직이고 위젯을 숨기면 렌더링을 멈춰 상시 CPU 사용을 줄임
- 🌏 **다국어**: 한국어 / English — 즉시 토글
- 🔄 **전체 조회 완료 후 60초 대기** + 수동 새로고침
- 🌑 **다크 모드** 자동 대응 (시스템 설정 따라감)
- 💻 **Universal Binary** (Intel + Apple Silicon)

### Ultra 및 한도 자동 표시 (1.7.2)

- 기존 Max 20x와 새 Ultra 식별자는 **Ultra**로 표시합니다.
- 서버 응답에 없는 5시간 한도를 `0%`로 만들지 않습니다. 한도가 없어지거나 다시 생기면 다음 새로고침에 모든 테마·위젯·드롭다운에 반영됩니다.
- 메뉴바는 5시간 한도가 있으면 해당 사용률, 없으면 주간 사용률을 표시합니다. 둘 다 없으면 `—`이며, 실제 `0%`는 그대로 표시합니다.
- 주간·Fable 한도와 서버의 초기화 시각은 유지합니다. [Anthropic 공식 안내](https://support.claude.com/en/articles/17728952-what-is-the-ultra-plan)에 따라 아직 임시 5시간 한도가 있는 Ultra 계정에서는 해당 한도를 계속 표시합니다.

### 주간 사용 구성

Claude 서버가 제공하는 `seven_day_breakdown`을 **주간 사용량의 서비스별 비율**로 표시합니다. 예를 들어 주간 한도 사용률이 35%, Code 비중이 90%라면, 해당 주간 사용량 중 90%가 Claude Code에서 발생했다는 뜻입니다. Code 한도를 90% 소진했다는 의미는 아닙니다.

- 메뉴바 드롭다운: Claude 7일 줄에 마우스를 올리면 펼쳐지고, **구성** 버튼을 누르면 펼친 상태로 고정됩니다. 펼치면 7일 게이지가 Code·채팅·Cowork·기타 색으로 나뉘고 아래에 항목별 비율이 표시됩니다.
- 위젯: Claude의 7일 줄이나 주간 구성 제목에 마우스를 올리면 펼쳐집니다. 가로 위젯은 **Codex 아래**, 세로·전환·Claude 단독 위젯은 **Claude 사용량 아래**에 표시합니다. 위젯 밖으로 커서를 옮기면 접히며, 핀 버튼으로 펼침을 고정하거나 해제할 수 있습니다. 고정 여부는 재실행 후에도 유지됩니다.
- Codex 전용 위젯에는 Claude 구성이 나타나지 않습니다. 기존 3개와 새 3개 테마, 한국어·영어에서 모두 지원합니다. 기존 테마는 원래 크기와 형태를 유지하고, 새 게이지 3개는 같은 높이를 사용합니다.

이 내역은 계정의 이번 주 사용 구성으로, 이 Mac의 로컬 토큰 합계와는 별개입니다. 새로고침 때 서버가 제공하는 최신 집계를 표시하며 별도 한도·Mimo 최고 사용률에 포함하지 않습니다. 기존 버전이 잘못 저장했던 `Breakdown 0%`는 기록을 읽을 때 제외합니다. 실제 사용 내역은 로컬 추이 파일에 추가 저장하지 않습니다.

Codex는 현재 연동하는 응답에서 한도별 사용률과 계정 단위 일별 토큰을 제공하지만, Claude와 같은 서비스별 구성 비율은 제공하지 않습니다(2026-09-17 확인). Spark 등의 별도 한도 사용률은 전체 사용량에서 차지하는 비중이 아니므로 합산하거나 구성 비율로 바꾸지 않습니다. [OpenAI 공식 App Server 문서](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt)

## 📸 스크린샷

### 1.8.3: 새로고침 후 CPU 사용량 개선

메뉴바 드롭다운을 열고 사용량을 새로고침하면 조회가 끝나거나 창을 닫은 뒤에도 아이콘의 회전 작업이 계속되던 문제를 고쳤습니다. 자동·수동 조회 방식과 Mimo의 움직임은 그대로입니다. [1.8.3 변경 내역](docs/releases/v1.8.3.md)

### 1.8.2: 위젯과 메뉴바 드롭다운 CPU 사용량 개선

위젯과 드롭다운이 보이지 않을 때는 카운트다운과 애니메이션을 멈추고, 다시 열면 현재 시간에 맞춰 표시합니다. 보이는 Mimo의 움직임과 서비스 조회 주기는 그대로입니다. Claude Code와 Codex의 로컬 사용량을 집계할 때는 변경되지 않은 파일의 분석 결과를 재사용합니다. [1.8.2 변경 내역](docs/releases/v1.8.2.md)

### 1.8.1: Claude 초기화까지 남은 시간 표시 수정

Claude가 초기화 시각을 소수점 없이 보낼 때 메뉴바와 위젯에서 주간 한도와 Fable의 남은 시간이 모두 `–`로 표시되던 문제를 고쳤습니다. 서버가 시각을 제공하지 않으면 임의로 추정하지 않습니다. [1.8.1 변경 내역](docs/releases/v1.8.1.md)

### 1.8.0: Gemini, 브라우저 연결, 오늘 비용 추정

<p align="center">
  <img src="docs/assets/releases/1.8.0/widget-horizontal-daangn-ko.png" width="900" alt="Claude·Codex·Gemini 세 서비스를 함께 표시한 1.8.0 가로 위젯 데모">
</p>
<p align="center">
  <img src="docs/assets/releases/1.8.0/widget-gemini-donut-ko.png" width="240" alt="Gemini 전용 도넛 테마 위젯 데모">
  <img src="docs/assets/releases/1.8.0/cost-today-ko.png" width="400" alt="Claude Code와 Codex 로컬 기록의 오늘 API 요금 기준 추정액 데모">
</p>

> 실제 앱을 **데모 데이터**로 렌더링했습니다. 개인 계정·대화·인증정보가 아닙니다. 기존 6개 테마와 4개 배치, 설정을 유지하며, Mimo는 움직임을 유지한 채 렌더링 비용을 줄였습니다. 비용은 이 Mac의 확인 가능한 기록만 API 단가로 환산한 값이며 구독 청구액이 아닙니다. [1.8.0 변경 내역](docs/releases/v1.8.0.md)

### 1.7.2: Ultra와 실제 계정 한도에 맞춘 표시

<p align="center">
  <img src="docs/assets/releases/1.7.2/widget-horizontal-daangn-ko.png" width="720" alt="Ultra 계정의 주간 88%, Fable 64%와 Codex 사용량을 표시하는 1.7.2 가로 위젯">
</p>
<p align="center">
  <img src="docs/assets/releases/1.7.2/widget-paged-donut-ko.png" width="260" alt="5시간 자리 없이 주간·Fable만 표시하는 도넛 테마 전환 위젯">
</p>

> 실제 앱을 **데모 데이터**로 렌더링한 예시입니다. 88%·64%는 고정값이 아니며 실제 사용 시 서버에서 조회합니다. 6개 테마·4가지 배치에 동일하게 적용됩니다. 위젯 드래그 안정화, 우측 상단 `−` 숨기기 버튼, 숨긴 위젯의 렌더링 중지, 설정 아이콘 수정도 포함합니다. [전체 변경 내역](docs/releases/v1.7.2.md)

### 1.7.1: 새 앱 아이콘과 실제 초기화 알림

[@jwoo5377](https://github.com/jwoo5377)의 [PR #4](https://github.com/jaewoo4200/ClaudeUsage/pull/4)로 세 줄 헤일로 게이지 아이콘을 적용했습니다. 앱은 다크 아이콘을 사용하고 이 README의 아이콘은 화면 모드에 따라 라이트·다크로 바뀝니다. macOS 앱 아이콘의 자동 모드 전환은 아닙니다.

<p align="center">
  <img src="docs/assets/releases/1.7.1/notification-reset-ko.png" width="724" alt="macOS 알림 센터에서 받은 Codex 알림: 7일 사용량이 초기화되었습니다.">
</p>

> 사용자가 제공하고 공개를 요청한 **실제 1.7.0 알림 수신 화면**입니다. 새 로고 적용 전 캡처라 이전 주황 아이콘이 보입니다. 알림을 켜면 사용량 경고와 서버 조회로 확인한 초기화 등을 안내하며, 1.7.1에서도 같은 기능을 유지합니다.

### 1.7.0: 세 가지 게이지와 표시할 서비스

<p align="center">
  <img src="docs/assets/releases/1.7.0/themes-ko.png" width="900" alt="도넛, 헤일로 바, 오라 세 테마의 드롭다운">
</p>
<p align="center">
  <img src="docs/assets/releases/1.7.0/breakdown-ko.png" width="340" alt="7일 줄의 주간 사용 구성을 펼친 모습">
  <img src="docs/assets/releases/1.7.0/settings-services-ko.png" width="400" alt="설정의 표시할 서비스">
</p>

> 실제 앱을 데모 데이터로 렌더링한 화면입니다. 개인 계정, 대화 내용, 인증정보는 포함하지 않았습니다.

### 메뉴바 라벨

<p align="center">
  <img src="docs/screenshots/menubar.png" width="200" alt="Menu Bar">
</p>

> 메뉴바에 Claude 아이콘과 퍼센트, Codex 아이콘과 퍼센트가 함께 표시됩니다. 각 서비스는 독립적으로 갱신되며, 설정에서 한 서비스를 끄면 켠 서비스만 표시됩니다.

### 드롭다운 (새 게이지 3종)

<table>
  <tr>
    <td align="center"><b>🍩 도넛</b></td>
    <td align="center"><b>💠 헤일로 바</b></td>
    <td align="center"><b>✨ 오라</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/dropdown-donut-ko.png" width="300"></td>
    <td><img src="docs/assets/releases/1.7.0/dropdown-halo-ko.png" width="300"></td>
    <td><img src="docs/assets/releases/1.7.0/dropdown-aura-ko.png" width="300"></td>
  </tr>
</table>

> 도넛은 사용률에 따라 고리가 파랑에서 주황, 빨강으로 이어지고, 헤일로 바는 빛이 번지는 그라데이션 막대, 오라는 사용률만큼 퍼지는 빛으로 보여 줍니다. 주황과 빨강은 경고(70%)와 위험(90%)에만 씁니다.

### 떠다니는 위젯 (새 게이지 3종)

<table>
  <tr>
    <td align="center"><b>🍩 도넛</b></td>
    <td align="center"><b>💠 헤일로 바</b></td>
    <td align="center"><b>✨ 오라</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/widget-stacked-donut-ko.png" width="220"></td>
    <td><img src="docs/assets/releases/1.7.0/widget-stacked-halo-ko.png" width="220"></td>
    <td><img src="docs/assets/releases/1.7.0/widget-stacked-aura-ko.png" width="220"></td>
  </tr>
</table>

> 위젯은 아무 곳이나 끌어서 옮길 수 있고, 옮긴 위치는 다음 실행에도 유지됩니다.

### 다국어 — 한국어 / English

<table>
  <tr>
    <td align="center"><b>🇰🇷 한국어</b></td>
    <td align="center"><b>🇺🇸 English</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/dropdown-daangn-ko.png" width="300"></td>
    <td><img src="docs/assets/releases/1.7.0/dropdown-daangn-en.png" width="300"></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/widget-stacked-daangn-ko.png" width="220"></td>
    <td><img src="docs/assets/releases/1.7.0/widget-stacked-daangn-en.png" width="220"></td>
  </tr>
</table>

### 설정 창

<table>
  <tr>
    <td align="center"><b>🇰🇷 한국어</b></td>
    <td align="center"><b>🇺🇸 English</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/settings-ko.png" width="420"></td>
    <td><img src="docs/assets/releases/1.7.0/settings-en.png" width="420"></td>
  </tr>
</table>

> 테마 / 위젯 배치 / 분리할 서비스 / Spark 표시 / 펫 / 로컬 기록 / 언어 / 표시할 서비스 — 모두 실시간 토글 가능. 변경 즉시 모든 화면에 반영됩니다. 설정 창 위쪽 로고도 고른 테마에 맞춰 바뀝니다.

### 로컬 사용량 그래프

<p align="center">
  <img src="docs/assets/releases/1.7.0/history-dashboard-ko.png" width="700" alt="Claude와 Codex의 24시간 사용량 그래프">
</p>

> 메뉴바의 그래프 아이콘 또는 설정의 **사용량 그래프 열기**에서 1시간·24시간·7일·14일과 전체·Claude·Codex 범위를 전환할 수 있습니다.

### 9종 펫

<p align="center">
  <img src="docs/assets/companion-lineup.png" width="700" alt="Mimo, Lumi, Kumo, Dot, Navi, Bori, Muru, Tori, Pico 펫 라인업">
</p>

> 아홉 펫은 같은 사용량·증가 속도 신호를 공유하지만 조명, 날씨, 픽셀, 궤도, 꼬리, 새싹, 날개, 배터리처럼 서로 다른 포즈와 소품으로 상태를 표현합니다. 자세한 동작은 [펫 카탈로그](docs/COMPANION_CATALOG.md)를 참고하세요.

<p align="center">
  <img src="docs/assets/settings-mimo.png" width="420" alt="9종 펫 선택과 반응 민감도 및 애니메이션 설정">
</p>

## 🚀 설치 (사용자)

1. [ClaudeUsage-1.8.3.dmg](https://github.com/jaewoo4200/ClaudeUsage/releases/download/v1.8.3/ClaudeUsage-1.8.3.dmg) 다운로드 ([모든 릴리스](https://github.com/jaewoo4200/ClaudeUsage/releases))
2. dmg 열기 → `Applications` 폴더로 드래그
3. 처음 실행 전 ⬇️ [**처음 실행 가이드**](#-처음-실행할-때-읽어주세요)를 꼭 한 번 봐주세요!

> **Codex 사용량 표시 조건:** ChatGPT/Codex 앱 또는 호환되는 Codex 실행 파일이 설치되어 있고, 해당 Codex 세션에 로그인되어 있어야 합니다. **GUI 앱을 계속 켜 둘 필요는 없습니다.** ClaudeUsage가 조회할 때 로컬 `codex app-server` 프로세스를 직접 시작합니다.

> **Codex 앱 업데이트 호환:** 최신 ChatGPT/Codex 앱의 `Contents/Resources/codex-cli/CodexCLI.app/Contents/MacOS/codex`와 기존 `Contents/Resources/codex`를 모두 지원합니다. `/Applications`, `~/Applications`의 앱과 기존 CLI 설치 경로를 조회할 때마다 확인합니다. 앱 업데이트 후 Codex가 연결되지 않는다면 ClaudeUsage를 업데이트하세요. 로그인 정보나 사용 기록을 초기화할 필요는 없습니다. 초기화권 상세가 서버에서 `null`로 오는 경우에도 한도 조회를 유지합니다.

## 🔑 처음 실행할 때 읽어주세요

이 앱은 번들 무결성 검증용 **ad-hoc 서명**을 사용하며, **Apple Developer ID 서명과 공증은 없습니다**. macOS 보안 경고가 나타날 수 있습니다. 공식 릴리즈에서 받은 파일인지와 첨부된 SHA-256을 확인한 뒤 실행 여부를 결정하세요. 서명 검증만으로 앱의 안전성이 보장되지는 않습니다.

### 1) "확인되지 않은 개발자" 경고 우회

macOS 버전에 따라 다음 중 하나로:

#### macOS Sonoma (14) 이상 — 권장

1. `ClaudeUsage.app` 더블클릭 → **"손상되어 휴지통으로 이동" 경고 뜨면 "취소"**
2. **시스템 설정 → 개인정보 보호 및 보안** 열기
3. 아래로 스크롤 → **"ClaudeUsage이(가) 차단되었습니다"** 옆 **"그래도 열기"** 클릭
4. 다시 한번 확인 다이얼로그 → **"열기"** 클릭

#### macOS Ventura (13) — 우클릭

1. Applications 폴더에서 `ClaudeUsage.app` **우클릭(Control+클릭) → "열기"**
2. 경고 다이얼로그에서 **"열기"** 클릭 (1회만 — 이후부턴 더블클릭으로 OK)

#### 터미널 한 줄 (가장 빠름, 모든 버전 동작)

```bash
xattr -dr com.apple.quarantine /Applications/ClaudeUsage.app
```

다운로드 파일에 자동으로 붙는 quarantine flag를 제거합니다. 이후 더블클릭만으로 실행됩니다.

### 2) 로그인 + 첫 사용량 조회

- 메뉴바 **[C] 로그인** 클릭 → 앱 안에서는 **이메일로 로그인**을 사용합니다.
- **Google 연결:** 로그인 창의 **브라우저 연결**에서 Chrome/Edge/Brave/Safari와 프로필을 선택하고, **선택한 브라우저에서 로그인**을 누릅니다. 평소처럼 claude.ai에 Google로 로그인한 뒤 앱으로 돌아와 접근 동의와 **로그인 연결**을 누르면 됩니다. 개발자 도구나 쿠키 복사가 기본 절차에 필요하지 않습니다. 기존 이메일 로그인도 유지됩니다.
- 연결 버튼을 누른 경우에만 선택한 프로필에서 Claude 세션과 활성 조직 정보를 읽고, claude.ai에서 검증한 뒤 이 Mac의 Keychain에 저장합니다. 실패하면 다른 프로필을 시도하거나 기존 연결을 교체하지 않습니다. macOS의 브라우저 Safe Storage 키체인 권한 요청이 나올 수 있으며, Safari는 전체 디스크 접근이 필요할 수 있습니다. 브라우저 로그인 자체가 앱 웹뷰에 공유되는 것은 아니므로 별도 **로그인 연결**이 필요합니다. Google의 [내장 브라우저 OAuth 제한](https://developers.google.com/identity/protocols/oauth2/policies)을 우회하거나 보안 설정을 낮추지 않습니다.
- 자동 읽기가 지원되지 않는 환경은 **고급: 세션 직접 입력**에서 본인의 Claude `sessionKey`만 입력할 수 있습니다. Google 비밀번호·Google 토큰·전체 쿠키 헤더는 입력하지 마세요. 세션을 채팅이나 이슈에 공유하지 말고, 수동 복사했다면 연결 후 클립보드도 지워 주세요.
- OpenAI 사용량은 Codex 또는 Codex가 통합된 ChatGPT 앱이 설치되어 있고 ChatGPT 계정으로 로그인되어 있으면 자동 연결. GUI 앱은 꺼져 있어도 됩니다.
- 로그인 완료 → 각 서비스의 사용량을 독립적으로 표시 ✨
- 필요한 서비스만 **설정 → 표시할 서비스**에서 켜세요. 끈 서비스는 화면에서 빠지고 조회도 하지 않습니다(최소 하나는 켜야 합니다).

<a id="gemini-apps"></a>
### Gemini Apps (1.8.0)

**자동 복구 수정 (빌드 36):** 실계정에서 사용량 요청의 권한 오류와 부가 계정 요청의 인증 오류가 함께 반환되는 경우를 확인했습니다. 이전에는 이를 응답 형식 변경으로 오인해 자동 복구를 건너뛰었습니다. 이 조합을 구분하도록 수정한 뒤, 설치한 테스트 앱이 기존 동의로 브라우저 세션을 다시 읽어 조회·저장까지 자동 완료한 것을 확인했습니다. 단순 권한 오류만으로 재연결하지 않으며 정상 사용량이 있으면 그대로 사용합니다. 이번 재현 사례의 복구는 확인했지만, 여러 날·잠자기 이후의 안정성을 보장하는 것은 아닙니다. [원인과 검증 범위](docs/GEMINI_APPS.md#mixed-authentication-failure-build-36-2026-11-27).

**동의 항목 구분:** 위쪽 **이번 수동 연결**은 창을 열 때마다 받는 1회 동의이며 저장된 자동 재연결 설정이 아닙니다. 아래쪽 **자동 재연결**은 별도 저장되는 선택 동의입니다. 위쪽 체크가 비어 있어도 이미 승인된 자동 재연결을 끄지는 않습니다.

**빌드 34 재연결 보완:** 이미 동의한 동일 프로필·계정으로 다시 연결할 때 자동 재연결 동의를 유지합니다. 새 프로필·계정이나 직접 입력에는 동의를 넘기지 않습니다. 키체인 읽기 실패는 연결 삭제/로그아웃과 구분하고 다음 주기에 재시도합니다. Gemini 상태 팝오버와 연결 창에는 최근 자동 시도의 시각·실패 종류를 표시합니다(쿠키·응답 본문·계정 정보는 진단 기록에 저장하지 않음). 11월 26일 보고된 야간 중단의 정확한 원인은 기존 기록만으로 확정할 수 없으며, 장기 실계정 복구가 해결됐다는 뜻은 아닙니다.

Gemini **웹·앱 구독**의 5시간·주간 사용률과 각 초기화 시각을 지원합니다. Gemini CLI, Antigravity, AI Studio/API의 할당량은 사용하지 않습니다. 기본은 꺼짐이며 기존 테마·배치·계정 설정은 유지됩니다. 설정에서 Gemini를 켜면 메뉴바와 6개 테마, 세로·가로·전환·분리 위젯에 추가됩니다. 가로 위젯은 세 서비스를 켠 경우에만 세 열로 넓어집니다.

- **로그인:** **설정 → 계정 → Gemini 연결**에서 Chrome/Edge/Brave/Safari와 프로필을 선택하고 **선택한 브라우저에서 로그인**을 누릅니다. [Gemini 사용량 페이지](https://gemini.google.com/usage)에 직접 로그인한 뒤 돌아와 동의하고 **로그인 연결**을 누릅니다. 프로필이 안 보이면 새로고침 아이콘을 누르세요. 여러 Google 계정은 해당 페이지 주소의 `authuser` 또는 `/u/N/`과 같은 번호를 선택합니다(첫 계정은 0). 다른 계정을 자동으로 탐색하지 않습니다.
- **권한·대체 연결:** Chrome 계열은 macOS의 Safe Storage 키체인 접근 승인이, Safari는 전체 디스크 접근 권한이 필요할 수 있습니다. 허용하지 않거나 호환되지 않으면 **고급: 세션 직접 입력**과 동봉 도움말을 사용할 수 있습니다. Google 비밀번호는 앱에 입력하지 않으며 보안 설정을 낮추지 않습니다. 세션을 채팅·이슈·스크린샷으로 공유하지 마세요.
- **저장·전송:** 명시적으로 연결하거나 아래의 별도 자동 재연결 동의가 있는 만료 복구 시에만 지정 프로필의 대상 사이트 쿠키를 읽습니다. 도메인·호스트 전용 범위·경로·만료를 검사하고 Google 인증 쿠키 이름만 남겨 `gemini.google.com`의 고정 HTTPS 엔드포인트에 보냅니다. 성공적으로 한도를 조회한 세션만 Claude와 분리된 이 Mac의 Keychain에 저장합니다. 리디렉션·디스크 캐시·주기적인 브라우저 세션 수집은 사용하지 않습니다. 연결 해제는 자동 재연결 동의와 저장된 Gemini 세션을 삭제합니다. Google 로그인 쿠키는 사용량 전용 토큰이 아닌 민감한 계정 자격 증명이므로 신뢰하는 개인 Mac에서만 연결하세요.
- **자동 재연결 (개발 빌드 30부터):** 처음 연결할 때 선택 동의 항목을 체크하면, 저장된 세션의 만료가 확인됐을 때만 같은 브라우저·프로필·쿠키 저장소·Google 계정 번호에서 다시 가져옵니다. 기존 연결이나 수동 쿠키 입력에는 자동으로 켜지지 않습니다. 새 세션도 사용량 조회를 검증한 뒤 저장하고, 실패해도 기존 세션은 덮어쓰지 않습니다. 다른 프로필은 탐색하지 않으며, 추가 키체인 권한을 요청·자동 승인하지 않습니다. 읽기 대기는 최대 10초입니다. 빌드 32부터는 실패한 복구만 15분 대기하며, 조회·저장까지 성공하면 제한을 해제해 다음 만료를 정상 조회 주기에 복구할 수 있습니다. 연결 창의 자동 재연결 끄기 버튼으로 즉시 철회할 수 있습니다. Google 계정 번호는 고유한 계정 ID가 아니므로 브라우저의 로그인 계정·순서를 바꾸면 직접 다시 연결하세요.
- **갱신·오류:** 표시 중인 서비스만 앱 실행 중 약 1분마다 조회합니다. 브라우저 창은 연결 이후 계속 열어둘 필요가 없습니다. 자동 재연결을 동의하지 않았거나 브라우저 자체 로그아웃·추가 인증·권한 거부가 있으면 직접 연결해야 합니다. 일반 네트워크 오류·HTML·403·응답 변경에는 브라우저를 읽지 않습니다. 조회 제한(429)은 5분 대기하며, 오류를 `0%`로 바꾸지 않습니다. 주간 한도만 제공되면 메뉴바도 주간 값을 표시합니다.
- **인증 오류 수정 (개발 빌드 31):** Google이 HTTP 200 안에 `UNAUTHENTICATED` 오류를 반환해도 사용량 인증 실패로 구분합니다. 이전 빌드에서 이 경우를 응답 형식 변경으로 잘못 표시해 자동 재연결을 건너뛰던 문제를 수정했습니다. 별도 자동 재연결 동의가 있어야 복구하며, 정상 사용량이 있으면 부가 기능 오류 때문에 재연결하지 않습니다. 사용자는 이후 설치 앱의 자동 복구 성공을 확인했습니다. 장기 세션 유지와 빌드 32의 실계정 동작은 별도 검증이 필요합니다.
- **재연결 표시 (개발 빌드 32부터, 위젯 UI는 33에서 개선):** 복구 중에도 마지막 정상 사용량과 조회 시각을 유지합니다. 위젯은 Gemini 제목 옆의 고정 크기 상태 아이콘만 바뀌므로, 같은 사용량을 표시하는 동안 재연결·실패 때문에 위젯이 커지지 않습니다. 아이콘에 마우스를 올리면 상태와 마지막 조회 시각이, 클릭하면 오류 상세와 필요한 재연결 버튼이 팝오버에 표시됩니다. 메뉴바 드롭다운에는 기존 상세 안내를 유지합니다. 이전 수치는 새 사용 기록이나 사용량·초기화 알림의 근거로 재사용하지 않으며, 연결 해제 시 화면에서도 제거합니다. 저장된 정상 값이 없으면 가짜 `0%`를 만들지 않습니다. 브라우저 확장 설치나 추가 세션 수집은 도입하지 않았습니다.
- **범위:** Google이 실제 반환한 사용률만 Mimo의 최고 사용률·14일 기록·그래프·한도 알림에 포함합니다. 모델별 구성, 초기화권, 토큰 수는 이 응답에 없으므로 만들거나 추정하지 않습니다. **오늘 토큰 합계는 계속 Claude·Codex 범위**입니다.
- **검증·한계:** 공개 1.8.0은 실계정 자동 복구와 후속 조회를 확인한 빌드 36입니다. 이후 사용자가 사용해 보고 배포를 승인했습니다. 모든 브라우저·계정·잠자기 조건에서 영구 로그인을 보장하지는 않습니다. 앱 자체의 강제 로그아웃 타이머는 없지만, 브라우저 로그아웃·추가 인증·권한 거부 시 직접 연결이 필요합니다. Google의 공식 외부용 API가 아니므로 서버 변경에 따라 호환성 수정이 필요할 수 있습니다.

프로토콜 참고: [CodexBar Gemini 문서](https://github.com/steipete/CodexBar/blob/main/docs/gemini.md), [Gemini 웹 플러그인](https://github.com/steipete/CodexBar/blob/main/Sources/CodexBarCore/Resources/Plugins/gemini-web.ts). 한도 정책: [Google 공식 도움말](https://support.google.com/gemini/answer/16275805). 조회 모델·보안 경계는 [Gemini 연동 기록](docs/GEMINI_APPS.md)에 정리했습니다.

### 알림 및 업데이트 (1.7.0)

- **설정 → 알림 및 업데이트**에서 사용량 경고, 초기화, 로그인·조회 오류 알림을 각각 켤 수 있습니다. 기본은 꺼짐이며 처음 켤 때 macOS 알림 권한을 요청합니다. **알림 권한 요청** 버튼으로 먼저 허용할 수도 있고, **테스트 알림**은 필요한 권한을 요청한 뒤 알림을 전송합니다. 이미 거절했다면 **macOS 알림 설정 열기**에서 직접 허용해야 합니다. 요청 오류는 오류 코드와 함께 표시하며 다시 시도할 수 있습니다. 전송 완료는 macOS에 전달됐다는 뜻으로, 집중 모드나 배너 설정에 따라 화면에 보이지 않을 수 있습니다.
- 사용량 경고는 표시 중인 서비스의 각 5시간·주간·모델 한도에서 70%, 90%에 도달했을 때 구간당 한 번씩 보냅니다. 처음 조회한 값이 이미 높으면 해당 경고를 한 번 보냅니다. 90%를 한 번에 넘으면 90% 경고만 보냅니다. 숨긴 서비스와 꺼 둔 Spark는 제외합니다.
- 초기화는 카운트다운만 보고 예약하지 않습니다. 앱 실행 중 다음 서버 조회에서 초기화 시각이 바뀌고 사용량이 감소한 경우 확인해서 알립니다. 2시간 이상 조회가 끊겼던 구간의 초기화는 뒤늦게 알리지 않습니다.
- 세션 만료는 연결 안내를 한 번, 일시적 조회 오류는 연속 3회 실패했을 때 한 번 알립니다. 정상 조회 후 다시 실패하면 새 오류 구간으로 처리합니다. 알림의 중복 방지에는 마지막 사용량·초기화 시각·경고 단계만 로컬 설정에 저장하며 대화 내용이나 인증키를 넣지 않습니다.
- 새 버전 확인에는 별도 푸시 서버가 없습니다. 수동 확인 또는 사용자가 켠 하루 1회 확인으로 [GitHub Releases API](https://docs.github.com/en/rest/releases/releases#get-the-latest-release)를 조회합니다. 정식 버전과 해당 macOS DMG가 공개되었을 때만 앱 안내창을 띄우며, 자동 설치는 하지 않습니다. GitHub에는 IP와 앱 버전이 포함된 요청이 전달되지만 사용량·토큰·세션은 보내지 않습니다.

### Codex 펫 연동 (macOS 1.7.0)

기존 9종 펫 외에 **설정 → 캐릭터 → Codex Pet**을 선택할 수 있습니다. 기본값과 기존 펫 선택은 바꾸지 않습니다. 이 Mac의 `CODEX_HOME`(기본 `~/.codex`)에서 Codex가 선택한 펫 ID를 읽고 `pets/*/pet.json` 또는 이전 `avatars/*/avatar.json`의 PNG/WebP 시트를 표시합니다. v1(9행)과 v2(11행)를 지원하며 사용량 상태에 따라 대기·집중·휴식 등의 프레임이 바뀝니다. 동작 줄이기와 정지 모드를 따릅니다.

- 최신 `pet_...` ID도 Codex의 로컬 마이그레이션 기록이 원본 `custom:...` 펫을 가리키면 **로컬 사본**을 읽습니다. 클라우드에서만 생성한 펫이나 로컬 원본이 삭제된 펫은 지원하지 않으며, 클라우드에서 수정한 이미지를 자동 다운로드하지 않습니다.
- 내장 Codex 펫은 설치된 ChatGPT/Codex 앱의 리소스를 읽기 전용으로 참조합니다. 해당 이미지나 개인 펫을 ClaudeUsage 배포 파일에 넣지 않습니다. 계정 인증 파일, 브라우저 쿠키, 클라우드 펫 API는 사용하지 않습니다.
- 최대 5초 간격으로 선택 변경을 확인하며 이미지와 프레임을 캐시합니다. 시트 크기·경로를 검사하고, 잘못된 파일은 대체 아이콘으로 표시합니다. Codex 내부 파일 형식이 바뀌면 호환성 수정이 필요할 수 있습니다.

이번 Mac 통합에는 Codex 이름별 한도 우선 조회, Claude 활성 조직 우선 선택, 스트리밍 중 같은 메시지의 토큰을 **최대 누적값으로 한 번만 계산**하는 수정도 포함됩니다. `CLAUDE_CONFIG_DIR`을 지정한 경우 그 아래 `projects`를 조회합니다. 이 토큰 합계는 여전히 해당 Mac에 남아 있는 Claude Code 로그 범위이며, 다른 PC의 로그까지 합산하지 않습니다.

Windows 앱 1.8.2에도 같은 기능이 있습니다. macOS와 다른 점은 [Windows 11 x64](#-windows-11-x64)에 정리했습니다.

## 🔒 안전한가요? Keychain 안내

로그인 직후 macOS가 다음 다이얼로그를 띄울 수 있어요:

> **"ClaudeUsage wants to access key 'app.claudeusage' in your keychain."**
> *"To allow this, enter the 'login' keychain password."*

### 이게 뭔가요?

처음 로그인하면 ClaudeUsage가 **claude.ai 세션 쿠키를 macOS Keychain에 저장**합니다. 매번 다시 로그인하지 않게요. macOS는 **서명 안 된 앱이 Keychain에 처음 접근할 때** 사용자 확인을 받는 것이 표준 동작입니다.

### 왜 안전한가요?

- 🔓 **오픈소스**: [전체 코드를 GitHub에서 검증](https://github.com/jaewoo4200/ClaudeUsage/tree/main/Sources/ClaudeUsage)할 수 있어요. Keychain 코드는 [CookieStore.swift](https://github.com/jaewoo4200/ClaudeUsage/blob/main/Sources/ClaudeUsage/Services/CookieStore.swift) 28줄짜리예요.
- 🍪 **본인 쿠키만 본인 Mac에**: claude.ai 로그인 쿠키가 본인 Mac의 Keychain에만 저장됩니다 (iCloud 백업 안 됨 — `AfterFirstUnlockThisDeviceOnly` 적용).
- 🌐 **자격 증명은 해당 서비스로만**: Claude 쿠키는 `claude.ai`, 명시적으로 연결한 Gemini 쿠키는 `gemini.google.com` 사용량 조회에만 사용합니다. 사용량·세션을 개발자 서버나 분석 서비스로 보내지 않습니다.
- 🔐 **claude.ai 비밀번호는 안 봐요**: 로그인은 claude.ai 공식 페이지에서 직접 — 우리는 비밀번호 입력 폼 자체를 표시하지 않아요.

### OpenAI 로그인은 어떻게 처리하나요?

- 설치된 ChatGPT/Codex 앱 또는 호환 Codex 실행 파일의 `codex app-server` 로컬 인터페이스를 사용합니다. ClaudeUsage가 조회 시 해당 프로세스를 직접 시작하므로 ChatGPT/Codex GUI를 계속 실행할 필요가 없고, OpenAI 토큰 파일을 직접 읽거나 별도로 저장하지도 않습니다.
- `account/rateLimits/read`와 `account/usage/read`만 호출하므로 추가 로그인 창이나 토큰 복사는 필요하지 않습니다.
- Codex/ChatGPT 앱을 찾을 수 없거나 세션이 만료되면 Claude 사용량은 그대로 유지되고, OpenAI 영역에만 연결 안내가 표시됩니다.

### 사용량 데이터는 정확히 어디서 오나요?

`로컬 인터페이스`는 로컬 대화 기록을 읽는다는 뜻이 아닙니다. Mac에서 실행되는 Codex 프로세스에 요청하고, 그 프로세스가 로그인된 ChatGPT 계정의 서버 기반 사용량 스냅샷을 돌려주는 방식입니다.

| 표시값 | 데이터 출처 | 대화 기록 직접 읽기 |
|---|---|---|
| Claude 5시간·주간·모델 한도 | Keychain의 본인 세션으로 claude.ai 사용량 조회 | 아니요 |
| Claude Code 오늘 토큰·추이 | 이 Mac의 `~/.claude/projects/**/*.jsonl`에서 시각과 숫자형 usage 필드만 합산 | 예, Claude Code 로컬 기록만 |
| Codex 5시간·주간·모델 한도 | ChatGPT/Codex에 포함된 `codex app-server`의 `account/rateLimits/read` | 아니요 |
| Codex 일별 토큰·추이 | `codex app-server`의 `account/usage/read`가 제공하는 계정 단위 일별 버킷 | 아니요 |
| Gemini 웹·앱 5시간·주간 한도 (개발 중) | 사용자가 연결한 Gemini 세션으로 웹 UsagePageQuery 조회 | 아니요 |
| 펫 14일 기록 | ClaudeUsage가 사용자가 켠 경우에만 만드는 `usage-history.json` | ClaudeUsage 자체 기록 |

설정의 **표시할 서비스**에서 끈 서비스는 위 표의 어떤 값도 조회하지 않습니다. 일반 ChatGPT 대화나 ChatGPT Classic 기록은 조회하지 않습니다. 로컬 비용 추정은 Codex 로그의 모델·요청별 사용량 메타데이터만 집계하며 대화 본문은 저장하지 않습니다. 현재 ChatGPT 앱의 Codex 통합, 독립 Codex 앱 또는 호환되는 Codex 실행 파일과 로그인된 세션을 사용합니다.

### 오늘 토큰의 집계 상태 (v1.6.2)

- 표시 중인 Claude·Codex의 오늘 값이 모두 있을 때만 합계를 표시합니다(설정에서 끈 서비스는 합계와 상세 목록에서 빠집니다). Gemini 토큰은 제공되지 않아 합계에서 제외하고 상세에서 이를 명시합니다. 실제로 두 값이 0이면 `0`, 오늘 데이터가 아직 없으면 `집계 대기`, 양수인 한쪽 값만 확인되면 `일부 2.9M`처럼 표시합니다. `M`은 백만 토큰이며 누적 전체 토큰을 오늘 값으로 사용하지 않습니다.
- 가로 위젯의 **오늘 토큰** 또는 메뉴바 드롭다운의 **Σ** 버튼을 누르면 서비스별 정확한 토큰 수와 `집계 대기`·`로컬 집계 꺼짐`·`조회 불가` 상태를 볼 수 있습니다. Claude는 이 Mac의 Claude Code 로그(캐시 입력 포함), Codex는 계정 단위 서버 일별 합계입니다.
- Codex는 서버가 반환한 날짜 중 Mac의 오늘 날짜와 같은 항목만 사용합니다. 오늘 항목이 없으면 이전 날짜의 값으로 대체하지 않으며, 최근 서버 집계를 날짜와 함께 별도로 보여줍니다. 서버 집계 지연이나 시간대 차이 때문에 실시간 사용량 게이지와 갱신 시점이 다를 수 있습니다.
- 자정이 지나면 전날 Claude 토큰 캐시는 제외합니다. 최근 1시간 토큰 변화는 같은 서비스의 데이터가 구간 내내 확인되는 경우에만 계산해, 뒤늦게 도착한 하루 누적값을 사용 급증으로 오해하지 않도록 합니다. 서버가 보고한 수치의 변화이지 정확한 작업 발생 시각별 토큰은 아닙니다.

### 오늘 토큰 비용 추정 (1.8.0)

**오늘 토큰 상세**와 **사용량 기록** 화면에서 Codex·Claude Code별 추정 금액과 합계를 USD로 볼 수 있습니다. 기존 위젯 배치는 늘리지 않습니다. 기록 화면의 서비스 선택을 따르지만, 비용은 그래프의 선택 기간과 관계없이 **오늘 기준**입니다. 과거 비용은 저장하지 않았으므로 기간별 비용 그래프는 아직 제공하지 않습니다.

- **실제 구독 청구액이 아닙니다.** 확인 가능한 요청을 Standard API 단가로 환산한 참고 금액입니다. Codex의 계정 단위 오늘 토큰과 달리, 비용은 **이 Mac의 로컬 로그에 한정**됩니다.
- 설정에서 로컬 사용 내역 기록을 켠 경우에만, 표시 중인 서비스의 로그를 최대 5분 간격으로 읽습니다. Claude는 `CLAUDE_CONFIG_DIR/projects` 또는 `~/.claude/projects`, Codex는 `CODEX_HOME` 또는 `~/.codex`의 `sessions`·`archived_sessions`를 사용합니다. 앱을 종료해도 남아 있는 로그는 집계할 수 있습니다.
- 모델·단가·토큰 종류가 확인된 요청만 합산합니다. 캐시 읽기는 일반 입력에서 분리하며 추론 출력은 중복 가산하지 않습니다. Claude 캐시 쓰기는 5분·1시간을 구분합니다. 캐시 쓰기 수명이 불명확한 요청, 알 수 없는 모델, 구형 Codex 누적 이벤트는 제외합니다. 확인된 금액이 없으면 `$0`이 아닌 `—`입니다.
- 다른 기기·클라우드 세션, Gemini, 속도 옵션·지역 할증, 도구 사용료는 제외합니다. 오늘 날짜는 Mac 시간대 기준이며 자정에 전날 결과가 만료됩니다. 가격표는 앱에 포함되며 마지막 확인은 **2026-11-24**입니다. [계산 범위와 검증](docs/TOKEN_COST_ESTIMATES.md)

### 펫 기록은 무엇을 저장하나요?

조회 주기는 세 서비스 모두 **전체 조회 완료 후 60초 대기**이며, 수동 새로고침·서비스 연결 시에는 더 빨리 조회할 수 있습니다. 로컬 토큰·비용 계산과 기록 저장은 기본 5분 간격입니다(한도 초기화 감지 시 기록 예외). 화면의 1초/1분 카운트다운은 서버 조회와 별개입니다. 숨긴 서비스는 조회하지 않고, Gemini의 429 응답은 5분 대기합니다. [성능 측정·Codex HTTP 대안·모바일·Rust 검토](docs/PERFORMANCE_AND_PORTABILITY.md)

- 기록은 **기본적으로 꺼져 있으며**, 설정에서 직접 켠 경우에만 시작합니다.
- 퍼센트, 모델별 한도 이름·식별자, 일별 토큰 합계, 시각을 `~/Library/Application Support/ClaudeUsage/usage-history.json`에 최대 14일 저장합니다.
- v1.4.0부터 Fable과 서버가 제공하는 모델별 한도의 식별자·표시명·퍼센트를 함께 저장해 그래프에서 구분합니다.
- 프롬프트, 응답, 파일명, 프로젝트명, 쿠키, 토큰은 기록하지 않으며 설정에서 즉시 전체 삭제할 수 있습니다.
- 앱 번들만 삭제하거나 재설치해도 이 기록 파일은 자동으로 삭제되지 않습니다. 설정의 **사용량 기록 지우기**는 ClaudeUsage의 14일 추이 기록만 지우며, 오늘 토큰 합계는 Claude Code 로컬 로그와 Codex 계정 일별 버킷에서 다시 계산되어 곧바로 다시 표시될 수 있습니다.
- 자세한 데이터 출처와 약관 검토는 [사용량 기록·개인정보·서비스 정책](docs/USAGE_HISTORY_AND_POLICY.md)을 확인하세요.

### 펫의 최고 사용률과 상태 기준

선택한 펫의 `최고 사용률`은 아래 값의 **합계나 평균이 아니라 가장 큰 퍼센트 하나**입니다.

```text
max(Claude 5시간, Claude 주간, Claude 모델별 한도,
    Codex 5시간, Codex 주간, 표시 중인 Codex 모델별 한도,
    Gemini 5시간, Gemini 주간)
```

Spark 표시를 끄면 Spark 전용 한도는 계산에서도 제외되고, 표시할 서비스에서 끈 서비스의 값도 모두 제외됩니다. 기록을 켠 경우 최근 1시간의 최고 사용률 증가 속도도 함께 사용합니다.

| 민감도 | 집중 시작 | 졸림 시작 | 지침 시작 |
|---|---:|---:|---:|
| 민감 | 35% 또는 8%p/h | 70% 또는 22%p/h | 90% 또는 40%p/h |
| 균형 (기본) | 50% 또는 14%p/h | 75% 또는 28%p/h | 90% 또는 45%p/h |
| 느긋 | 60% 또는 18%p/h | 82% 또는 34%p/h | 94% 또는 52%p/h |

한도가 15%p 이상 내려가고 현재 최고 사용률이 60% 미만이면 최대 30분 동안 `회복`으로 표시합니다. 1.8.0 개발 빌드 29의 **Mimo**는 기존 부품 그림을 재사용하고 Core Animation으로 팔다리·눈·타이핑 손을 움직입니다. 매 프레임 SwiftUI 레이아웃을 다시 만들지 않으며 자동 모드는 최대 24fps, 활발 모드는 최대 30fps를 요청합니다(실제 프레임률은 macOS가 결정). 정지·동작 줄이기·위젯 숨김은 기존처럼 지원합니다. 다른 기본 펫은 기존 저주기 포즈 갱신을 유지합니다.

같은 Release/Aura 가로 위젯·집중 상태의 UI 전용 측정에서 자동 모드 앱 CPU 평균은 10.305%에서 2.314%로 감소했습니다. 계정 조회가 꺼진 12초 표본이며 시스템 전체 전력이나 모든 Mac의 수치를 보장하지 않습니다. [측정 조건과 한계](docs/PERFORMANCE_AND_PORTABILITY.md)

**1.8.2:** 각 게이지는 표시하는 숫자가 바뀌는 시점에 맞춰 갱신합니다. 로컬 로그 캐시는 서비스별로 파일 128개, 추정 용량 8MiB 이내의 집계 정보만 메모리에 유지합니다. 변경된 파일은 다시 읽습니다. [측정 조건과 검증 결과](docs/PERFORMANCE_AND_PORTABILITY.md#macos-182)

> **성능 참고:** 2026-07-10 이 Mac의 가로 위젯·Mimo 자동/편안 상태에서 12초 렌더링 경로를 측정한 결과, v1.3.2 설치본은 평균 약 31%·최대 46.4% CPU였고 v1.4.0 Release UI 측정 빌드는 평균 1.5%·최대 3.6%였습니다. 후자는 계정 동기화를 끈 UI 전용 측정이라 실제 사용 수치는 새로고침 시점과 Mac 환경에 따라 달라질 수 있습니다.

개발 중인 위젯 숨기기·드래그 개선과 최신 측정 조건은 [위젯 성능 점검 기록](docs/WIDGET_PERFORMANCE.md)에 정리했습니다. 이 변경은 아직 공개 릴리즈에 포함되지 않았습니다.

### 어떻게 해야 하나요?

다이얼로그가 뜨면:

- ✅ **"Always Allow"** (권장) — Mac 로그인 비밀번호 입력 → 이후로는 안 뜸
- ⚠️ **"Allow"** — 한 번만 허용 → 다음 fetch 때 다시 물어봄
- ❌ **"Deny"** — 사용량 조회 안 됨

> 코드 서명을 한다면(Apple Developer ID, $99/년) 이 다이얼로그 자체가 안 떠요. 무료 오픈소스라 서명을 안 했고, 이게 macOS의 표준 절차입니다.

## 🪟 Windows 11 x64

`windows/`에는 macOS 1.8.2와 같은 기능을 갖춘 **Windows 앱 1.8.2**가 있습니다. .NET 10 WPF 기반 알림 영역 앱이며 Claude·Codex·Gemini를 한 플라이아웃과 떠다니는 위젯에서 독립적으로 조회합니다. 세로·가로·전환·분리 배치, 6개 테마, 한국어/영어, 기본 펫 9종과 Codex Pet, Claude 주간 사용 구성, 알림, 새 버전 확인, 오늘 토큰 상세와 비용 추정, 선택형 14일 로컬 기록을 포함합니다. Gemini는 macOS처럼 기본으로 꺼져 있습니다.

macOS와 다른 점은 다음과 같습니다.

- 메뉴바 라벨 대신, 표시 중인 서비스마다 숫자 아이콘을 하나씩 알림 영역에 표시합니다.
- Chrome·Edge·Brave의 세션은 Windows App-Bound Encryption 때문에 읽을 수 없으며, 앱도 읽으려고 시도하지 않습니다. 앱의 자체 창에서 로그인하거나, 동의한 뒤 Firefox 세션을 가져오거나, 세션을 직접 입력합니다.
- Windows 글꼴을 사용합니다. Claude나 Codex 데스크톱 앱의 아이콘을 찾지 못하면 앱에 포함된 서비스 아이콘을 표시합니다.
- 알림은 Windows 알림으로 보내며, 자동 실행은 **Windows 시작 시 실행** 설정으로 켭니다.

> Windows 빌드는 현재 **서명되지 않은 self-contained ZIP**입니다. .NET 런타임은 ZIP에 포함되지만 앱의 Claude·Gemini 로그인 창에는 Microsoft Edge WebView2 Evergreen Runtime이 필요합니다. Windows 11 x64만 검증 대상으로 삼으며, 서명 설치 프로그램/MSIX와 `win-arm64` 배포는 아직 제공하지 않습니다.

### Windows 설치

1. [GitHub Releases](https://github.com/jaewoo4200/ClaudeUsage/releases)의 `windows-v1.8.2` 릴리즈에 `ClaudeUsage-Windows-1.8.2-win-x64.zip`과 `.zip.sha256`이 첨부되어 있으면 두 파일을 함께 받습니다. 아직 게시되지 않았다면 아래 개발자 빌드를 사용하세요.
2. PowerShell에서 `Get-FileHash .\ClaudeUsage-Windows-*-win-x64.zip -Algorithm SHA256` 결과와 `.sha256` 파일을 비교합니다.
3. ZIP 전체를 폴더에 압축 해제한 뒤 `ClaudeUsage.Windows.exe`를 실행합니다. 압축 파일 안에서 직접 실행하지 마세요. 서명되지 않은 ZIP이라 SmartScreen 경고가 나타날 수 있습니다.
4. Codex는 공식 앱/CLI에서 로그인되어 있어야 하며 필요하면 `codex login`을 실행합니다. Claude는 앱의 **Claude 로그인** 창에서 로그인합니다. Firefox 세션을 가져오거나 `sessionKey`를 직접 입력하려면 그 창의 **브라우저 연결**을 누릅니다.
5. Gemini는 **설정 → 계정 → Gemini 연결**에서 연결합니다. **ClaudeUsage 로그인 창**이나 Firefox를 선택하거나 세션을 직접 입력할 수 있습니다.

### Windows 데이터 출처와 개인정보

| 표시값 | Windows 데이터 출처 | 로컬 저장/접근 |
|---|---|---|
| Codex 한도·오늘 토큰 | 설치된 Codex의 `codex app-server` | `%USERPROFILE%\.codex\auth.json`을 직접 읽거나 토큰을 복사하지 않음 |
| Claude 5시간·주간·모델 한도 | 연결한 Claude 세션으로 `claude.ai` 조회 | Claude 세션 쿠키 헤더를 `%LOCALAPPDATA%\ClaudeUsage\claude-session.dat`에 현재 사용자 범위 DPAPI로 암호화 |
| Gemini 5시간·주간 한도 | 연결한 Google 세션으로 `gemini.google.com` 조회 | Google 로그인 쿠키를 `%LOCALAPPDATA%\ClaudeUsage\gemini-session.dat`에 같은 방식으로 암호화. 자동 재연결 동의, 최근 시도 결과, 최근 조회 실패는 쿠키 없이 `gemini-connection.json`에 저장 |
| 로컬 추이·펫 상태 | 사용자가 기록을 켠 경우의 사용량 숫자 | `%LOCALAPPDATA%\ClaudeUsage\usage-history.json`, 5분 간격·최대 14일/4,200개 |
| Claude Code 오늘 토큰·비용 추정 | 기록을 켠 경우 `%USERPROFILE%\.claude\projects\**\*.jsonl`(`CLAUDE_CONFIG_DIR`을 지정했으면 그 아래 `projects`)의 시각·요청 ID·메시지 ID·모델·숫자형 usage 필드 | 프롬프트·응답·파일명·프로젝트명은 기록하지 않음 |
| Codex 오늘 비용 추정 | 기록을 켠 경우 `CODEX_HOME` 또는 `%USERPROFILE%\.codex`의 `sessions`·`archived_sessions` 로그에 있는 시각·턴 ID·응답 ID·모델·요청별 usage 필드 | 대화 내용은 기록하지 않음 |

Claude 로그인용 WebView2 프로필은 `%TEMP%\ClaudeUsage\WebView2\login-*`에 세션마다 따로 만들고 종료 시 삭제를 시도합니다. Gemini 로그인용 프로필은 `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini`에 만들며, 그 로그인으로 자동 재연결을 허용한 동안에만 남겨 둡니다. Firefox 세션은 동의한 뒤 선택한 프로필에서만 읽습니다. 이때 쿠키 파일의 사본을 `%LOCALAPPDATA%\ClaudeUsage\tmp`에 잠시 만들었다가 읽은 뒤 삭제합니다.

일반 설정은 `%LOCALAPPDATA%\ClaudeUsage\settings.json`에, 알림 중복을 막기 위한 마지막 상태는 `notification-state.json`에 저장되며 쿠키는 이 파일들에 넣지 않습니다. 기록과 로컬 로그 스캔은 **기본적으로 꺼져 있고 같은 선택 설정으로만 활성화**됩니다.

새 버전 확인은 수동 또는 사용자가 켠 하루 1회 확인으로 GitHub Releases API를 조회합니다. Windows ZIP이 첨부된 정식 `windows-v*` 릴리즈만 안내하며, 자동으로 내려받거나 설치하지 않습니다.

Claude 클라우드 사용량은 Anthropic이 문서화하지 않은 `claude.ai/api/organizations/.../usage` endpoint에 의존하므로 예고 없이 변경되거나 제한될 수 있습니다. Gemini 사용량도 Google의 공식 외부용 API가 아닌 웹 세션에 의존합니다. Codex-only 동작은 이 경로들과 분리되어 있습니다.

### Windows 개발자 빌드

```powershell
dotnet restore windows/ClaudeUsage.Windows.sln --runtime win-x64 --configfile windows/NuGet.Config
dotnet test windows/ClaudeUsage.Windows.sln -c Release --no-restore
pwsh -File windows/scripts/package.ps1 -Runtime win-x64 -SkipRestore -SkipTests
```

패키징 스크립트는 `windows/artifacts/`에 self-contained ZIP과 SHA-256 파일을 만듭니다. 전체 실행·진단·개인정보 설명은 [Windows README](windows/README.md), 설계와 검증 현황은 [Windows 포트 HANDOFF](HANDOFF.md)를 참고하세요.

## 🔧 빌드 (개발자)

### 사전 요구사항

```bash
# Xcode 26+ (Swift 6.2+) 와 Command Line Tools
sudo xcode-select -s /Applications/Xcode.app/Contents/Developer

# xcodegen (project.yml로부터 .xcodeproj 생성)
brew install xcodegen
```

### 빌드

```bash
git clone https://github.com/jaewoo4200/ClaudeUsage.git
cd ClaudeUsage

# Xcode 프로젝트 생성
xcodegen

# Xcode에서 열어서 빌드 또는 명령줄
open ClaudeUsage.xcodeproj
# 또는
xcodebuild -project ClaudeUsage.xcodeproj -scheme ClaudeUsage build
```

### dmg 패키징 (Universal Binary)

```bash
./scripts/build-dmg.sh
# → build/ClaudeUsage-1.8.3.dmg (Intel + Apple Silicon 둘 다 지원)
```

### 아이콘 재생성

```bash
# icon.svg 수정 후
./scripts/build-icon.sh
# → Sources/ClaudeUsage/Resources/AppIcon.icns
```

## 🏗️ 프로젝트 구조

```
ClaudeUsage/
├── project.yml                  # xcodegen 정의 (project file 코드 관리)
├── scripts/
│   ├── icon.svg                 # 아이콘 소스
│   ├── build-icon.sh            # SVG → .icns
│   └── build-dmg.sh             # Release Universal + dmg
├── Sources/ClaudeUsage/
│   ├── ClaudeUsageApp.swift     # @main + AppDelegate
│   ├── Models/                  # Claude/OpenAI 사용량 응답과 표시 모델
│   ├── Services/                # 인증, API, ViewModel, ThemeStore, AppSettings, LanguageStore, Localization
│   ├── Views/                   # 메뉴바, 위젯, 설정 + 디자인 시스템
│   └── Resources/               # Info.plist, entitlements, AppIcon.icns, Fonts(Barlow Condensed)
└── docs/screenshots/            # README용 캡쳐
```

## 🛠️ 사용 기술

- **SwiftUI** + AppKit (네이티브 macOS 앱)
- **WKWebView** (Claude 이메일 로그인), **SweetCookieKit** (동의 기반 외부 브라우저 세션 연결, MIT)
- **Keychain Services** (세션 쿠키 안전 저장)
- **Codex app-server JSON-RPC** (문서화된 로컬 사용량 인터페이스)
- **Claude Code 로컬 JSONL 집계** (선택형 토큰 추이, 내용 미저장)
- **URLSession async/await** (사용량 API 호출)
- **NSPanel** (.statusBar level 위젯 윈도우)
- **xcodegen** (프로젝트 파일 코드 관리)

## ⚠️ 알려진 한계

| 항목 | 내용 |
|---|---|
| 비공식 API | `claude.ai/api/organizations/.../usage` 는 비공개 endpoint. Anthropic이 변경하면 깨질 수 있음 |
| 세션 만료 | claude.ai 쿠키가 만료되면 재로그인 필요 (앱이 알림 표시) |
| OpenAI 연결 | `codex app-server`가 포함된 Codex/ChatGPT 또는 호환 실행 파일과 로그인된 로컬 세션이 필요. GUI 앱은 꺼져 있어도 됨 |
| 토큰 추이 | OpenAI 일별 bucket은 현재 작업보다 늦게 반영될 수 있음. Claude는 이 Mac의 오늘 Claude Code 로그만 집계하며 둘 다 한도 퍼센트와 1:1 대응하지 않음 |
| 다중 계정 | 서비스별로 한 번에 하나의 계정만 지원 |
| 코드 서명 | Apple Developer 서명 없음 — 첫 실행 시 우클릭→열기 필요 |

## 🗺️ Roadmap (예정)

- [x] 🌑 **다크 모드** 자동 대응 — v1.1.0에서 추가
- [x] 🤖 **Codex / OpenAI 사용량** 지원 — v1.2.0에서 추가
- [x] 🧡 **Mimo 펫 + 14일 로컬 추이 + 4가지 위젯 배치** — v1.3.0에서 추가
- [x] 📊 **사용량 그래프 + Mimo 민감도·애니메이션·성능 개선** — v1.4.0에서 추가
- [x] 🎭 **9종 선택형 펫과 캐릭터별 상태 동작** — v1.5.0에서 추가
- [x] 🧩 **Claude 주간 사용 구성 + 서비스별 오늘 토큰 상세** — v1.6에서 추가
- [x] 🍩 **새 게이지 테마(도넛·헤일로 바·오라) + 표시할 서비스 선택** — v1.7.0에서 추가
- [x] 🔔 70% / 90% · 초기화 · 연결 오류 알림 및 새 버전 안내 — v1.7.0에서 추가
- [ ] 📊 90일+ 장기 통계와 데이터 내보내기
- [ ] 👥 다중 organization 계정 지원
- [ ] 🖥️ macOS Sonoma+ 데스크탑 위젯 (WidgetKit)

기여 환영합니다! 이슈/PR 부담 없이 올려주세요.

## Contributors

- [@jaewoo4200](https://github.com/jaewoo4200): 프로젝트 개발 및 유지보수.
- [@jwoo5377](https://github.com/jwoo5377): [PR #2](https://github.com/jaewoo4200/ClaudeUsage/pull/2)의 도넛·헤일로 바·오라 디자인, 서비스 표시 설정, 홈페이지·스크린샷 및 DMG 빌드 개선과 [PR #4](https://github.com/jaewoo4200/ClaudeUsage/pull/4)의 새 앱 아이콘, [PR #12](https://github.com/jaewoo4200/ClaudeUsage/pull/12)의 새로고침 후 CPU 사용량 개선. 원저자의 커밋을 보존해 병합했습니다.
- 별도로 제공받은 AI-usage 배포물은 로그인·로컬 펫·호환성 개선의 참고 자료로 분석했습니다. 해당 바이너리나 개인 펫 이미지는 재배포하지 않습니다.

## 📜 Disclaimer

이 프로젝트는 **Anthropic 및 OpenAI와 무관한 개인 오픈소스 프로젝트**입니다.

- claude.ai의 **공식 문서화되지 않은 내부 API**를 호출합니다. API 변경 시 동작이 깨질 수 있습니다.
- OpenAI 사용량은 Codex의 문서화된 `app-server` 인터페이스만 사용하며, 비공개 `wham/usage` 직접 호출은 제거했습니다.
- Anthropic 소비자 약관은 API 키 또는 명시적 허용이 없는 자동 접근을 제한합니다. 공개 배포 전 [정책 검토 문서](docs/USAGE_HISTORY_AND_POLICY.md)를 확인하세요.
- 사용은 본인 책임이며 Anthropic의 [이용 약관](https://www.anthropic.com/legal/consumer-terms)과 OpenAI의 [이용 약관](https://openai.com/policies/row-terms-of-use/)을 준수해야 합니다.
- 본인의 claude.ai 계정 쿠키만 본인 Mac의 Keychain에 저장합니다. 외부로 데이터를 전송하지 않습니다.
- "Claude" 명칭과 관련 디자인 요소는 Anthropic의 자산입니다. 이 앱은 fan-made/utility 앱으로 만들어졌습니다.

## 🙏 영감 / 크레딧

- 원본 **Claude Widget** by [ficklestudio26](https://ficklestudio26.blogspot.com/2026/05/mac.html) — Electron 위젯의 동작 패턴을 참고했습니다.
- UI 디자인 영감: [토스(Toss)](https://toss.im/) / [당근(Daangn)](https://www.daangn.com/) — 차분하고 친근한 한국 fintech/커뮤니티 앱 디자인 언어.
- 남은 시간 숫자 서체: [Barlow Condensed](https://github.com/jpt/barlow) — Copyright 2017 The Barlow Project Authors, [SIL Open Font License 1.1](Sources/ClaudeUsage/Resources/Fonts/BarlowCondensed-OFL.txt).
- 본 작업은 **[Claude](https://claude.ai)** 와 **[Claude Code](https://claude.com/claude-code)** 를 적극 활용해 만들어졌습니다. 분석, 설계, SwiftUI 코드 작성, 디버깅, 아이콘 SVG 디자인, 다국어 처리, README 작성까지 — 모든 단계에서 Claude의 도움을 받았습니다.

## 📄 License

MIT License — 자유롭게 fork/수정/사용 가능. 다만 각 서비스의 이용 약관은 본인 책임으로 준수.

---

<p align="center">
  Made with ☕ and Claude in Korea 🇰🇷
</p>
