# ClaudeUsage Windows Port Handoff

Last updated: 2026-12-24

## 0. Handoff status

- macOS functional baseline: ClaudeUsage `1.8.2` (build `39`)
- Windows implementation: version `1.8.2` for Windows 11 x64, with the same features as macOS `1.8.2`
- Windows stack: .NET SDK `10.0.302` + WPF, with an exact-version WebView2 dependency
- Repository strategy: keep the macOS app unchanged and keep the Windows solution in the sibling `windows/` directory
- Implemented scope: independent Claude/Codex/Gemini refresh, one number icon per visible service, usage flyout, four floating-widget layouts, six themes, localization/settings, nine built-in companions plus Codex Pet, the Claude weekly breakdown, opt-in notifications and update checks, optional bounded history, Claude Code and Codex log aggregation with a cost estimate, and per-user startup
- Phase 6 foundation: `windows-latest` CI, deterministic self-contained `win-x64` ZIP, structural MSIX/App Installer, SPDX SBOM, license/checksum validation, and a two-environment signed-candidate workflow are implemented
- Current local gate (2026-12-24): all Release tests pass (821 Core, 2 startup black-box, and 1682 Windows); 11 Windows tests are skipped (10 are opt-in, and one needs a mouse pointer, which a disconnected session does not have). Release builds complete with zero warnings. Packaging was checked with `package.ps1`, `validate-package.ps1`, and `test-portable-smoke.ps1`.
- Not tested: real sign-ins, real toasts, a real contrast theme, mixed-DPI monitors, Windows 10, MSIX installation, and a signed release
- Release-readiness work still pending: permanent package identity and trusted certificate provisioning, hosted update-channel verification, clean-machine install/update/uninstall/startup smoke, and an explicitly authorized public Windows release. The standard-user self-signed MSIX lifecycle harness has static coverage in CI; its live install/upgrade/uninstall run is still required.
- Release naming: a release is named `windows-v1.8.2` with `ClaudeUsage-Windows-1.8.2-win-x64.zip`. The ZIP is unsigned, so SmartScreen can warn. The in-app update check only offers releases that are not prereleases and have no version suffix.
- Not currently offered publicly: a signed installer/MSIX, `win-arm64` package, or hosted automatic-update channel
- `windows/PHASE_0_2_REPORT.md` is a historical Phase 0–2 checkpoint, not the current test count or artifact checksum

This is a native Windows port, not a direct rebuild of the SwiftUI project. The feature implementation lives under `windows/`; the unchecked live, clean-machine, signing, and public-release gates later in this document are acceptance work, not missing product code. WPF runtime and visual QA must be performed on Windows or a Windows CI runner.

## 1. Copy-paste continuation prompt for final verification/release work

First pull the handoff onto Windows:

```powershell
git clone https://github.com/jaewoo4200/ClaudeUsage.git
Set-Location ClaudeUsage
git switch main
git pull --ff-only
Get-Content HANDOFF.md
```

```text
Read HANDOFF.md and the existing macOS source before editing.

The Windows app 1.8.2 has the same features as macOS 1.8.2. Continue with verification and release-readiness only:
1. restore and test the full Windows solution from a fresh checkout using the pinned .NET SDK,
2. run the tray, Claude WebView2 login/logout, Firefox and manual session connection, Gemini connection and automatic reconnection, Codex app-server, four widget layouts, settings, notifications, history clear, startup, localization, and companion smoke checks on Windows 11 x64,
3. build the self-contained win-x64 ZIP plus structural MSIX/App Installer candidate with windows/scripts/package.ps1 and verify the SBOM, notices, and generated SHA-256 files,
4. validate the signed MSIX install/update/uninstall path under a disposable clean Windows 11 x64 machine without a system-wide .NET runtime,
5. report exact results and new artifact hashes only after those commands finish.

Keep Sources/ClaudeUsage and the current macOS behavior unchanged. Do not scrape chatgpt.com, read OpenAI token files, read or decrypt Chrome/Edge/Brave cookies, hardcode new model names, consume reset credits, or publish a release that was not explicitly authorized. Publication of a signed release must promote the exact signed candidate through the protected `windows-signing` and `windows-production-release` environments after the permanent MSIX identity, trusted certificate, HTTPS update host, and clean-machine smoke gates pass.
```

## 2. Product goal

Build a Windows companion with the same user-facing meaning as the macOS app:

- Claude, Codex, and Gemini usage remain independent data sources, and each one can be hidden.
- The user can inspect five-hour, weekly, and model-specific quota windows.
- Reset times and available Codex reset credits are visible.
- The app refreshes automatically and keeps the last good snapshot during temporary failures.
- A movable, optional always-on-top widget supports stacked, horizontal, paged, and separate-provider layouts.
- One of ten selectable companions (nine built in, plus the local Codex Pet) reacts to current pressure and optional local trend history.
- Korean and English, light/dark/auto appearance, and all six themes remain available.
- Sensitive session material stays local and encrypted for the current Windows user.

### Continuing non-goals and safety boundaries

