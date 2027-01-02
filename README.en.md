<div align="right">
  <a href="README.md">🇰🇷 한국어</a> · <b>🇺🇸 English</b>
</div>

# ClaudeUsage

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/app-icon-dark.png">
    <img src="docs/screenshots/app-icon-light.png" width="120" alt="App Icon">
  </picture>
</p>

<p align="center">
  <b>Claude, Codex and Gemini usage at a glance — macOS menu bar + floating widget</b>
</p>

<p align="center">
  <img alt="macOS" src="https://img.shields.io/badge/macOS-13.0%2B-blue">
  <img alt="SwiftUI" src="https://img.shields.io/badge/SwiftUI-Native-orange">
  <img alt="Universal" src="https://img.shields.io/badge/Universal-Intel%20%2B%20Apple%20Silicon-brightgreen">
  <img alt="Size" src="https://img.shields.io/badge/dmg-6.5MB-blueviolet">
</p>

<p align="center">
  <b>👉 <a href="https://jaewoo4200.github.io/ClaudeUsage/">Website</a> · <a href="https://github.com/jaewoo4200/ClaudeUsage/releases/download/v1.8.3/ClaudeUsage-1.8.3.dmg">Download v1.8.3</a> · <a href="#-read-before-first-launch">First-launch guide</a></b>
</p>

---

## ✨ What is Claude Usage?

A native macOS app that shows **Claude, ChatGPT/Codex and Gemini web/app subscription usage** through a menu bar item and a floating widget. It displays the session, weekly, and model limits each server provides. Accounts without a session limit, such as verified Ultra accounts, show only their available quotas.

- 🤖 **Claude + Codex + Gemini**: Fetches enabled providers independently; Gemini is optional
- 🪟 **4 widget layouts**: Choose stacked, wide, arrow-switched pages, or independent provider widgets
- **Claude weekly breakdown**: A composition bar showing the share used in Claude Code, chats, Cowork, and other services
- 🧭 **Future model support**: Displays server-provided model limits without hardcoded names; GPT-5.3-Codex-Spark is hidden by default and optional
- 🧡 **Nine selectable companions**: Pick Mimo, Lumi, Kumo, Dot, Navi, Bori, Muru, Tori, or Pico and adjust sensitivity and animation
- 📈 **Local usage charts**: Optionally keep five-minute samples on this Mac for 14 days and inspect them by time range and provider
- 🪶 **Adaptive native animation**: Uses a low update cadence while calm and stops rendering when the floating widget is hidden
- 🎨 **6 themes**: Keep the original Daangn / Toss / Hybrid styles and saved selections, plus Donut / Halo Bar / Aura.
- 🌏 **Multilingual**: Korean / English — toggle instantly
- 🔄 **60-second wait after each complete refresh** plus manual refresh
- 🌑 **Dark mode** — follows system appearance
- 💻 **Universal Binary** (Intel + Apple Silicon)

### Ultra and Available Limits (1.7.2)

