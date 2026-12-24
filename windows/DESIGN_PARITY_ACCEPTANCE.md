# Windows design and release acceptance

This document is the acceptance contract for the Windows port. A green build or
feature-equivalent screen is not enough: the app must preserve the macOS product's
visual hierarchy, density, interaction, and motion within the explicit Windows
exceptions below.

## Sources of truth

Implementation details come from the current SwiftUI sources, in particular:

- `Sources/ClaudeUsage/Views/DesignSystem.swift`
- `Sources/ClaudeUsage/Views/Components.swift`
- `Sources/ClaudeUsage/Views/UsageCards.swift`
- `Sources/ClaudeUsage/Views/GaugeComponents.swift`
- `Sources/ClaudeUsage/Views/LegacyUsageViews.swift`
- `Sources/ClaudeUsage/Views/UsageBreakdownView.swift`
- `Sources/ClaudeUsage/Views/WidgetBreakdownView.swift`
- `Sources/ClaudeUsage/Views/TodayTokensView.swift`
- `Sources/ClaudeUsage/Views/MenuBarLabel.swift`
- `Sources/ClaudeUsage/Views/MenuBarContentView.swift`
- `Sources/ClaudeUsage/Views/WidgetView.swift`
- `Sources/ClaudeUsage/Views/UsagePetView.swift`
- `Sources/ClaudeUsage/Views/CompanionCharacters.swift`
- `Sources/ClaudeUsage/Views/MimoLayerCharacter.swift`
- `Sources/ClaudeUsage/Views/CodexPetAvatar.swift`
- `Sources/ClaudeUsage/Views/SettingsView.swift`
- `Sources/ClaudeUsage/Views/NotificationSettingsView.swift`
- `Sources/ClaudeUsage/Views/GeminiConnectionView.swift`
- `Sources/ClaudeUsage/Views/BrowserConnectionForm.swift`
- `Sources/ClaudeUsage/Views/UsageHistoryDashboardView.swift`

The current 2x visual references are, below `docs/assets/releases`:

- `1.7.0/dropdown-*.png` and `1.7.2/dropdown-daangn-ko.png` (360 logical pixels wide)
- `1.7.0/widget-stacked-*.png`, `1.7.2/widget-paged-donut-*.png`, and
  `1.8.0/widget-gemini-donut-*.png` (240 logical pixels wide)
- `1.7.2/widget-horizontal-*.png` and `1.8.1/widget-horizontal-aura-ko.png` (two
  services, 480 logical pixels wide)