- Do not rewrite or refactor the macOS app while working on the Windows app.
- Do not build a browser scraper for ChatGPT usage settings.
- Do not implement automatic reset-credit consumption.
- Do not require the ChatGPT or Codex GUI to stay open.
- Do not promise exact macOS menu-bar text parity in the Windows notification area.
- Do not try to read Chrome, Edge, or Brave sessions. Windows App-Bound Encryption protects them, and it must not be bypassed.

## 3. Decisions already made

### 3.1 UI framework: WPF on .NET 10 LTS

Use WPF rather than WinUI 3 for this port.

Reasons:

- WPF directly supports borderless, transparent, movable, topmost desktop windows.
- `System.Windows.Forms.NotifyIcon` is a stable notification-area integration and can coexist with a WPF app.
- WebView2 has an official WPF control.
- WPF data binding, vector shapes, and animation are sufficient for the quota gauges and the companion catalog.
- The app does not need Windows App SDK features that would justify the additional packaging and runtime complexity of WinUI 3.

Use the currently supported .NET 10 LTS SDK and pin exact package versions in the project files. Do not use floating `*` package versions.

### 3.2 Repository layout: one repo, separate platform subtree

Do not attempt to compile Swift on Windows. The Windows solution stays under `windows/` with obvious platform boundaries.

```text
windows/
├── ClaudeUsage.Windows.sln
├── Directory.Build.props
├── packaging/
├── scripts/
├── src/
│   ├── ClaudeUsage.Core/
│   │   ├── Browser/
│   │   ├── CodexPet/
│   │   ├── Cost/
│   │   ├── Gemini/
│   │   ├── History/
│   │   ├── Models/
│   │   ├── Notifications/
│   │   ├── Parsing/
│   │   └── Updates/
│   ├── ClaudeUsage.Startup/
│   └── ClaudeUsage.Windows/
│       ├── App.xaml
│       ├── Accessibility/
│       ├── Assets/
│       ├── Composition/
│       ├── Controls/
│       ├── Design/
│       ├── Diagnostics/
│       ├── Resources/
│       ├── Services/
│       ├── ViewModels/
│       └── Views/
├── tests/
│   ├── ClaudeUsage.Core.Tests/
│   │   └── Fixtures/
│   ├── ClaudeUsage.Startup.TestApp/
│   ├── ClaudeUsage.Startup.Tests/
│   └── ClaudeUsage.Windows.Tests/
└── tools/
    └── ClaudeUsage.Probe/
```

`ClaudeUsage.Core` must not reference WPF, WinForms, WebView2, registry, or Windows-only UI types. The Windows project owns tray, window, login, notification, startup, file-location, and secret-storage integration. `Composition/` connects the services, the store, and the windows. `ClaudeUsage.Startup` is the packaged login helper that starts the app with `--background`.

### 3.3 Release shape

1. Portable build: self-contained `win-x64` ZIP plus unsigned structural MSIX/App Installer artifacts. **Local packaging, CI validation, checksums, SPDX SBOM, and license notices are implemented; clean-machine validation and any public upload remain pending.**
2. Signed package: signed x64 MSIX with the permanent package identity and HTTPS App Installer update feed.
3. Public release: the exact validated signed candidate, clean install/update/uninstall evidence, and Windows download added to the website.

Do not block local functional validation on MSIX signing, but never publish the unsigned structural MSIX produced by ordinary CI. The release workflow creates a signed candidate behind the `windows-signing` environment and publishes that exact artifact only after a separate `windows-production-release` approval.

## 4. macOS source-of-truth map

Read these files before changing each subsystem. Preserve behavior, not Swift syntax.