- Legacy Max 20x and new Ultra identifiers display as **Ultra**.
- Missing five-hour windows no longer become synthetic `0%` rows. All themes, widgets, and the dropdown follow the next server refresh when a window disappears or returns.
- The menu bar uses session usage when available, otherwise weekly usage. If neither is available it shows `—`; a real `0%` reading is preserved.
- Weekly/Fable quotas and server reset times remain unchanged. Ultra accounts with a temporary session limit still display it, consistent with [Anthropic's official guidance](https://support.claude.com/en/articles/17728952-what-is-the-ultra-plan).

### Weekly Breakdown (v1.6.0)

The server's `seven_day_breakdown` appears as usage composition. If weekly utilization is 35% and Code accounts for 90%, Code represents 90% of the weekly usage consumed. It does not mean a separate Code quota is 90% used.

- Horizontal: Claude limits on the upper left; Codex limits and a clearly labeled **Claude weekly breakdown** on the upper right. Mimo and the combined summary share the bottom row. With the pet disabled, the summary uses two columns.
- Stacked, separate Claude, and paged widgets: A compact composition bar and legend follow Claude's limits. The Codex-only widget does not show Claude's breakdown.
- Menu bar dropdown: Hover over Claude's weekly row or click **Mix** to expand its composition.
- Widgets: Hover over Claude's weekly row or the breakdown heading. Details open **below Codex in horizontal mode**, or below Claude's limits in stacked, paged, and Claude-only modes. They stay open while the pointer is within the widget. The pin button keeps them expanded after the pointer leaves and across app restarts; click again to unpin.
- All six themes support Korean and English. Classic themes retain their original layouts; the three new gauge themes share the same metric-row height.

This is the account's current weekly composition, separate from this Mac's local token total. It updates with server snapshots and is excluded from quota gauges and Mimo's peak usage. Incorrect `Breakdown 0%` counters from older versions are filtered when reading history. Composition snapshots are not additionally stored in the local history file.

The Codex responses used by this integration provide quota utilization and account-level daily token totals, but no Claude-style service composition (checked September 17, 2026). Separate quota percentages, such as Spark's, are not shares of total usage and are never combined into a composition chart. [Official OpenAI App Server documentation](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt)

## 📸 Screenshots

### macOS 1.8.3: Lower CPU usage after a refresh

Fixed a refresh icon that could keep animating after a quota refresh finished or the dropdown closed. Automatic and manual refreshes and Mimo animation are unchanged. [1.8.3 release notes](docs/releases/v1.8.3.md)

### macOS 1.8.2: Lower widget and dropdown CPU usage

Hidden widgets and dropdowns pause countdowns and animations and resume at the current time when shown. Mimo keeps moving while visible, and provider polling is unchanged. Claude Code and Codex token and cost scans reuse results for unchanged local files. [1.8.2 release notes](docs/releases/v1.8.2.md)

### macOS 1.8.1: Claude reset countdown fix

When Claude sends a reset time without fractional seconds, the menu and widgets now show the weekly and Fable countdowns instead of `–`. Missing timestamps are not estimated. [1.8.1 release notes](docs/releases/v1.8.1.md)

### macOS 1.8.0: Gemini, Browser Connection and Local Cost Estimates

<p align="center">
  <img src="docs/assets/releases/1.8.0/widget-horizontal-daangn-en.png" width="900" alt="Three-provider horizontal widget with Claude, Codex and Gemini demo quotas">
</p>
<p align="center">
  <img src="docs/assets/releases/1.8.0/widget-gemini-donut-en.png" width="240" alt="Standalone Gemini widget in the Donut theme">
  <img src="docs/assets/releases/1.8.0/history-cost-en.png" width="500" alt="Demo usage history with today's local Claude Code and Codex API-rate estimate">
</p>

> Actual app views rendered with **demo data**, not personal accounts or credentials. All six themes and four layouts remain available. Mimo keeps moving with lower rendering overhead. Costs cover available local records at reference API prices, not subscription bills. [1.8.0 release notes](docs/releases/v1.8.0.md)

### macOS 1.7.2: Ultra and Actual Account Limits

<p align="center">
  <img src="docs/assets/releases/1.7.2/widget-horizontal-daangn-en.png" width="720" alt="1.7.2 horizontal widget showing Ultra weekly usage at 88%, Fable at 64%, and Codex quotas">
</p>
<p align="center">
  <img src="docs/assets/releases/1.7.2/widget-paged-donut-en.png" width="260" alt="Donut paged widget with weekly and Fable quotas and no synthetic session row">
</p>

> Actual app views rendered with **demo data**, not personal account data. 88% and 64% are examples, not hardcoded readings. All six themes and four layouts follow the available quotas. This release also includes native widget dragging, a top-right minus button to hide each widget, stopped rendering for hidden widgets, and Settings icon fixes. [Full release notes](docs/releases/v1.7.2.md)

### macOS 1.7.1: New app icon and a real reset notification

The three-row Halo gauge icon comes from [@jwoo5377](https://github.com/jwoo5377)'s [PR #4](https://github.com/jaewoo4200/ClaudeUsage/pull/4). The app uses the dark icon; this README switches between light/dark previews with the page's color scheme. Automatic macOS app-icon appearance switching is not included.

<p align="center">
  <img src="docs/assets/releases/1.7.1/notification-reset-ko.png" width="724" alt="A real macOS Notification Center message from Codex: the 7-day usage limit has reset.">
</p>

> A **real notification received with 1.7.0**, shared by the user for publication. It still shows the previous orange icon because it predates this update. Opt-in usage warnings and server-confirmed reset notifications are unchanged in 1.7.1.

### macOS 1.7.0: Six themes, pinned breakdown, and notifications

<p align="center">
  <img src="docs/assets/releases/1.7.0/widget-horizontal-daangn-en.png" width="720" alt="1.7.0 horizontal widget with the pinned weekly breakdown below Codex">
</p>
<p align="center">
  <img src="docs/assets/releases/1.7.0/breakdown-daangn-en.png" width="340" alt="Claude weekly usage by service">
  <img src="docs/assets/releases/1.7.0/settings-notifications-en.png" width="420" alt="Notification permission and test controls">
</p>

> These are real app views rendered with demo data, without personal accounts, conversation content, or credentials.

### Menu bar label

<p align="center">
  <img src="docs/screenshots/menubar.png" width="200" alt="Menu Bar">
</p>

> The menu bar shows the Claude icon and percentage alongside the Codex icon and percentage. Each provider refreshes independently.

### Dropdown (3 classic themes, plus Donut / Halo Bar / Aura)

<table>
  <tr>
    <td align="center"><b>🥕 Daangn</b></td>
    <td align="center"><b>💙 Toss</b></td>
    <td align="center"><b>✨ Hybrid</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/dropdown-daangn-en.png" width="300"></td>
    <td><img src="docs/assets/releases/1.7.0/dropdown-toss-en.png" width="300"></td>
    <td><img src="docs/assets/releases/1.7.0/dropdown-hybrid-en.png" width="300"></td>
  </tr>
</table>

### Floating widget (classic themes)

<table>
  <tr>
    <td align="center"><b>🥕 Daangn</b></td>
    <td align="center"><b>💙 Toss</b></td>
    <td align="center"><b>✨ Hybrid</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/widget-paged-daangn-en.png" width="220"></td>
    <td><img src="docs/assets/releases/1.7.0/widget-paged-toss-en.png" width="220"></td>
    <td><img src="docs/assets/releases/1.7.0/widget-paged-hybrid-en.png" width="220"></td>
  </tr>
</table>

### Multilingual — Korean / English

<table>
  <tr>
    <td align="center"><b>🇰🇷 Korean</b></td>
    <td align="center"><b>🇺🇸 English</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/dropdown-daangn-ko.png" width="300"></td>
    <td><img src="docs/assets/releases/1.7.0/dropdown-daangn-en.png" width="300"></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/widget-paged-daangn-ko.png" width="220"></td>
    <td><img src="docs/assets/releases/1.7.0/widget-paged-daangn-en.png" width="220"></td>
  </tr>
</table>

### Settings

<table>
  <tr>
    <td align="center"><b>🇰🇷 Korean</b></td>
    <td align="center"><b>🇺🇸 English</b></td>
  </tr>
  <tr>
    <td><img src="docs/assets/releases/1.7.0/settings-ko.png" width="420"></td>
    <td><img src="docs/assets/releases/1.7.0/settings-en.png" width="420"></td>
  </tr>
</table>

> Layout / separate providers / Spark visibility / theme / companion / local history / language all update live across the app.

### Local usage charts

<p align="center">
  <img src="docs/assets/history-dashboard.png" width="700" alt="24-hour Claude and Codex usage chart">
</p>

> Open the chart from the menu-bar graph icon or **Open usage charts** in Settings, then switch between 1 hour, 24 hours, 7 days, or 14 days and All, Claude, or Codex.

### Nine companions

<p align="center">
  <img src="docs/assets/companion-lineup.png" width="700" alt="Mimo, Lumi, Kumo, Dot, Navi, Bori, Muru, Tori, and Pico companion lineup">
</p>

> All nine companions share the same usage and pace signals, but express them through different poses and props: light, weather, pixels, orbits, a tail, sprouts, wings, or a battery. See the [companion catalog](docs/COMPANION_CATALOG.md) for the full behavior map.

<p align="center">
  <img src="docs/assets/settings-mimo.png" width="420" alt="Nine companion choices with sensitivity and animation settings">
</p>

## 🚀 Installation (Users)

1. Download [ClaudeUsage-1.8.3.dmg](https://github.com/jaewoo4200/ClaudeUsage/releases/download/v1.8.3/ClaudeUsage-1.8.3.dmg) ([all releases](https://github.com/jaewoo4200/ClaudeUsage/releases))
2. Open the dmg → drag to `Applications`
3. Before launching, please read ⬇️ [**Read before first launch**](#-read-before-first-launch)!

> **Requirement for Codex usage:** ChatGPT/Codex or a compatible Codex executable must be installed, with a valid signed-in Codex session. **The GUI app does not need to stay open.** ClaudeUsage starts a local `codex app-server` process whenever it refreshes.

> **v1.6.3 compatibility patch:** Supports both the new `Contents/Resources/codex-cli/CodexCLI.app/Contents/MacOS/codex` bundle layout and the legacy `Contents/Resources/codex` executable. Apps in `/Applications` and `~/Applications`, plus existing CLI install locations, are checked on each refresh. Update ClaudeUsage if Codex stopped connecting after a desktop app update; there is no need to reset login credentials or usage history. Null reset-credit details no longer fail the entire quota response.

## 🔑 Read before first launch

This app uses **ad-hoc bundle signing**, not **Apple Developer ID signing or notarization**. macOS may show security warnings. Verify the official release source and attached SHA-256 before deciding to open it; a valid signature alone does not establish that an app is safe.

### 1) Bypass "unidentified developer"

Depending on your macOS version:

#### macOS Sonoma (14) or later — recommended

1. Double-click `ClaudeUsage.app` → if you see **"is damaged and can't be opened"**, click **Cancel**
2. Open **System Settings → Privacy & Security**
3. Scroll down → next to **"ClaudeUsage was blocked from use"** click **"Open Anyway"**
4. Confirm the next dialog → **"Open"**

#### macOS Ventura (13) — right-click

1. In Applications, **right-click (Control+click) `ClaudeUsage.app` → "Open"**
2. Confirm dialog → **"Open"** (once only — subsequent launches work normally)

#### Terminal one-liner (works on any version, fastest)

```bash
xattr -dr com.apple.quarantine /Applications/ClaudeUsage.app
```

Removes the macOS quarantine flag (auto-added to downloaded files). After this, normal double-click works.

### 2) Sign in & first fetch

- Click **[C] Sign in** in the menu bar and use **Continue with email** inside the app.
- For Google accounts, choose **Browser sign-in**, a supported browser and its profile. Sign in to claude.ai in that normal browser, return to the app, consent and click **Connect**. Developer Tools are not required for this default flow. Advanced manual entry remains a fallback for your own Claude `sessionKey`; never enter a Google password/token or full cookie header there.
- ClaudeUsage reads only the selected profile after consent and Connect, validates the session with claude.ai and stores it in this Mac's Keychain. Failed validation leaves the existing connection unchanged. Chromium may request Safe Storage Keychain access; Safari may need Full Disk Access. External sign-in does not share the embedded web view's session. Google authentication stays in the normal browser in accordance with [Google's embedded-browser OAuth restriction](https://developers.google.com/identity/protocols/oauth2/policies).
- OpenAI usage connects automatically when Codex or a ChatGPT app with Codex integration is installed and signed in. Its GUI can remain closed.
- Once connected, each provider updates independently ✨

### Gemini Apps (1.8.0)

Enable Gemini in Settings, then choose **Account → Connect Gemini**, a browser/profile and the Google account slot (first account: 0). Sign in at [Gemini Usage Limits](https://gemini.google.com/usage), then consent and Connect. This reads Gemini web/app subscription limits, not CLI, AI Studio, Cloud or Antigravity quotas. Existing themes and layouts are preserved; three enabled services add a third horizontal column.

Optional automatic reconnection has its **own persisted consent**. On confirmed expiry it reimports only the approved browser/profile/store/account slot, validates usage, then saves to Keychain. It never searches other profiles or automatically approves OS prompts. The top manual-connection checkbox resets when the form reopens; that does not revoke saved automatic consent. Browser logout, additional authentication and denied permissions can still require user action. Google cookies are sensitive credentials, not usage-only tokens: use a trusted personal Mac and never share them in chat or issues. Gemini has no token/cost estimate. See [authentication, recovery and limitations](docs/GEMINI_APPS.md).

### Notifications and updates (1.7.0)

Settings has separate, opt-in switches for 70%/90% usage warnings, confirmed resets, and sign-in/connection errors. Enabling notifications requests macOS permission. **Request permission** can request it separately, and **Test notification** requests any necessary permission before submitting a test. If permission was denied, use **Open macOS notification settings** to enable it manually. Request failures include an error code and can be retried. A successful test means macOS accepted the notification, not that a banner appeared: Focus mode and system settings can suppress banners. Each provider/window warns once per threshold; a first observation already above a threshold warns once, and a jump past 90% sends only the higher warning. Hidden providers and disabled Spark counters are excluded.

Reset notifications require a refreshed server snapshot with a new reset time and lower usage, not merely an expired countdown. Resets after a refresh gap of two hours or more are not announced retroactively. Authentication expiry alerts once; other errors alert after three consecutive failed refreshes, and successful refreshes rearm error alerts. Only the last observation/reset time and warning state are retained locally for deduplication, never conversations or credentials.

Update checks need no push server. Manual checks, or opt-in daily checks, query the public [GitHub Releases API](https://docs.github.com/en/rest/releases/releases#get-the-latest-release). A prompt appears only for a newer stable release with its macOS DMG attached. Downloads and installation are user initiated. GitHub receives the connection IP and app-version user agent, not usage data or session credentials.

### Codex pet integration (macOS 1.7.0)

Alongside the nine built-in companions, **Settings → Companion → Codex Pet** follows the pet selected in the local Codex configuration. Existing selections and defaults are preserved. It reads `CODEX_HOME` (default `~/.codex`), v1/v2 PNG/WebP sheets under `pets/*/pet.json` or legacy `avatars/*/avatar.json`, and mood-specific sprite frames. Still mode and Reduce Motion are respected.

New `pet_...` IDs are resolved only when Codex's local migration map points to an existing `custom:...` original. This displays the **local copy**, not a fresh cloud download. Cloud-only pets, removed local originals, and later cloud edits cannot be synchronized through this read-only integration. Built-in sheets are referenced from the installed ChatGPT/Codex app; no personal or proprietary pet images are bundled in ClaudeUsage. No authentication files, browser cookies, or cloud pet API are used. Selection checks run at most every five seconds; decoded sheets and frames are cached, paths and dimensions are bounded, and missing/invalid images show a placeholder.

This Mac integration also prioritizes named Codex quotas and the active Claude organization, honors `CLAUDE_CONFIG_DIR/projects`, and counts the maximum cumulative token usage per streaming Claude message rather than summing repeated snapshots. Local Claude tokens still cover this Mac's available Claude Code logs, not other computers.

The Windows app 1.8.2 has the same features. See [Windows 11 x64](#-windows-11-x64) for the differences from macOS.

## 🔒 Is it safe? Keychain explained

Right after signing in, macOS may show this dialog:

> **"ClaudeUsage wants to access key 'app.claudeusage' in your keychain."**
> *"To allow this, enter the 'login' keychain password."*

### What is this?

When you first sign in, ClaudeUsage saves your **claude.ai session cookies in the macOS Keychain** so you don't have to re-login every time. macOS asks for permission when an **unsigned app accesses Keychain for the first time** — this is standard behavior.

### Why is it safe?

- 🔓 **Open source**: [The entire code is on GitHub](https://github.com/jaewoo4200/ClaudeUsage/tree/main/Sources/ClaudeUsage). Keychain code lives in [CookieStore.swift](https://github.com/jaewoo4200/ClaudeUsage/blob/main/Sources/ClaudeUsage/Services/CookieStore.swift) — about 28 lines.
- 🍪 **Your cookies, your Mac only**: claude.ai cookies are stored only in your local Keychain (no iCloud backup — `AfterFirstUnlockThisDeviceOnly` is set).
- 🌐 **No external transmission**: Cookies are used **only** for `claude.ai` API calls. No analytics, telemetry, or third-party servers.
- 🔐 **We don't see your password**: You log in on claude.ai's official page directly — the app never displays a password form itself.

### How is the OpenAI session handled?

- ClaudeUsage uses the local `codex app-server` interface from an installed ChatGPT/Codex app or compatible Codex executable. It starts that process itself when refreshing, so the ChatGPT/Codex GUI does not need to stay open. It does not read the OpenAI token file directly or store a copy.
- It calls only `account/rateLimits/read` and `account/usage/read`. No additional login window or token copy is required.
- If Codex/ChatGPT is unavailable or its session expires, Claude remains available and only the OpenAI section shows a connection prompt.

### Where does each usage number actually come from?

`Local interface` does not mean reading local conversation logs. ClaudeUsage asks a Codex process running on this Mac, and that process returns server-backed snapshots for the signed-in ChatGPT account.

| Displayed value | Data source | Reads conversation logs directly |
|---|---|---|
| Claude 5-hour, weekly, and model limits | claude.ai usage request authenticated with the user's Keychain session | No |
| Claude Code daily tokens and trend | Timestamp and numeric usage fields from `~/.claude/projects/**/*.jsonl` on this Mac | Yes, only local Claude Code records |
| Codex 5-hour, weekly, and model limits | `account/rateLimits/read` through the `codex app-server` bundled with ChatGPT/Codex | No |
| Codex daily tokens and trend | Account-level daily buckets returned by `account/usage/read` | No |
| Companion 14-day history | Opt-in `usage-history.json` written by ClaudeUsage | ClaudeUsage's own file |

ClaudeUsage does not read regular ChatGPT conversations or ChatGPT Classic history. The optional local cost scanner aggregates model and per-request usage metadata in Codex logs without retaining conversation content. Quota lookup uses the current ChatGPT app with Codex integration, a standalone Codex app, or a compatible signed-in Codex executable.

### Today's token status (v1.6.2)

- A combined total requires today's values from both providers. Two reported zeros remain `0`; missing daily data shows `Pending`, and a positive total from only one provider shows `Partial 2.9M`. `M` means one million tokens, not lifetime usage substituted for today.
- Click **Tokens today** in the horizontal widget or the **sum** icon in the menu-bar dropdown for exact provider counts and pending, disabled, or unavailable states. Claude counts local Claude Code logs, including cached input; Codex uses account-level server totals.
- Only the server bucket matching the Mac's current calendar date counts as today. Older buckets are shown separately with their original dates. Reporting delays or server timezone differences can make token totals update at a different time from quota gauges.
- Previous-day Claude cache values expire at local midnight. Hourly token changes require the same providers to remain available throughout the interval, so a newly delivered daily total is not mistaken for a burst of activity. These are changes in reported counts, not exact event-time token usage.

### Estimated token cost today (1.8.0)

The **Today's token details** popover and **Usage history** dashboard include Codex and Claude Code estimates in USD without enlarging the existing widgets. The dashboard respects its provider filter, but costs always cover **today**, independently of the chart's time range. Past costs were not stored, so a historical cost chart is not available. This is a **Standard API-rate comparison, not a subscription bill**. Unlike Codex's account-level daily token total, the estimate covers only available local logs on this Mac.

Local history must be enabled. Visible providers are scanned at most every five minutes: Claude's `CLAUDE_CONFIG_DIR/projects` or `~/.claude/projects`, and Codex's `CODEX_HOME` or `~/.codex` (`sessions` and `archived_sessions`). Existing logs can be read without keeping the source app open. Only known models and complete per-request token categories are priced. Unknown models, ambiguous cache-write lifetimes, and legacy Codex cumulative events are excluded, not treated as free usage. No priced records means `—`, not `$0`.

Other devices, cloud sessions, Gemini, speed/region premiums, and tool charges are excluded. Local midnight expires the previous day's result. Prices are bundled, checked on **2026-11-24**. See [calculation and coverage](docs/TOKEN_COST_ESTIMATES.md).

### What does companion history store?

All three providers wait **60 seconds after the complete refresh finishes** before the next automatic fetch. Manual refresh and connecting a provider can fetch sooner. Local token/cost scans and history samples use a five-minute interval (reset detection can record sooner). Display countdowns update separately without network requests. Hidden providers do not fetch; Gemini HTTP 429 backs off for five minutes. See [performance, Codex HTTP alternatives, mobile and Rust assessment](docs/PERFORMANCE_AND_PORTABILITY.md).

Build 36 fixes a live-reproduced case where a denied usage RPC and an unauthenticated sibling viewer RPC arrived together. Earlier builds misclassified this as a response change and skipped automatic recovery. After installing the fix, the test app reused existing consent to reimport, validate and save the browser session automatically. Permission errors alone still do not trigger recovery, and valid usage takes precedence. This confirms recovery for the reproduced incident, not multi-day or sleep/wake reliability. See [cause and verification scope](docs/GEMINI_APPS.md#mixed-authentication-failure-build-36-2026-11-27).

Development build 34 retains existing Gemini recovery consent when reconnecting the same approved profile/account, without transferring permission to a different source or manual entry. A Keychain read failure is no longer treated as a missing connection; it preserves cached usage and retries on the next poll. The status popover and connection window show the last automatic attempt's timestamp and allowlisted outcome, without recording credentials, response bodies, or account identities. The overnight stall reported on November 26 cannot be conclusively diagnosed from the old build's records; these changes do not establish long-term real-account reliability.

Build 35 labels the top checkbox **This manual connection** (one-time consent) separately from **Automatic reconnection** (persisted opt-in). Reopening the form resets only the former; leaving it unchecked does not revoke existing recovery permission. Sanitized diagnostics now also cover Keychain and request failures before automatic recovery begins. This closes an evidence gap, not a confirmed fix for the recurring manual-reconnect incident reported on November 27.

Gemini's imported session persists in Keychain. Since development build 28, validated usage responses can renew allowed authentication cookies. Development build 30 adds a **separate optional consent checkbox** when connecting: only confirmed expiry can reread the exact selected browser/profile/store and Google account number. Existing connections and manual cookie entry do not opt in automatically. A fresh session must pass a usage check before replacing the saved one. There is no fallback profile search or new browser permission prompt; reads have a ten-second wait limit. Since build 32, only unsuccessful recovery retains the fifteen-minute cooldown; a validated, saved success clears it so a later expiry can recover on the normal polling cycle. Revoke in the connection window, or disconnect. Network errors, HTML, 403 and response changes do not trigger a browser read. Account numbers are slots, not stable identities; reconnect after changing the browser's signed-in accounts/order.

Development build 32 keeps the last successful Gemini reading and its timestamp during recovery. Build 33 moves widget feedback into a fixed-size status button next to Gemini: hover for status and last update, or click for error details and any required reconnect action in a popover. Recovery/failure no longer grows the widget when its displayed quota windows are unchanged. The menu dropdown retains its detailed status. Retained numbers are marked as previous usage, never treated as a fresh history sample or notification observation, and removed on disconnect. Missing data never becomes a fabricated zero. No browser extension or additional credential collection was added.

Development build 31 also recognizes Gemini's **HTTP-200 GraphQL authentication errors** when usage is unavailable. Earlier builds misclassified these as response changes and skipped recovery. Recovery still requires the separate consent; available usage takes precedence over auxiliary errors. The parser-to-recovery path is tested with synthetic responses, and the user subsequently reported successful automatic recovery in the installed app. Long-term session retention and build-32 live behavior remain unverified. See [diagnosis and scope](docs/GEMINI_APPS.md#http-200-authentication-fix-build-31-2026-11-25).

The app does not impose a timed logout. Browser sign-out, additional authentication or revoked access can still require manual sign-in. Multi-day use and sleep/wake remain validation gates; a successful recovery or synthetic tests cannot guarantee indefinite login. Claude sessions are also provider-controlled. Recovery metadata contains the selected source and consent timing, not cookies; credentials remain in Keychain.

- History is **off by default** and starts only after the user enables it in Settings.
- Percentages, model-limit names and identifiers, daily token totals, and timestamps are kept for up to 14 days at `~/Library/Application Support/ClaudeUsage/usage-history.json`.
- Starting with v1.4.0, model-specific limit identifiers, display names, and percentages are retained so Fable and future server-provided limits remain separate in charts.
- Prompts, responses, filenames, project names, cookies, and access tokens are not stored. All history can be deleted immediately in Settings.
- Removing or reinstalling the app bundle does not automatically remove this history file. **Clear usage history** deletes only ClaudeUsage's 14-day trend samples; today's token total can appear again because it is recalculated from Claude Code's local logs and Codex account daily buckets.
- See [Usage history, privacy, and provider policy](docs/USAGE_HISTORY_AND_POLICY.md) for data-source and terms details.

### How companions calculate peak pressure

The selected companion's `peak pressure` is **one highest percentage**, not a sum or average:

```text
max(Claude 5-hour, Claude weekly, Claude model limits,
    Codex 5-hour, Codex weekly, visible Codex model limits)
```

When Spark visibility is off, Spark-specific limits are excluded from the calculation. With history enabled, the selected companion also considers the last hour's rate of change.

| Sensitivity | Focused starts | Sleepy starts | Tired starts |
|---|---:|---:|---:|
| Early | 35% or 8%p/h | 70% or 22%p/h | 90% or 40%p/h |
| Balanced (default) | 50% or 14%p/h | 75% or 28%p/h | 90% or 45%p/h |
| Relaxed | 60% or 18%p/h | 82% or 34%p/h | 94% or 52%p/h |

A drop of at least 15 percentage points followed by pressure below 60% produces the Refreshed state for up to 30 minutes. In 1.8.0 development build 29, **Mimo** reuses the existing artwork as textures and animates limbs, eyes and typing hands with Core Animation, without per-frame SwiftUI layout. Auto requests up to 24fps and Lively up to 30fps; macOS determines actual frame delivery. Still, Reduce Motion and hiding the widget remain supported. Other built-in companions retain their existing low-cadence pose updates.

In the same Release/Aura horizontal-widget Focused fixture, average Auto-mode app CPU fell from 10.305% to 2.314%. This is a 12-second UI-only sample with account fetching disabled, not a whole-system power result or a guarantee across Macs. See [measurement conditions and limits](docs/PERFORMANCE_AND_PORTABILITY.md).

**1.8.2:** Each gauge ticks at its next displayed time boundary. A memory-only cache stores parsed usage metadata for up to 128 files and an estimated 8 MiB per provider. Changed files are reparsed. [Measurement conditions and validation](docs/PERFORMANCE_AND_PORTABILITY.md#macos-182)

> **Performance note:** On 2026-07-10, a 12-second horizontal-widget render-path sample on this Mac measured the installed v1.3.2 at about 31% average and 46.4% peak CPU. The v1.4.0 Release UI harness measured 1.5% average and 3.6% peak in Auto/Calm. The latter disabled account synchronization to isolate UI cost, so real usage varies with refresh activity and hardware.

See the [widget performance notes](docs/WIDGET_PERFORMANCE.md) for current measurements and in-development hide/drag improvements. These changes are not yet included in a public release.

### What should you do?

When the dialog appears:

- ✅ **"Always Allow"** (recommended) — Enter your Mac login password once → never asked again
- ⚠️ **"Allow"** — One-time only → asks again on next fetch
- ❌ **"Deny"** — Usage data won't load

> With code signing (Apple Developer ID, $99/year) this dialog wouldn't appear at all. Since this is a free open-source app, the dialog is part of macOS's standard process.

## 🪟 Windows 11 x64

`windows/` contains the **Windows app 1.8.2**, with the same features as macOS 1.8.2. It is a .NET 10 WPF notification-area app that refreshes Claude, Codex, and Gemini independently and presents them in one flyout or floating widgets. It includes stacked, horizontal, paged, and separate layouts; six themes; Korean and English; nine built-in companions and Codex Pet; the Claude weekly breakdown; notifications; update checks; today's token details and cost estimate; and optional 14-day local history. As on macOS, Gemini is off by default.

It differs from macOS in these points:

- One number icon per visible service in the notification area instead of a menu bar label.
- Sessions of Chrome, Edge, and Brave cannot be read because of Windows App-Bound Encryption, and the app does not try to. Sign in through the app's own window, take over a Firefox session after consent, or enter the session by hand.
- Windows fonts, and bundled service icons when no Claude or Codex desktop app icon is found.
- Windows notifications, and **Start with Windows** instead of a macOS login item.

> The Windows build is currently an **unsigned, self-contained ZIP**. The .NET runtime is bundled, but the app's own Claude and Gemini sign-in windows require the Microsoft Edge WebView2 Evergreen Runtime. Only Windows 11 x64 is in the tested release scope; there is no signed installer/MSIX or `win-arm64` release yet.

### Install on Windows

1. If the `windows-v1.8.2` release on [GitHub Releases](https://github.com/jaewoo4200/ClaudeUsage/releases) includes `ClaudeUsage-Windows-1.8.2-win-x64.zip` and its `.zip.sha256` file, download both. If it has not been published yet, use the developer build below.
2. In PowerShell, compare `Get-FileHash .\ClaudeUsage-Windows-*-win-x64.zip -Algorithm SHA256` with the `.sha256` file.
3. Extract the entire ZIP to a folder and run `ClaudeUsage.Windows.exe`. Do not run it from inside the archive. SmartScreen may warn because the ZIP is unsigned.
4. Codex must be signed in through the official app/CLI; run `codex login` if needed. Sign in to Claude from the app's **Sign in to Claude** window. Its **Browser connection** button takes over a Firefox session or accepts a `sessionKey` entered by hand.
5. Connect Gemini under **Settings → Account → Connect Gemini**. Choose the **ClaudeUsage sign-in window** or Firefox, or enter the session by hand.

### Windows data sources and privacy

| Value | Windows source | Local storage/access |
|---|---|---|
| Codex limits and today's tokens | Installed Codex `codex app-server` | Does not read `%USERPROFILE%\.codex\auth.json` or copy its token |
| Claude five-hour, weekly, and model limits | `claude.ai` with the connected Claude session | Claude session cookie header encrypted for the current user with DPAPI at `%LOCALAPPDATA%\ClaudeUsage\claude-session.dat` |
| Gemini five-hour and weekly limits | `gemini.google.com` with the connected Google session | Google sign-in cookies encrypted the same way at `%LOCALAPPDATA%\ClaudeUsage\gemini-session.dat`; the automatic-reconnection approval, the last attempt, and the last refresh failure are kept without cookies in `gemini-connection.json` |
| Local trends and companion state | Numeric usage samples, only after opt-in | `%LOCALAPPDATA%\ClaudeUsage\usage-history.json`, every five minutes, up to 14 days/4,200 samples |
| Today's Claude Code tokens and cost estimate | When history is enabled, timestamp, request and message IDs, model, and numeric usage fields from `%USERPROFILE%\.claude\projects\**\*.jsonl`, or from `projects` below `CLAUDE_CONFIG_DIR` | Does not retain prompts, responses, filenames, or project names |
| Today's Codex cost estimate | When history is enabled, timestamp, turn and response IDs, model, and per-request usage fields from the logs in `sessions` and `archived_sessions` below `CODEX_HOME` or `%USERPROFILE%\.codex` | Does not retain conversation content |

The Claude sign-in profile is created per session under `%TEMP%\ClaudeUsage\WebView2\login-*` and cleanup is attempted when the window closes. The Gemini sign-in profile is created at `%LOCALAPPDATA%\ClaudeUsage\WebView2\gemini` and kept only while automatic reconnection through that sign-in is allowed. A Firefox session is read only after consent and only from the selected profile; a copy of its cookie file exists briefly under `%LOCALAPPDATA%\ClaudeUsage\tmp` and is deleted after reading.

General settings live at `%LOCALAPPDATA%\ClaudeUsage\settings.json`, and the last state that prevents repeated notifications at `notification-state.json`; cookies are not written to either file. History and local log scanning are **off by default and enabled by the same explicit opt-in**.

Update checks query the GitHub Releases API manually or, after opt-in, once a day. They offer only stable `windows-v*` releases with the Windows ZIP attached and never download or install anything.

Claude cloud usage depends on Anthropic's undocumented `claude.ai/api/organizations/.../usage` endpoint, which may change or be restricted without notice. Gemini usage also depends on a web session rather than an official external Google API. Codex-only operation is isolated from both paths.

### Build Windows from source

```powershell
dotnet restore windows/ClaudeUsage.Windows.sln --runtime win-x64 --configfile windows/NuGet.Config
dotnet test windows/ClaudeUsage.Windows.sln -c Release --no-restore
pwsh -File windows/scripts/package.ps1 -Runtime win-x64 -SkipRestore -SkipTests
```

The packaging script writes a self-contained ZIP and SHA-256 file under `windows/artifacts/`. See the [Windows README](windows/README.md) for full run, diagnostic, and privacy details, or the [Windows port handoff](HANDOFF.md) for the design and verification status.

## 🔧 Build (Developers)

### Prerequisites

```bash
# Xcode 15+ and Command Line Tools
sudo xcode-select -s /Applications/Xcode.app/Contents/Developer

# xcodegen (generates .xcodeproj from project.yml)
brew install xcodegen
```

### Build

```bash
git clone https://github.com/jaewoo4200/ClaudeUsage.git
cd ClaudeUsage

# Generate Xcode project
xcodegen

# Open in Xcode, or build via CLI
open ClaudeUsage.xcodeproj
# or
xcodebuild -project ClaudeUsage.xcodeproj -scheme ClaudeUsage build
```

### Package as dmg (Universal Binary)

```bash
./scripts/build-dmg.sh
# → build/ClaudeUsage-1.8.3.dmg (supports Intel + Apple Silicon)
```

### Regenerate icon

```bash
# After editing icon.svg
./scripts/build-icon.sh
# → Sources/ClaudeUsage/Resources/AppIcon.icns
```

## 🏗️ Project Structure

```
ClaudeUsage/
├── project.yml                  # xcodegen definition (project file as code)
├── scripts/
│   ├── icon.svg                 # icon source
│   ├── build-icon.sh            # SVG → .icns
│   └── build-dmg.sh             # Release Universal + dmg
├── Sources/ClaudeUsage/
│   ├── ClaudeUsageApp.swift     # @main + AppDelegate
│   ├── Models/                  # Claude/OpenAI usage response and display models
│   ├── Services/                # auth, API, ViewModel, ThemeStore, AppSettings, LanguageStore, Localization
│   ├── Views/                   # menu bar, widget, settings + design system
│   └── Resources/               # Info.plist, entitlements, AppIcon.icns
└── docs/screenshots/            # README assets
```

## 🛠️ Tech Stack

- **SwiftUI** + AppKit (native macOS)
- **WKWebView** for email sign-in; external-browser Google sign-in with explicit, validated session entry
- **Keychain Services** (secure session cookie storage)
- **Codex app-server JSON-RPC** (documented local usage interface)
- **Local Claude Code JSONL aggregation** (optional token trends; no content retained)
- **URLSession async/await** (usage API calls)
- **NSPanel** (.statusBar level for the widget window)
- **xcodegen** (project file managed as code)

## ⚠️ Known Limitations

| Item | Detail |
|---|---|
| Unofficial API | `claude.ai/api/organizations/.../usage` is undocumented. May break if Anthropic changes it |
| Session expiry | When claude.ai cookies expire, you'll need to sign in again (the app shows a prompt) |
| OpenAI connection | Requires Codex/ChatGPT or a compatible executable with `codex app-server` and a signed-in local session; the GUI may remain closed |
| Token trends | OpenAI daily buckets may lag behind an active task. Claude uses only today's Claude Code logs on this Mac; neither maps 1:1 to quota percentages |
| Single account | One account per provider at a time |
| Code signing | Not signed with Apple Developer ID — first run needs right-click → Open |

## 🗺️ Roadmap

- [x] 🌑 **Dark mode** — added in v1.1.0
- [x] 🤖 **Codex / OpenAI usage** — added in v1.2.0
- [x] 🧡 **Mimo companion + 14-day local trends + 4 widget layouts** — added in v1.3.0
- [x] 📊 **Usage charts + Mimo sensitivity, animation, and performance improvements** — added in v1.4.0
- [x] 🎭 **Nine selectable companions with character-specific state actions** — added in v1.5.0
- [x] 🔔 Usage/reset/connection notifications and opt-in release checks in v1.7.0
- [ ] 📊 90-day+ statistics and data export
- [ ] 👥 Multiple organization accounts
- [ ] 🖥️ macOS Sonoma+ desktop widget (WidgetKit)

Contributions welcome — feel free to open issues or PRs.

## Contributors

- [@jaewoo4200](https://github.com/jaewoo4200): project development and maintenance.
- [@jwoo5377](https://github.com/jwoo5377): Donut / Halo Bar / Aura designs, provider visibility, website/screenshots, and DMG build improvements in [PR #2](https://github.com/jaewoo4200/ClaudeUsage/pull/2), the new app icon in [PR #4](https://github.com/jaewoo4200/ClaudeUsage/pull/4), and the refresh animation fix in [PR #12](https://github.com/jaewoo4200/ClaudeUsage/pull/12). Original authored commits are preserved in the merges.
- A separately supplied AI-usage package informed login, local-pet, and compatibility improvements. Its binaries and personal pet artwork are not redistributed.

## 📜 Disclaimer

This is an **independent open-source project, not affiliated with Anthropic or OpenAI**.

- It calls **undocumented internal APIs** of claude.ai. Behavior may break if these change.
- OpenAI usage now uses only the documented Codex `app-server` interface; the direct private `wham/usage` call has been removed.
- Anthropic's consumer terms restrict automated access without an API key or explicit permission. Review the [policy assessment](docs/USAGE_HISTORY_AND_POLICY.md) before public distribution.
- Use is at your own risk and must comply with Anthropic's [Consumer Terms](https://www.anthropic.com/legal/consumer-terms) and OpenAI's [Terms of Use](https://openai.com/policies/row-terms-of-use/).
- Only your own claude.ai cookies are stored in your local Keychain. No data is transmitted externally.
- "Claude" and related design elements are Anthropic's property. This is a fan-made utility app.

## 🙏 Inspiration / Credits

- Original **Claude Widget** by [ficklestudio26](https://ficklestudio26.blogspot.com/2026/05/mac.html) — referenced for the behavioral patterns of the Electron widget.
- UI inspiration: [Toss](https://toss.im/) / [Daangn](https://www.daangn.com/) — calm, friendly Korean fintech and community-app design languages.
- This project was built with extensive use of **[Claude](https://claude.ai)** and **[Claude Code](https://claude.com/claude-code)**. Analysis, design, SwiftUI code, debugging, icon SVG, localization, and even this README — every stage was assisted by Claude.

## 📄 License

MIT License — fork, modify, and use freely. You are responsible for complying with each service's terms.

---

<p align="center">
  Made with ☕ and Claude in Korea 🇰🇷
</p>