- `1.8.0/widget-horizontal-*.png` (three services, 716 logical pixels wide)
- `1.7.0/breakdown-*.png` and `1.7.0/themes-ko.png`
- `1.7.0/settings-*.png` (420 logical pixels wide)
- `1.7.0/history-dashboard-ko.png` (760 x 560 logical pixels) and
  `1.8.0/history-cost-*.png` (the whole content with today's cost)
- `1.8.0/cost-today-ko.png`

`docs/assets/companion-lineup.png` and `docs/assets/provider-icons.png` also remain
current. They do not contain Codex Pet and the Gemini mark, and the 1.7.0 pictures
do not contain Gemini.

The older `menu-dropdown.png`, `widget-*.png`, `settings-*.png`, and
`history-dashboard.png` in `docs/assets`, the pictures in
`docs/assets/releases/1.6.2`, and the UI pictures in `docs/screenshots` predate the
current UI and are not acceptance references.

## Allowed Windows differences

Only platform-owned surfaces may differ:

- Windows notification-area icons cannot reproduce the variable-width macOS menu
  bar label. One number icon per visible service and the shared tooltip are the
  Windows equivalent.
- Sessions of Chrome, Edge, and Brave cannot be read (Windows App-Bound Encryption)
  and the app does not try to. The connection form therefore offers the app's own
  sign-in window, a Firefox session after consent, and manual entry.
- Segoe UI Variable is used in place of Apple's system font. Font sizes, weights,
  line heights, and control widths must be optically adjusted to preserve the same
  hierarchy and density.
- Alerts are Windows notifications, and Start with Windows is a Windows setting of
  its own.
- Native window chrome, shadows, focus indication, and accessibility affordances
  may follow Windows conventions where the macOS surface is platform-owned.

WPF itself is not an exception for changing the app's component tree, card grammar,
spacing, colors, provider icons, companion proportions, or information hierarchy.

## Visual acceptance

### Notification flyout

- 360 logical pixels wide, including the equivalent of the macOS outer padding.
- Content order: optional compact companion summary, the sections of the visible
  services in the order Claude, Codex, Gemini with a divider between them, divider,
  compact footer.
- No additional product header, pin/close header, provider container cards, or text
  action strip that is absent from `MenuBarContentView.swift`.
- Provider icons are 36 logical pixels in Daangn, Toss, and Hybrid and 28 in Donut,
  Halo Bar, and Aura. They use installed Claude/Codex/ChatGPT icons when available,
  with a polished bundled fallback. The Gemini mark is always bundled.
- Footer has the show/hide widget button on the left and compact icon actions for
  today's tokens, history, settings, refresh, logout, and quit on the right.
- Daangn, Toss, Hybrid, Donut, Halo Bar, and Aura render different usage-card
  grammars, not just different accent colors.
- Claude's weekly row expands into the service breakdown.

### Floating widgets

- Stacked, paged, and separate-provider widgets are 240 logical pixels wide;
  horizontal is 480 logical pixels wide for up to two services and 236 wider for each
  further one.
- Height fits content. No fixed 400-pixel page and no whole-widget scroll viewer.
- Daangn uses ring metrics, Toss uses large values and 5-pixel bars, and Hybrid
  uses the compact title/countdown/value hierarchy with 7-pixel gradient bars on
  the gradient outer surface from `WidgetView.swift`. Comments and individual
  metric cards belong to the flyout, not the widget.
- Donut, Halo Bar, and Aura use the gauges from `GaugeComponents.swift` in the widget
  sizes from `UsageCards.swift`.
- The complete background is draggable. Positions persist independently and clamp
  to the active monitor after move, restart, display removal, or DPI change.
- Topmost, paged navigation, separate-provider visibility, keyboard access, and
  reduced-motion behavior work at runtime.

### Companions

- Menu summary uses a 58-pixel ring avatar; compact widgets use 66 pixels; the
  horizontal widget uses 78 pixels.
- The avatar is paired with name, state badge, message, detail, and optional mini
  sparkline as in `UsagePetView.swift`; it is not a 180 x 210 speech-bubble panel.
- The nine drawn companions retain their character-specific geometry, palette, state
  details, and idle/focused/tired/reset presentation. The tenth, Codex Pet, shows the
  pet selected in Codex on this PC with frames that follow the same states.
- Animation changes fixed subparts without changing quota-card geometry. Automatic,
  lively, still, system reduced-motion, and hidden-window suspension are verified.

### Settings

- The content surface is 420 x 600 logical pixels and keeps the compact SwiftUI
  information architecture.
- Theme selection uses six rows, each with a visual preview, name, description, and
  explicit selected state.
- Appearance and language use selectable tiles. Layout, sensitivity, and animation
  use custom segmented controls. Boolean settings use switch-style controls rather
  than default WPF check boxes.
- Companion selection is a three-column grid with recognizable still 30-pixel
  previews for all ten characters.
- Service rows choose which services are visible; at least one always stays on.
- Account rows use provider icons, plan/status, and compact actions.
- Notification and update rows have separate switches, a test notification, and a
  manual update check.
- All settings update the flyout and visible widgets live without resizing unrelated
  content.

### Usage history

- A separate 760 x 560 window (minimum 640 x 480) is available from the flyout and
  settings.
- It supports 1 hour, 24 hours, 7 days, and 14 days plus All, Claude, Codex, and
  Gemini filters; four summary values; a 0-100 percent time-series chart; legend;
  today's cost estimate; empty state; and clear-history action.

### Themes and localization

- Exact semantic colors and corner radii come from `DesignSystem.swift` for light
  and dark Daangn, Toss, Hybrid, Donut, Halo Bar, and Aura; the gauge colors of the
  last three come from `GaugeComponents.swift`.
- Korean and English longest strings fit without clipping or changing the fixed
  widget widths.
- 0%, 9%, 99%, and 100%; long model names; and day/hour/minute reset strings have
  visual baselines.

## Interaction and motion acceptance

- Every floating window can be moved with pointer drag from its background.
- Windows remain recoverable after monitor topology and DPI changes.
- Flyout placement works with top, bottom, left, right, and auto-hidden taskbars.
- Animation stops when its widget is hidden and honors Windows reduced-motion.
- Refresh, login/logout, theme/language change, page navigation, history opening,
  and app quit are keyboard and screen-reader operable.

## Release acceptance

The product is distributable only after all of the following evidence exists:

- Core, Windows, and UI/state tests pass with zero build warnings.
- Visual baselines pass for light/dark x six themes x Korean/English at 100%,
  125%, 150%, and 200% scaling for the required screens.
- A clean Windows 11 x64 machine can install, launch, log in, restart, update,
  uninstall, and remove/retain user data according to the documented choice.
- Startup registration, WebView2 bootstrap/failure guidance, offline recovery,
  sleep/wake, multiple monitors, and SmartScreen behavior are verified.
- Release artifacts are reproducible, contain no secrets or debug symbols, include
  checksums and licenses, and are signed with the release certificate. Public
  publication remains a separately authorized action.