| Concern | macOS source of truth | Windows responsibility |
|---|---|---|
| Claude response normalization, including Fable | `Sources/ClaudeUsage/Models/UsageData.swift` | Parser and fixtures in `ClaudeUsage.Core` |
| Claude organization and usage requests | `Sources/ClaudeUsage/Services/UsageService.swift` | `HttpClient` service with the same request sequence |
| Claude login and cookie capture | `Sources/ClaudeUsage/Services/LoginWindowController.swift` | WebView2 login window and cookie manager |
| Browser session connection | `BrowserSession.swift`, `BrowserSessionImporter.swift`, and `BrowserConnectionForm.swift` | Firefox after consent, or manual entry; no Chrome, Edge, or Brave |
| Claude cookie storage | `Sources/ClaudeUsage/Services/CookieStore.swift` | DPAPI-protected current-user storage |
| Gemini usage and reconnection | `GeminiUsageService.swift`, `GeminiSessionRecovery.swift`, and `docs/GEMINI_APPS.md` | Same request and approval rules; own sign-in window, Firefox, or manual entry |
| Codex app-server process/RPC | `Sources/ClaudeUsage/Services/CodexAppServerUsageService.swift` | Redirected `codex.exe app-server` process |
| Codex normalized counters | `Sources/ClaudeUsage/Models/OpenAIUsageData.swift` | Models and dynamic counter construction |
| Independent provider state and refresh | `Sources/ClaudeUsage/Services/UsageViewModel.swift` | `UsageStore` for state, `UsageRefresher` for fetching |
| Claude Code local token total | `Sources/ClaudeUsage/Services/ClaudeLocalTokenUsageService.swift` | Scan `projects\**\*.jsonl` below `CLAUDE_CONFIG_DIR` or `%USERPROFILE%\.claude` |
| Token cost estimate | `TokenCostEstimate.swift`, `CodexLocalCostService.swift`, and `docs/TOKEN_COST_ESTIMATES.md` | Same prices and coverage rules; Codex logs below `CODEX_HOME` or `%USERPROFILE%\.codex` |
| History, trend, and companion mood | `Sources/ClaudeUsage/Models/UsageHistory.swift` and `UsageHistoryStore.swift` | Preserve cadence, retention, and thresholds |
| Companion catalog | `docs/COMPANION_CATALOG.md` and `docs/MIMO_BEHAVIOR_SPEC.md` | Shared state machine and WPF drawings |
| Codex Pet | `Sources/ClaudeUsage/Services/CodexPetStore.swift` | Read the locally selected pet and its image sheet |
| Notifications and update checks | `UsageNotifications.swift` and `UpdateChecker.swift` | Windows notifications; GitHub releases named `windows-v*` |
| Privacy and provider constraints | `docs/USAGE_HISTORY_AND_POLICY.md` | Keep Windows README and installer disclosure aligned |
| Widget layouts | `Sources/ClaudeUsage/Views/WidgetView.swift` | WPF windows and layout controls |
| Themes and usage colors | `DesignSystem.swift` and `ThemeStore.swift` | `Design/DesignTokens.cs` |
| Settings defaults | `AppSettings.swift` and `Localization.swift` | Versioned local settings JSON and `Resources/Localization/strings.json` |
| Rendering regression coverage | `Tests/ClaudeUsageTests/WidgetLayoutTests.swift` | WPF screenshot/layout tests where practical |
| Parser and history coverage | `Tests/ClaudeUsageTests/*.swift` | Equivalent xUnit tests |

## 5. Behavioral contracts that must not drift

### 5.1 Provider state and refresh

- Claude, Codex, and Gemini load independently.
- Refresh immediately at startup, then 60 seconds after each complete refresh ends.
- Manual refresh cancels or supersedes the prior refresh safely; the timer skips its turn instead.
- Fetch the visible services concurrently and never fetch a hidden one. At least one service stays visible, and Gemini is hidden by default.
- A transient failure must retain a previously loaded snapshot.
- Claude authentication failure clears only the Claude session and returns Claude to `NeedsLogin`.
- Codex failure must not hide or reset Claude data.
- Gemini waits five minutes after a 429 response and 15 minutes after a failed automatic reconnection.
- Do not show `0%` when a source is unavailable; show an unavailable or sign-in state.
- Local Claude Code and Codex log scanning is performed only when history is enabled, only for visible services, and at most every five minutes.

`UsageRefresher` fetches and writes to `UsageStore`, which every surface reads. The state of one service:

```csharp
public enum ProviderStatus
{
    NeedsLogin,
    Unavailable,
    Loading,
    Loaded,
    Reconnecting,
    Stale,
    Error
}
```

`Reconnecting` and `Stale` are used only by Gemini, which keeps showing its last reading marked as older. Claude and Codex stay `Loaded` with the last good reading during a short outage.

### 5.2 Claude quota source and parsing

Request sequence:

1. `GET https://claude.ai/api/organizations`
2. Select the organization named by the session's `lastActiveOrg` cookie, else the first one with the `chat` capability, else the first one.
3. `GET https://claude.ai/api/organizations/{organizationId}/usage`
4. Send the user's Claude cookie string, `Referer: https://claude.ai/`, JSON accept headers, and a desktop Edge user agent.
5. Treat 401 and 403 as an expired Claude session.

Important parser rules:

- Base fields are `five_hour` and `seven_day`. Both are optional: Ultra accounts have no session window, and `{}` is an account without limits.
- Known optional fields include Sonnet, Opus, Omelette/Claude Design, and Fable. Sonnet and Opus limits are parsed but neither shown nor recorded.
- `seven_day_breakdown` is the service mix of the weekly usage. It is never a limit and never counts toward pressure.
- Fable was proven to arrive inside nested `limits`, identified by values such as `scope.model.display_name = Fable`; it is not reliably a top-level `seven_day_fable` field.
- A Fable reset follows the weekly reset when a trustworthy weekly reset is present.
- An ordinary window counts only with a numeric `utilization`. Only the nested Fable search also accepts keys such as `used_percent`, `percentage`, and `percent`.
- Top-level `utilization` values are already percentages: 1 means 1%. Only values the nested Fable search finds are multiplied by 100 when they are in `[0, 1]`, and never those of a valid `seven_day_fable` window.
- Reject five-hour candidates while selecting a Fable weekly candidate.
- Preserve unknown `seven_day_*` counters rather than dropping them.
- Never substitute the five-hour percentage for a missing model percentage.

A parser change is complete only when a redacted fixture demonstrates the changed payload shape.

### 5.3 Codex app-server contract

Codex needs an installed desktop app or CLI that is signed in with a ChatGPT account.

The ChatGPT/Codex GUI does not need to stay open. ClaudeUsage launches a short-lived local app-server process for each refresh.

Executable discovery order:

