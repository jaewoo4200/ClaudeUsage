# Performance and Portability Assessment

Investigation date: 2026-11-24. Scope: local macOS 1.8.0 development build. Mobile and Rust are research only; neither is implemented or promised for this release.

Release update (2026-11-30): the implemented optimizations are included in 1.8.0 build 36. Historical measurements below retain their original build/date and are not new whole-system benchmarks. Gemini recovery subsequently passed a real-account check; see [build-36 evidence](GEMINI_APPS.md#mixed-authentication-failure-build-36-2026-11-27).

## macOS 1.8.3

[PR #12](https://github.com/jaewoo4200/ClaudeUsage/pull/12) by @jwoo5377 replaces the repeating refresh-icon animation with a timeline that exists only while the dropdown is visible and a refresh is in progress. The 1.8.2 measurements below opened and hid the dropdown **without triggering a refresh**. They did not cover the case where the animation kept running after a refresh.

### Build 40 verification

On the same Apple M2 Pro (macOS 26.6.2, arm64 Release), the new test failed all six CPU assertions against the 1.8.2 app sources and passed against 1.8.3. The regular 1.8.3 suite passed 231 tests with five opt-in skips and no failures; the refresh test was run separately. Both comparisons used isolated test builds and demo data.

| Dropdown state | 1.8.2 CPU | 1.8.3 CPU |
| --- | ---: | ---: |
| Visible before refresh | 2.82% | 4.36% |
| Hidden before refresh | 0.29% | 0.30% |
| Refresh in progress (two runs) | 22.68% | 26.89% |
| Visible after refresh (two runs) | 19.88% | 1.75% |
| Hidden after refresh (two runs) | 13.81% | 0.37% |
| Reopened after refresh (two runs) | 20.15% | 1.97% |
| Closed mid-refresh | 13.23% | 0.25% |
| Refresh completed while hidden | 13.89% | 0.22% |
| Reopened after hidden completion | 20.17% | 1.64% |

Two-run rows are arithmetic means. The fix removes sustained work **after** a refresh or when hidden. It did not reduce CPU during the short visible spin in this run. These are process samples, not whole-system or live-account measurements.

### Reproduce the refresh regression

Use a quiet Mac with the test window unobstructed. From the project root after running XcodeGen:

```sh
env DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer \
  TEST_RUNNER_CLAUDE_USAGE_PROFILE_SPINNER=1 \
  xcodebuild -project ClaudeUsage.xcodeproj -scheme ClaudeUsage \
  -configuration Release -destination 'platform=macOS,arch=arm64' \
  -parallel-testing-enabled NO CODE_SIGNING_ALLOWED=NO ENABLE_TESTABILITY=YES \
  -only-testing:ClaudeUsageTests/WidgetResourceTests/testDropdownRefreshReturnsToIdle test
```

The opt-in test keeps the same AppKit window and real dropdown content alive, using the Halo theme, Mimo Auto, and Claude and Codex demo data. It toggles `isRefreshing` directly and checks the window state. It does not use a live account, network requests, Codex CLI, or the system menu bar popup. Each phase settles for one second before sampling process CPU time (100% = one core). The test compares two refresh cycles to initial visible and hidden idle readings, then hides the dropdown mid-refresh and checks completion and reopening.

The allowed margin above each idle reading is the larger of three percentage points or 40% of the measured CPU increase while refreshing. This is a regression guard for persistent animation work, not a guaranteed CPU ceiling. Results depend on hardware, system load and accessibility settings.

## macOS 1.8.2

A report of an intermittent 22.3% app CPU sample while using the dropdown prompted this follow-up. That screenshot alone does not identify the cause or establish sustained load. The earlier 2.314% result was a floating-widget-only fixture, not a measurement of the real dropdown, local log scans or the owned Codex child process.

Build 39 combines the performance changes first tested in build 37 with the Claude countdown fix from 1.8.1:

- Shared gauge lists now schedule each row independently at its next displayed countdown boundary: seconds for short windows, minutes for weekly windows, or hours when a theme omits weekly minutes. Missing/expired reset dates stop ticking. Previously the main gauge list still ticked every second; the adaptive schedule only covered a secondary countdown. The historical refresh table overstated its coverage.
- Both surfaces observe native window visibility and occlusion. Hidden/fully covered windows pause countdowns, companion animation and Codex-pet selection polling. The dropdown refresh spinner could still keep running in 1.8.2, as shown above. Reopening resumes from the current time. Mimo retains its textures and visible animation; it is not replaced by a still image to achieve a low CPU number. Visibility observation is necessary because `orderOut` does not reliably emit an occlusion notification by itself.
- Claude/Codex local scans reuse unchanged files' parsed usage metadata. Cache keys include file identity, size, modification/change timestamps and local day. Replacement, truncation, append, clock rollback and future-dated records invalidate or expire entries; incomplete reads are not cached. Global request deduplication remains in place across files/archives. Each provider has a 128-file / estimated 8 MiB cache budget with least-recently-used eviction. No raw chat content, browser cookies or access tokens are cached.
- This is file-level caching, not append-only incremental parsing: changed files are still read from the beginning, and the directory inventory is still checked. A cold launch or actively changing large logs can still cause a burst. Provider polling and five-minute local collection intervals are unchanged.

Tests cover retained-window hide/show, hidden SwiftUI countdown suspension/resumption, Mimo animation/texture reuse, cache invalidation, archive deduplication, streaming updates and partial-line completion. Synthetic UI and log benchmarks are opt-in and do not use real accounts.

### Build 39 verification (2026-12-17)

The macOS arm64 Release suite ran 235 tests: 231 passed, four opt-in tests skipped, no failures. The synthetic UI and log benchmarks below then passed separately. The two checks requiring a live Codex account or a selected local Codex pet stayed off. The Claude weekly and Fable reset tests from 1.8.1 passed.

This run used the Aura theme, weekly-only demo limits and no account fetching. CPU is process CPU time divided by elapsed time (100% = one core). Steady phases lasted about 12 seconds. The dropdown test hosts the app's dropdown content in a retained AppKit window. It checks that Mimo animates while visible, pauses when hidden and resumes with the same artwork. These are not whole-system, peak or live-account numbers.

| Surface | Opening (~3 s) | Auto | Hidden | Reopened |
| --- | ---: | ---: | ---: | ---: |
| Floating widget | 7.782% | 0.221% | 0.221% (removed) | Not sampled |
| Dropdown content | 3.614% | 0.224% | 0.218% (retained) | 0.210% |

The visible widget in Still mode measured 0.217%. In a separate synthetic log test with 20 files and 300 priced records per provider, CPU time for an initial scan vs. a repeat scan with no changes was 120.128 ms vs. 0.933 ms for Codex and 139.702 ms vs. 0.704 ms for Claude Code. Counts and cost estimates matched across both passes. Changing files still require parsing.

### Preview measurements (2026-12-02)

Same local Mac, optimized arm64 Release, Aura, synthetic Claude/Codex **weekly-only** usage, Mimo Auto/Calm, no provider fetching or local scans. Each steady phase is approximately 12 seconds. CPU is process CPU time divided by elapsed wall time (100% equals one core), not total-machine utilization or instantaneous peaks.

| Phase | 1.8.0 source before patch | Patched source |
| --- | ---: | ---: |
| Floating widget visible, Auto | 1.865% | 0.304% |
| Floating widget visible, Still | 1.987% | 0.314% |
| Widget removed | 0.316% | 0.266% |
| Dropdown content visible, Auto | 2.158% | 0.298% |
| Dropdown host hidden but retained | 2.012% | 0.270% |
| Dropdown content reopened, Auto | 2.175% | 0.289% |

Mimo animation presence is asserted when visible and after reopening; removal while hidden and texture reuse are asserted for the patch. Opening phases (about three seconds) measured 9.085% -> 6.636% for the widget and 5.996% -> 3.936% for dropdown content. Peak process RSS was 131.5 MiB before and 129.7 MiB after, a single-run observation rather than a memory guarantee. Most of the sustained improvement in this fixture comes from avoiding redundant weekly-gauge updates.

The dropdown fixture hosts the real `MenuBarContentView` in a retained `NSWindow`; it does **not** automate the private `MenuBarExtra` popup or reproduce the friend's M1 Pro environment. Mixed short/weekly limits still require second-level updates for the short rows. Real quota polling, live changing logs, GPU/WindowServer cost, sleep/wake and sustained whole-system energy remain outside this comparison. This is not proof that the reported 22.3% spike has been eliminated.

The benchmark now awaits between samples so native visibility callbacks and SwiftUI updates can execute. Earlier attempts using a nested synchronous run loop blocked those callbacks and were discarded, including runs with stopped-animation assertions. Both table columns use the same corrected asynchronous fixture.

A separate fixed synthetic log fixture (20 files and 300 requests per provider, about 19 MiB of unused content per provider) compared cold parsing with an unchanged-file cache hit:

| Provider | Cold CPU time | Unchanged CPU time |
| --- | ---: | ---: |
| Codex | 0.114852 s | 0.000789 s |
| Claude Code | 0.131122 s | 0.000613 s |

Both passes produced identical costs/counts: 300 priced records each and 36,000 Claude tokens. This measures cache reuse, not a before/after cold-parser speedup; app restarts, evictions and changed files require parsing again. File metadata checks and cross-file deduplication still run on a warm scan.

Build 37 preview regression (arm64 Release): 231 tests, 227 passed, four explicit opt-in tests skipped, zero failures. The UI and synthetic log performance tests also passed separately with their opt-in flags. Existing theme/layout renders and Mimo pixel/presentation-layer checks passed. Build 37 was a local preview, not a public release.

Local preview artifact: `build/ClaudeUsage-1.8.0-performance-test.dmg`, version 1.8.0 build 37, universal arm64/x86_64, ad-hoc signed and not notarized. Bundle signature and DMG integrity were verified; no XCTest bundle is included. SHA-256: `06c326e8d1d656840bff9d3cf1a7a850ce0a0ba7091722a4f326ab323a156595`.

## Refresh Schedule

| Work | Current behavior |
| --- | --- |
| Claude, Codex, Gemini quotas | Fetch enabled providers concurrently, then wait 60 seconds after the complete refresh finishes. Not a fixed 30-second timer. Manual refresh, launch and connection changes can fetch sooner. |
| Claude local tokens, Claude/Codex local costs | At most once per five minutes per local day while history is enabled and that provider is visible. New-day data does not reuse yesterday's cache. |
| Quota history | Five-minute minimum between samples, with early recording for a detected reset. Fourteen-day retention. |
| Countdown display | 1.8.2: per-row seconds/minutes/hours according to displayed precision; paused while hidden. Build 36's main gauge list still ticked every second. These ticks do not fetch usage. |
| Gemini rate limiting | HTTP 429 backs off for five minutes. |

Codex quota and account-level daily tokens come from a fresh, short-lived `codex app-server` RPC session each refresh. The ChatGPT/Codex GUI need not remain open. Local cost scanning is a separate task. Hidden services do not fetch; disabling local history stops local token/cost scans, not account-level quota lookup.

## Measurements and Limits

The installed build 27 was observed without changing its preferences. A 70-second span of two-second process samples showed 5.14 CPU seconds in the widget process (about 7.3% of one core); sampled CPU peaked at 31.4%. Sampled RSS peaked at 63 MiB. A separate five-second stack sample showed SwiftUI layout and display work, with most time waiting. It reported approximately 102 MiB current physical footprint and a 615 MiB lifetime peak. RSS, physical footprint and lifetime peak are different metrics and must not be compared as the same quantity.

No child process was captured by the two-second sampler. This does **not** prove the short-lived Codex process was absent or cheap. The separate Codex chat process is not a child of the widget and was excluded. These samples do not establish the cause of every intermittent spike.

### Opening Versus Keeping the Widget Visible

A separate optimized Release UI test used synthetic Claude/Codex data, the horizontal Aura theme and Mimo in its Focused state. Account fetching and local-history scanning were disabled. One-core-equivalent CPU averages were:

| Phase | Window | CPU |
| --- | --- | --- |
| Open/create widget | First 3.16 seconds, including setup | 17.287% |
| Visible, Auto animation | 12 seconds after settling | 10.305% |
| Visible, Still animation | 12 seconds after settling | 2.146% |
| Hidden, hosting trees removed | 12 seconds after settling | 0.032% |

These are build-28 single-run UI-only samples, not universal estimates or instantaneous peaks. Peak process RSS was 122.9 MiB over this run. Opening the widget does not itself launch another usage fetch: `showWidget` constructs/layouts the panels using the current view model. Initial construction and ongoing character animation can therefore raise CPU independently of Codex CLI. The Still setting lowers that animation cost; hiding removes widget rendering, but in the real app scheduled usage polling continues.

### Mimo Animation Optimization (Build 29)

Mimo now renders its existing SwiftUI artwork into small retained layer textures on appearance/style changes. Core Animation animates the arms, legs, eyes, typing hands, indicator and action mark. The stationary body and pressure ring stay fixed. Unchanged parent updates reuse the artwork, and detaching/dismantling removes animations. Auto requests a 12-24fps range, Lively 12-30fps; macOS controls actual delivery. Continuous smooth trajectories keep the existing pose amplitudes and speeds, replacing the old stepped SwiftUI target/layout loop. Still, Reduce Motion, explicit preview times and other companion implementations remain unchanged.

A Canvas-symbol prototype regressed Auto CPU to 15.302% and was discarded. The retained Core Animation implementation measured as follows in the same standalone Release fixture as above:

| Phase | Build 28 | Build 29 |
| --- | --- | --- |
| Open/create widget, approximately 3.1 seconds | 17.287% | 9.439% |
| Visible Auto, 12 seconds | 10.305% | 2.314% |
| Visible Still, 12 seconds | 2.146% | 2.240% |
| Hidden, 12 seconds | 0.032% | 0.035% |

Auto app CPU was about 78% lower without stopping motion. Peak process RSS increased from 122.9 to 138.3 MiB in these runs; this is a CPU optimization, not a demonstrated memory reduction. GPU/WindowServer CPU and whole-system energy were not measured, and brief account/log-scan bursts remain outside this fixture. Do not equate offloaded animation with zero system cost.

Tests compare all six moods in all six themes against the existing artwork, check changing frame pixels with fixed bounds, observe real presentation-layer hand movement, verify eyes/arms animate while the shell does not, test texture reuse, and remove animations on detach/Still/dismantle. The opt-in widget benchmark also asserts that the real widget contains an animated Mimo layer, rather than measuring a missing character.

Build-29 full regression: 171 passed, 3 explicit opt-in tests skipped, zero failures (174 total). The separate Release animation/real-widget check passed all four selected tests and observed 2.267% Auto CPU on a repeat run; its peak RSS is not comparable because the artwork matrix ran in the same process first. Tests used synthetic usage, not live account credentials. The public release and installed app are unchanged.

Implementation reference: [Apple Core Animation](https://developer.apple.com/documentation/quartzcore), [animation frame-rate range](https://developer.apple.com/documentation/quartzcore/caanimation/preferredframeraterange).

A separate read-only local cost scan reproduced a substantial temporary allocation: 3.17 seconds wall time, 2.76 CPU seconds, 384 MiB peak RSS. It read usage metadata without authentication files and printed only aggregate amounts/counts and timing. It is not a benchmark across machines. This isolates an allocation issue in our process, rather than attributing all load to the CLI.

Build 28 bounds Foundation autorelease lifetimes per JSONL line and decodes only needed Codex cost fields instead of materializing prompt/tool content in generic dictionaries. Dense quota charts no longer instantiate invisible point marks. These changes keep existing data sources and refresh cadence.

In a fixed synthetic fixture (300 priced requests plus large unused context/content), before/after results remained exactly 300 priced, zero excluded, USD 9.00. Single-run CPU time changed from 0.26 to 0.18 seconds (about 31% lower), wall time from 0.29 to 0.21 seconds, and peak RSS from 84.3 to 46.2 MiB (about 45% lower). This is an isolated parser comparison, not a whole-app CPU claim. A subsequent live-log scan peaked at 275 MiB RSS, versus 384 MiB before; ongoing use changed the live input set, so that is supporting observation, not a controlled benchmark. Memory can still spike on a large log inventory; file-level caching remains a follow-up.

### Next Optimization Priorities

1. Benchmark a stable fixture before/after each change, separately measuring UI, local scanning and the owned CLI child.
2. File-level aggregate caching is implemented in 1.8.2. Append-only incremental parsing remains a possible follow-up; it is not implemented.
3. Consider reusing a single owned RPC process with explicit idle teardown, cancellation, restart and account-switch tests. Reduced startup work trades against a resident process. Not implemented yet.
4. Consider an explicit low-power polling preference. Do not silently make displayed timestamps appear fresher than the underlying data.

### Other Apps and HTTP

[CodexBar 0.85.0 release notes](https://github.com/steipete/CodexBar/releases/tag/v0.85.0) describe less repeated history/UI work and cache writing; [0.77.0](https://github.com/steipete/CodexBar/releases/tag/v0.77.0) describes window-scan and large-history CPU reductions. These are evidence of similar problem classes, not proof of this app's root cause.

[CodexBar's Codex source documentation](https://github.com/steipete/CodexBar/blob/main/docs/codex.md) describes direct OAuth HTTP usage lookup as well as CLI RPC. An HTTP option is technically possible, but adds credential access, token rotation, account matching and compatibility responsibilities. The web backend is not a stable public billing API. ClaudeUsage currently delegates authentication to Codex and does not read or copy its OpenAI token file. This investigation has not expanded that access. Switching languages or transports alone does not remove local log I/O or SwiftUI rendering.

## Gemini Session Lifetime

By default, browser import is a one-time, explicitly authorized snapshot. A logged-in browser can renew its own cookies without updating the app's saved copy. Build 27 also ignored Set-Cookie renewal from usage responses and classified all HTML as expiry. Build 28 corrects those two behaviors with strict origin/name/domain/path checks and synthetic tests; it does not promise perpetual login or a particular TTL.

There is no app-imposed logout timer. Long-term verification remains pending because a successful initial fetch and synthetic renewal tests do not exercise real server rotation, overnight use or sleep/wake. Build 29 preserves this renewal handling. Claude's session lifetime is also controlled by its provider. No new live credential access was performed for the animation optimization.

[CodexBar's Gemini app implementation](https://github.com/steipete/CodexBar/blob/main/docs/gemini.md) supports gated browser-cookie imports rather than relying only on a persisted snapshot. Build 30 now provides [separately authorized expiry recovery](GEMINI_APPS.md#optional-expiry-recovery-build-30) scoped to one selected browser/profile/store/account slot. It is off by default, not a periodic browser scan: only confirmed expiry triggers a read, with a ten-second wait limit and a persisted fifteen-minute minimum between attempts. Denied access does not open permission UI or search another profile. Account slots are not stable identity proofs; reconnect after changing the browser account list. Live expiry recovery remains unverified. Gemini CLI/Google Cloud quotas are different products and cannot substitute for Gemini Apps subscription usage.

## iPhone and Galaxy Widgets

Both are feasible, but the current AppKit floating windows are not portable widgets. iOS needs WidgetKit/SwiftUI and Android needs an App Widget, typically Kotlin/Glance. Mimo would need restrained widget-specific poses rather than the desktop animation loop.

[Apple's refresh guidance](https://developer.apple.com/documentation/widgetkit/keeping-a-widget-up-to-date/) describes a dynamic reload budget, commonly 40-70 daily reloads for frequently viewed widgets, approximately 15-60 minutes with variable scheduling. A dynamic countdown can update independently of network fetches. [Android's widget guidance](https://developer.android.com/develop/ui/views/appwidgets/advanced) sets a 30-minute minimum for updatePeriodMillis; WorkManager is an alternative but still subject to battery restrictions. Neither platform should promise 30/60-second background network polling. User-triggered refresh is a separate path.

Recommended first design: the desktop app sends only numeric quota/cost snapshots and reset/update timestamps to a paired mobile client. Keep cookies and provider tokens on the desktop. Use encrypted transport/storage and revocable pairing; clearly display stale data when the desktop is asleep/offline. iCloud can suit Apple-only use; supporting both iPhone and Galaxy needs a cross-platform sync design or user-managed endpoint. No sync server, mobile account, push notification or widget has been created in this investigation. A standalone mobile login design is a larger authentication project, not just a UI port.

## Rust Migration Cost

Repository inventory at investigation time: about 13,200 lines in 50 macOS Swift files, including about 7,300 UI lines; about 22,100 lines of Windows C#/XAML in 85 files. Counts include comments and are scope indicators, not effort formulas.

Swift already produces native code. Replacing it with Rust does not automatically fix process startup, duplicate scans, display invalidation or remote latency. The macOS UI, Keychain, notifications and lifecycle integrations still need native interfaces; the existing WPF Windows UI is another implementation to preserve.

Rough planning ranges for one experienced developer familiar with the app, not delivery commitments:

| Option | Initial scope estimate | Tradeoff |
| --- | --- | --- |
| Keep Swift; profile and optimize hot paths | 2-5 working days for a bounded investigation/patch | Lowest compatibility risk; establish measured benefit first. |
| Rust parser/pricing spike behind Swift UI | 2-5 working days for a prototype only | Compare identical fixtures; not a shippable migration. |
| Production shared Rust core | 3-6 weeks for a bounded parsing/pricing core plus bindings/tests; other platforms add integration time | Potential reuse across Mac/Windows/Android, but adds build/FFI ownership and release work. |
| Full UI/application rewrite | 2-4+ months for Mac parity; broader cross-platform parity may take longer | Highest regression risk for six themes, layouts, hover/drag, companions, authentication and OS integrations. |

[Mozilla UniFFI](https://mozilla.github.io/uniffi-rs/latest/) generates Swift and Kotlin bindings for Rust libraries. It does not itself handle packaging/shipping the native library; C# bindings are third-party and need their own compatibility assessment.

Recommended process: define parity fixtures and performance targets, optimize the existing path, isolate a pure metadata parser/pricing interface, trial Rust on that one boundary, then decide using measured CPU/RSS and maintenance cost. Retain SwiftUI on macOS. Do not migrate credentials, platform UI and all data sources simultaneously. No Rust dependency or migration has been added.