1. A user-selected executable path saved in settings and revalidated on use. While it is usable, it is the only candidate.
2. The installed Microsoft Store Codex package, located through Windows package APIs.
3. The per-user desktop installations below `%LOCALAPPDATA%\OpenAI\Codex\bin` and `%LOCALAPPDATA%\Programs\OpenAI\Codex`, newest file first.
4. `%USERPROFILE%\.local\bin`, the folders on `PATH`, and the global npm folder.

The next candidate is tried only when one cannot run.

Do not recursively scan `C:\Program Files\WindowsApps`; it is protected and versioned. Do not hardcode one Store package version path.

Start the process with:

- executable: resolved `codex.exe`
- arguments: `app-server`
- `UseShellExecute = false`
- redirected stdin, stdout, and stderr
- UTF-8 newline-delimited JSON without a byte order mark
- no console window
- 20-second total timeout

RPC sequence, matching the working macOS client:

```json
{"method":"initialize","id":0,"params":{"clientInfo":{"name":"claude_usage","title":"ClaudeUsage","version":"1.0"},"capabilities":{}}}
{"method":"initialized","params":{}}
{"method":"account/rateLimits/read","id":7}
{"method":"account/usage/read","id":8}
```

Rules:

- Wait for the `initialize` response before sending `initialized` and account requests.
- Read stdout one complete line at a time.
- Drain stderr concurrently to prevent process blocking, but never log secrets.
- Require a valid rate-limit response.
- Token activity is optional; a failed or unsupported `account/usage/read` must not discard valid rate limits.
- Terminate the process tree after success, timeout, or cancellation.
- Support `rateLimits` and `rateLimitsByLimitId`.
- Select the standard `codex` limit without assuming dictionary order.
- Convert `windowDurationMins` to seconds and `resetsAt` from Unix seconds.
- Preserve every unknown model-specific limit dynamically.
- Detect code-review limits separately when the normalized identity contains `code_review` or `code review`.
- Hide Codex Spark only at presentation time when the setting is off. Never remove it from fetched data.
- Parse optional `rateLimitResetCredits`, including available count, status, grant time, expiry, title, and description.
- Reset-credit advice is read-only. Never invoke a consume method automatically.
- Do not read `%USERPROFILE%\.codex\auth.json` or copy OpenAI tokens.

The official app-server also provides `account/read` and managed login methods. Those may be used later for a better setup flow; the app reuses an already signed-in Codex installation.

### 5.4 Local token aggregation

Claude Code source:

```text
%CLAUDE_CONFIG_DIR%\projects\**\*.jsonl
%USERPROFILE%\.claude\projects\**\*.jsonl   (when CLAUDE_CONFIG_DIR is not set)
```

For files modified today, process JSONL entries whose top-level timestamp is today and not in the future. Read only:

- `requestId`
- `message.id`
- `message.model`
- `timestamp`
- `message.usage.input_tokens`
- `message.usage.output_tokens`
- `message.usage.cache_creation_input_tokens`
- `message.usage.cache_read_input_tokens`
- `message.usage.cache_creation`, only for the price of cache writes

Deduplicate by `requestId|message.id` and count the largest reading of a message, because a streaming message is logged several times with growing counts. Use the timestamp only when there is no message ID. Numeric strings must be accepted. Do not retain prompts, responses, filenames, project names, or full log entries.

Codex token activity comes only from `account/usage/read` daily buckets. It may lag behind a currently active task. Do not infer quota percentage from token totals.

The Codex cost estimate comes from `token_usage_record` and `turn_context` records in `sessions` and `archived_sessions` below `CODEX_HOME` or `%USERPROFILE%\.codex`. Older running totals (`token_count`) are never priced. The estimate covers today only, is not a bill, and is not stored in the history file.

### 5.5 History and companions

Windows history location:

```text
%LOCALAPPDATA%\ClaudeUsage\usage-history.json
```

Preserve these rules:

- History is off by default.
- Sample every five minutes.
- Force a sample when maximum pressure falls by at least 15 percentage points.
- Retain 14 days and at most 4,200 samples.
- Pressure is the highest visible percentage across Claude and Codex standard/model counters and the Gemini five-hour and weekly limits.
- Trend uses the most recent one-hour segment after the last detected reset.
- A reset remains a refreshed state for 30 minutes.
- The today-token total of a history sample is the sum of the Claude and Codex daily totals and is unknown while either one is missing or hidden. The total on screen covers only the visible services and is marked as partial, pending, or unavailable while one of them is missing. Gemini reports no tokens.
- Deleting history deletes only this file, not Claude Code or Codex logs or Codex account buckets.

Mood thresholds at the default Balanced sensitivity:

| Mood | Rule |
|---|---|
| Refreshed | reset detected and pressure below 60 |
| Tired | pressure at least 90 or pace at least 45 percentage points/hour |
| Sleepy | pressure at least 75 or pace at least 28/hour |
| Focused | pressure at least 50 or pace at least 14/hour |
| Calm | lower connected usage |
| Waiting | no provider usage available |

Character-specific behavior is in `docs/COMPANION_CATALOG.md`; the original action catalogue and speech-bubble priority remain in `docs/MIMO_BEHAVIOR_SPEC.md`.

### 5.6 Settings defaults

Use `%LOCALAPPDATA%\ClaudeUsage\settings.json` with a `schemaVersion` field and atomic writes.

Defaults:

| Setting | Default |
|---|---|
| Visible services | Claude and Codex |
| Floating widget | hidden |
| Always on top | on |
| Appearance | auto |
| Companion enabled | on |
| Selected companion | Mimo |
| Companion sensitivity | balanced |
| Companion animation | automatic |
| Reduced motion | off |
| Usage history | off |
| Widget layout | stacked |
| Separate Claude widget | on |
| Separate Codex widget | on |
| Separate Gemini widget | on |
| Weekly breakdown pinned | off |
| Show Codex Spark | off |
| Usage, reset, and connection alerts | off |
| Automatic update checks | off |
| Start with Windows | off |
| Theme | Daangn |
| Language | Korean when the OS language starts with `ko`, otherwise English |

Do not store Claude or Google cookies in this settings file.

## 6. Platform mapping

| macOS implementation | Windows replacement |
|---|---|
| SwiftUI | WPF XAML + C# |
| `MenuBarExtra` | `System.Windows.Forms.NotifyIcon` hosted by WPF |
| Status item text with the percentages | One number icon per visible service + tooltip + click flyout |
| `NSPanel` | Borderless WPF `Window` with `ShowInTaskbar=false` |
| `.statusBar` panel level | WPF `Topmost` setting |
| `WKWebView` | Microsoft Edge WebView2 WPF control |
| Sessions of Safari and Chromium browsers | Firefox session after consent, or manual entry |
| macOS Keychain | DPAPI `ProtectedData` with `CurrentUser` scope |
| `UserDefaults` | Versioned JSON under `%LOCALAPPDATA%` |
| Application Support | `%LOCALAPPDATA%\ClaudeUsage` |
| Login item | ZIP: optional `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`; MSIX: identity-based `windows.startupTask` plus background launcher |
| Notification Center | Windows notifications |
| `.icns` | Multi-size `.ico` plus PNG assets |
| Service icons and system fonts | Icon of the installed Claude or Codex desktop app, else a bundled service icon; Windows fonts |
| Xcode/XCTest | Visual Studio or `dotnet` + xUnit |
| DMG | Self-contained ZIP; signed MSIX later |

### Notification-area divergence

Windows notification icons do not provide the same inline text surface as a macOS status item. Behavior:

- Show one icon per visible service with its percentage as a number, without the percent sign, above a strip in the service color. `…`, `!`, and `—` stand for loading, failed, and unknown.
- Color the number at the warning and danger levels.
- Tooltip of every icon: all visible services, for example `Claude 37%, Codex 39%`.
- Left-click: open or close the usage flyout next to the taskbar, clamped to the monitor work area.
- Right-click: Open usage, Show/Hide widget, Refresh, Sign in to Claude, Choose Codex executable, Start with Windows, Settings, and Quit.

## 7. Windows implementation record and remaining release work

All product code is integrated. Checked items below describe implemented/reconnaissance work. Unchecked live, visual, clean-machine, signing, and publication items remain acceptance or release gates; they do not indicate that feature code is absent.

### Phase 0: machine and live-source reconnaissance — complete

Goal: prove the target machine can build WPF and launch a signed-in Codex app-server before writing product UI.

- [x] Clone this repository and establish the source baseline.
- [x] Record the baseline commit in the Windows work log.
- [x] Verify a Windows 11 x64 WPF-capable toolchain.
- [x] Install the pinned .NET 10 SDK and verify the CLI/runtime.
- [x] Verify the WebView2 Runtime is present.
- [x] Locate Codex from an official OpenAI distribution.
- [x] Reuse an official signed-in Codex session.
- [x] Record a redacted Codex version and executable-path category.
- [x] Start `codex app-server` and confirm the initialize/rate-limit sequence returns JSONL.
- [x] Save only redacted fixtures without account identifiers or secrets.
- [x] Confirm the optional Claude Code log location.

Exit criteria:

- WPF hello-world app runs on the target Windows machine.
- `codex app-server` returns either valid rate limits or a clear authentication error.
- No dependency on an open Codex GUI is observed.

### Phase 1: solution and pure core — complete

Goal: establish testable data contracts before desktop plumbing.

- [x] Create `ClaudeUsage.Windows.sln`.
- [x] Add `ClaudeUsage.Core`, `ClaudeUsage.Windows`, and `ClaudeUsage.Core.Tests`.
- [x] Target .NET 10 and enable nullable reference types and warnings.
- [x] Add exact-version WebView2 only to the Windows project.
- [x] Add WPF/WinForms integration for `NotifyIcon` only to the Windows project.
- [x] Port quota-window, organization, Codex limit, reset-credit, token-activity, history, and trend models.
- [x] Port the dynamic Codex counter builder.
- [x] Port Claude `UsageData` normalization, especially nested Fable selection.
- [x] Port parser/history fixture tests to xUnit.
- [x] Add redacted JSON fixtures under `windows/tests/ClaudeUsage.Core.Tests/Fixtures`.

Exit criteria:

- `dotnet test windows/ClaudeUsage.Windows.sln` passes.
- Unknown GPT model names appear without code changes.
- Nested Fable is distinct from five-hour usage and uses the weekly reset.
- Malformed optional model limits do not break standard limits.

### Phase 2: Codex-first vertical slice — complete

Goal: ship one complete, source-backed Windows path before adding Claude login.

- [x] Implement `CodexExecutableLocator` with manual-path, PATH, and supported desktop-install discovery.
- [x] Implement cancellable, line-oriented `CodexAppServerClient`.
- [x] Add bounded timeout and process-tree cleanup.
- [x] Fetch rate limits and optional token activity after initialization.
- [x] Map transient errors without destroying the last good snapshot.
- [x] Build a `UsageRefresher` with a 60-second wait after each refresh and superseding manual refresh.
- [x] Create one number icon per visible service with a shared tooltip.
- [x] Create a click flyout showing plan, five-hour, weekly, dynamic models, reset times, reset credits, and today's Codex tokens.
- [x] Add manual refresh, Settings, widget, and Quit actions.
- [x] Display setup guidance when `codex.exe` is unavailable or signed out.

Exit criteria:

- Values match the same account's `chatgpt.com/#settings/Usage` or Codex UI at the same observation time, allowing for refresh delay.
- Closing the Codex GUI does not stop refreshes as long as the executable and login session remain available.
- A temporary app-server failure leaves the previous values visible.
- The tray icons are disposed when the app exits.
- A zipped self-contained `win-x64` build runs on a second Windows account/machine used for testing.

The historical Phase 0–2 checkpoint is preserved in `windows/PHASE_0_2_REPORT.md`. Its test count, screenshot, artifact name, and SHA refer only to that checkpoint. Clean-account/machine validation of the current integrated package remains a Phase 6 release gate.

### Phase 3: Claude and Gemini sign-in and quota sources — complete

Goal: add Claude and Gemini without weakening local security or parser resilience.

- [x] Add a dedicated WebView2 login window for `https://claude.ai/login`.
- [x] Use an isolated temporary WebView2 profile/data folder for Claude, not the user's general Edge profile.
- [x] Poll/react to navigation and call `GetCookiesAsync("https://claude.ai")`.
- [x] Accept the session cookie `sessionKey` and, only without it, `__Secure-next-auth.session-token` and `next-auth.session-token`.
- [x] Capture only the recognized root-path session cookies and `lastActiveOrg` whose domain is exactly `claude.ai` or `.claude.ai`.
- [x] Encrypt the final cookie header using DPAPI `CurrentUser` scope.
- [x] Clear browsing data and remove the temporary profile immediately or on a later cleanup attempt if files remain locked.
- [x] Avoid logging cookie values or raw provider payloads.
- [x] Add login, logout, and login-data cleanup paths.
- [x] Port organization and usage HTTP requests.
- [x] Apply the tolerant dynamic parser and last-good-state behavior.
- [x] Let the user hide each service under Settings > Services; a hidden service is not fetched.
- [x] Connect a Firefox session after consent or a session entered by hand, and check it with one real request before it replaces the saved one.
- [x] Connect Gemini through the app's own sign-in window, Firefox, or manual entry, with separately approved automatic reconnection.

Exit criteria:

- Fresh login, restart, refresh, session expiry, logout, and relogin all work.
- Claude five-hour, weekly, Fable, and other model values match the source response.
- An expired Claude session does not affect Codex.
- Gemini connect, automatic reconnection, and disconnect work, and disconnect removes the session, the approval, and the sign-in profile.
- No plaintext cookie is present in settings, logs, crash reports, or package output.

### Phase 4: widget and settings parity — feature implementation complete

Goal: reproduce the established workflows with Windows-native behavior.

- [x] Build the combined tray flyout with independent Claude/Codex/Gemini states.
- [x] Build a movable floating widget with `ShowInTaskbar=false` and optional `Topmost`.
- [x] Add stacked layout at 240 logical pixels wide.
- [x] Add horizontal layout at 480 logical pixels for up to two services and 716 for three.
- [x] Add paged layout with stable dimensions while switching providers.
- [x] Add separate Claude, Codex, and Gemini windows.
- [x] Save each window position and clamp it to the current monitor work area.
- [ ] Test taskbars on bottom, top, left, and right.
- [ ] Test 100%, 125%, 150%, and 200% display scaling.
- [x] Add the Daangn, Toss, Hybrid, Donut, Halo, and Aura themes.
- [x] Add light, dark, and system appearance.
- [x] Port Korean and English strings into `strings.json`, with Windows-only texts in WPF resource dictionaries.
- [x] Add Spark visibility and the Windows settings defaults.

Exit criteria:

- No text clipping at stress-case model names and reset values.
- Switching layout never moves quota gauges or the selected companion as a side effect.
- Separate service windows persist independent positions.
- Flyout and widget remain fully inside the active monitor.
- Keyboard navigation and screen-reader labels cover every actionable control.

### Phase 5: companions and optional history — complete

Goal: restore companion behavior after data and layout contracts are stable.

- [x] Port history persistence, trend calculations, mood resolution, and tests.
- [x] Implement a fixed-footprint `CompanionControl` using WPF shapes/canvas.
- [x] Keep quota UI geometry independent from companion pose changes.
- [x] Add persisted selection for Mimo, Lumi, Kumo, Dot, Navi, Bori, Muru, Tori, Pico, and Codex Pet.
- [x] Implement reduced-motion pose behavior.
- [x] Port the mood titles, messages, and detail lines.
- [x] Limit the companion message to a fixed number of lines.
- [x] Keep reset credits read-only; no consume command is exposed.
- [x] Add opt-in sampling, clear-history behavior, and bilingual privacy text.

Exit criteria:

- Mood thresholds match the existing unit tests.
- Animation changes pose without changing the control footprint.
- Text does not overlap the companion, quota gauges, navigation, or settings.
- Disabling history stops sampling and local Claude Code and Codex log scanning.

### Phase 6: packaging, CI, and release — foundation complete; release gates pending

Goal: produce a reproducible Windows artifact and installation path.

- [x] Add a `windows-latest` GitHub Actions job for restore, test, and package.
- [x] Restrict the current package to `win-x64`; add `win-arm64` only after a real-device test.
- [x] Produce a self-contained ZIP and SHA-256 artifact.
- [x] Add script-driven MSIX/App Installer packaging with pinned Windows SDK tooling.
- [x] Configure templated app identity, icons, display name, capabilities, and explicit user-data retention policy; production identity values remain an external release gate.
- [x] Use an in-app, per-user `HKCU Run` setting for the ZIP.
- [ ] Sign the public installer and verify SmartScreen/install behavior.
- [ ] Verify upgrade and uninstall paths do not delete unrelated Codex/Claude data.
- [x] Add Windows installation, privacy, and data-source wording to both READMEs, the website, Windows README, and release notes.
- [x] Add a manual signed-candidate workflow with distinct `windows-signing` and `windows-production-release` environment gates; public publication defaults off.
- [ ] Validate the current integrated ZIP under a clean Windows account or clean machine.
- [ ] Explicitly authorize and run a public GitHub release with checksums and Windows requirements.

Exit criteria:

- Clean Windows runner builds from a fresh checkout.
- Tests pass before packaging.
- Installer or zip runs without Visual Studio installed.
- Download checksum matches the release asset.
- The Windows release notes identify the required Codex install/login state and the Claude and Gemini endpoint risk.

The release workflow intentionally does not trigger from tag pushes. `workflow_dispatch` plus the boolean confirmation and environment gate prevents an ordinary tag from publishing an unsigned build. This safety mechanism prepares a release path; it is not evidence that a public Windows release has been authorized or published.

## 8. Test and acceptance matrix

The corresponding automated test code and fixtures are present, but this matrix records the final release audit. Leave an item unchecked until it has been rerun against the current integrated tree or manually observed on the target configuration. Do not copy the historical Phase 0–2 test count or ZIP hash as a current result.

### Core automated tests

Checked items passed in the Release test run of 2026-12-24.

- [x] Standard Codex primary/secondary windows map correctly.
- [x] `rateLimitsByLimitId` order does not affect standard-limit selection.
- [x] Unknown GPT names create dynamic five-hour/weekly counters.
- [x] Spark can be hidden without mutating fetched data.
- [ ] Reset-credit available/consumed/expired status is correct.
- [x] Token daily bucket and summary fields map correctly.
- [x] Token endpoint absence does not fail rate limits.
- [x] Nested Fable parses independently and follows the weekly reset.
- [x] Percentage values in 0-1 and 0-100 forms normalize correctly.
- [x] Malformed optional counters do not destroy base usage.
- [x] Claude JSONL tokens deduplicate and ignore prior-day entries.
- [x] Codex request records are priced once and running totals are not priced.
- [x] Gemini responses parse, and missing windows are not shown as zero.
- [x] History cadence, reset segmentation, retention, and moods match Swift tests.

### Live Windows checks

- [ ] Codex installed in PATH.
- [ ] Codex unavailable state.
- [ ] Codex signed-out state.
- [ ] Codex GUI closed while refresh succeeds.
- [ ] Claude fresh login and Google/OAuth popup behavior.
- [ ] Claude 401/403 expiry and relogin.
- [ ] Claude and Gemini connection from a Firefox profile.
- [ ] Gemini sign-in, automatic reconnection, and disconnect.
- [ ] Windows notifications, including the permission request and the test notification.
- [ ] Network offline and recovery.
- [ ] System sleep/wake and clock/time-zone change.
- [ ] Multiple displays and DPI scales.
- [ ] Taskbar auto-hide and non-bottom placement.
- [ ] App restart with persisted settings/window positions.
- [ ] History clear and app uninstall behavior.

### Visual checks

- [ ] 240-pixel stacked widget.
- [ ] Horizontal widget at 480 pixels, and at 716 pixels with three services.
- [ ] Paged provider switching.
- [ ] Separate widgets for two and three services.
- [ ] Korean and English longest strings.
- [ ] Long unknown model names.
- [ ] 0%, 9%, 99%, and 100% gauge labels and tray numbers.
- [ ] Reset time with day/hour/minute variants.
- [ ] Light and dark appearance across all six themes, and a Windows contrast theme.
- [ ] All nine built-in companions and Codex Pet in still, focused, tired, reset, and reduced-motion states.

## 9. Security and policy gates

### Required security behavior

- Encrypt the Claude and Gemini sessions with DPAPI current-user scope.
- Use a temporary WebView2 profile for Claude and clear it after the cookie is transferred to DPAPI storage.
- Keep the Gemini sign-in profile only while automatic reconnection through it is approved.
- Read another browser's session only from Firefox, only after consent, and delete the private copy of its cookie file after reading.
- Keep OpenAI authentication owned by Codex.
- Never log cookies, access tokens, full RPC responses, or full Claude responses in release builds.
- Redact organization/account identifiers from fixtures.
- Use atomic file writes for settings and history.
- Validate any user-selected executable before launch.
- Quote paths through `ProcessStartInfo.ArgumentList`; do not build a shell command string.
- Use HTTPS only for network requests.

### Distribution gate

OpenAI usage must remain on documented Codex app-server methods. Do not restore the removed private `wham/usage` request and do not scrape the ChatGPT Usage page. The cost estimate reads only local Codex logs.

Claude quota retrieval still uses an undocumented authenticated claude.ai endpoint, and Gemini usage depends on the signed-in web session rather than an official external API. Before public or commercial Windows distribution:

1. Re-read `docs/USAGE_HISTORY_AND_POLICY.md`.
2. Re-check current Anthropic and Google terms.
3. Prefer written permission or a documented supported quota interface.
4. Keep Codex-only and local-history features able to ship independently if Claude or Gemini web access must be disabled.

## 10. Known Windows risks

| Risk | Mitigation |
|---|---|
| Store-installed `codex.exe` lives under a protected, versioned path | Look it up through package APIs on every use; refuse saved `WindowsApps` paths; never hardcode a version directory |
| App-server payload changes | Redacted live fixture, tolerant optional fields, dynamic model parsing |
| WebView2 OAuth opens a popup | Open `NewWindowRequested` in an owned child window with the same profile |
| Cookie accidentally appears in logs | Log only operation names and exception types; never log raw responses |
| Transparent WPF window has DPI/performance quirks | Test every target scale; animate fixed subparts only; honor Reduce Motion |
| Tray flyout opens off-screen | Position against current monitor work area and taskbar orientation |
| Windows hides notification icons | Keep tooltip/context menu robust; document how to pin the icons |
| Unsigned ZIP triggers SmartScreen warnings | Disclose it with the ZIP; manual confirmation/environment-gated workflow for signed releases |
| Daily Codex tokens lag active work | Treat token totals as supporting information, never a quota substitute |
| Claude or Gemini endpoint or policy changes | Each service can be hidden; preserve Codex-only operation |

## 11. Public-release definition of done

Feature integration is complete. A public Windows release is complete only when all of the following are true:

- A clean Windows machine can install or unpack and launch the app.
- Claude, Codex, and Gemini states are independent.
- Live values and reset times have been compared against the source account.
- Dynamic Fable/GPT model counters do not require model-name code changes.
- Codex works with its GUI closed.
- Four widget layouts and independent positions are stable across DPI changes.
- The selected companion does not move the quota UI or resize its footprint during animation.
- History remains opt-in, local, bounded, and deletable.
- No sensitive material is present in logs, settings, fixtures, or release artifacts.
- Automated tests and Windows visual checks pass.
- The release artifact has a published checksum and installation disclosure.
- README, website, and release notes explain Windows requirements and data sources.

## 12. What the Windows agent should report after verification or release work

Use this structure for the next clean-machine, signing, or publication handback. Report test totals and artifact hashes only from commands run against the current integrated tree:

```text
Phase completed:
Commit:
Windows version and architecture:
Codex version and resolved executable path category (PATH/manual/Store; do not expose username):
What works:
What remains:
Tests run and result:
Screenshots/artifacts:
Payload differences discovered:
Security/privacy notes:
Blocking decision needed from the user:
```

## 13. Primary references

- [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy) - .NET 10 is the current active LTS baseline at handoff time.
- [WPF overview](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview/) - Windows desktop UI framework.
- [WPF windows](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/windows/) - window sizing and lifecycle.
- [WebView2 in WPF](https://learn.microsoft.com/en-us/microsoft-edge/webview2/get-started/wpf) - embedded Claude and Gemini sign-in.
- [WebView2 cookie manager](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2cookiemanager.getcookiesasync) - Claude and Gemini cookie retrieval.
- [NotifyIcon](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.notifyicon) - Windows notification-area integration.
- [Windows DPAPI / ProtectedData](https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection) - current-user cookie protection.
- [MSIX desktop packaging](https://learn.microsoft.com/en-us/windows/msix/package/packaging-uwp-apps) - installer packaging path.
- [Codex repository and Windows install](https://github.com/openai/codex) - official Codex CLI distribution.
- [Codex app-server protocol](https://github.com/openai/codex/blob/main/codex-rs/app-server/README.md) - JSONL transport and account methods.
