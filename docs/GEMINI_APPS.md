# Gemini Apps Integration

Release status: 1.8.0 (36), approved for public release on 2026-11-30 after user testing. The release uses the unchanged build-36 DMG. Authorized stored-session checks reproduced a second HTTP-200 authentication shape that build 35 misclassified as response drift. Build 36 handles that mixed error and the installed app completed real-account automatic recovery below. User acceptance does not establish reliability across every account or sleep/wake condition. Earlier build sections are historical development evidence, not current release status.

## Mixed Authentication Failure (Build 36, 2026-11-27)

Build 35's installed test app recorded `responseChanged` with both recovery configuration and its Keychain scope binding present. A read-only request with that exact saved Gemini session reproduced HTTP 200, a null `viewer.rpcs.getUsageInfo`, permission-denied code 7 on the usage RPC, and unauthenticated code 16 on a sibling viewer RPC in the same response. The older parser only recognized code 16 covering the usage path itself. It therefore never entered the consented recovery path, regardless of retry time or the already-saved opt-in.

Build 36 also recognizes the combination of a scoped usage-path code 7 and a viewer-RPC code 16 in the same result envelope, only when usage cannot be decoded. It does not infer expiry from code 7 alone, unrelated/malformed error paths, error-message text, or separate result envelopes. Available valid usage still takes precedence. The browser/account scope, no-interaction policy, validation-before-save and failed-attempt cooldown are unchanged. Code meanings follow [Google's canonical RPC codes](https://github.com/googleapis/googleapis/blob/master/google/rpc/code.proto).

Diagnosis emitted only HTTP status, byte count, allowlisted structural keys, numeric codes and allowlisted keyword-presence flags. It neither printed nor saved cookies, server messages or response bodies. The user separately allowed the macOS Keychain prompts presented after the build-35 replacement; that OS permission step is not evidence of automatic recovery. The failing saved session is retained for the build-36 live test, without clicking Connect.

Full regression: 222 tests, 219 passed, 3 explicit opt-in checks skipped, zero failures. New tests cover the mixed parser signal, unrelated/malformed paths, non-authentication codes, separate envelopes, valid-usage precedence, and parser-to-recovery-to-next-poll behavior with one exact-scope browser read and a noninteractive save. Result: `build/GeminiTests/Logs/Test/Test-ClaudeUsage-2026.11.27_13-25-30-+0900.xcresult`. These synthetic tests are separate from the live check.

Live check: with the user's explicit terminal-management approval, `/Applications/ClaudeUsage-test.app` was replaced with build 36 and relaunched. The previously failing saved session was not manually replaced. At **2026-11-27 13:29:28 KST**, the app recorded an automatic recovery attempt with outcome **`succeeded`**. This outcome is written only after the approved browser read, real Gemini usage validation and noninteractive Keychain save all succeed. The original November 26 11:22:18 consent timestamp remained unchanged, and the failed-attempt cooldown was cleared. No Connect action or credential injection was used for this recovery. This establishes a real recovery, not just a synthetic test; it does not retrospectively identify every earlier incident or prove indefinite retention.

Follow-up: the normal history sample at **13:31:42 KST** contained fresh Gemini counters, whereas the 13:21 and 13:26 samples had none. History excludes stale Gemini data, so this also verifies a successful subsequent app refresh. An independent, non-mutating read using the automatically saved session returned HTTP 200 and decoded both weekly and five-hour pools. It did not reimport the browser session, save cookies or invoke Connect. The previous failure diagnostic remains historical; it is not a new failure after recovery.

Installer: `build/ClaudeUsage-1.8.0-build36.dmg` (also `build/ClaudeUsage-1.8.0.dmg`), version 1.8.0 (36), arm64/x86_64, SHA-256 `8202dc92e38253e28f100c2c2a2fd2222bdff64f01737f9b6aff16a73c382e01`. DMG integrity, read-only mounted version/architecture, strict bundle signature and absence of XCTest payload were verified. Build 35's DMG and the pre-build-35 installed-app backup are retained. This exact artifact is used for the public 1.8.0 release; signing remains ad-hoc, not Developer ID notarization. Settings, history and login records were preserved. The November 30 final regression again passed 219 tests with 3 opt-in skips and zero failures (222 total).

## Scope and Protocol

This provider reads Gemini web/mobile subscription quotas, not Gemini CLI, Google Cloud, AI Studio, or Antigravity quotas. Google's Usage Limits page exposes a current five-hour window and a weekly window. Values depend on the authenticated Google account, not on locally recorded prompts.

The web client uses a persisted `UsagePageQuery` at:

```text
GET https://gemini.google.com/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery
query_signature=2/dWbCvkVB0X16r9NPnxifeOAAqdCqMf0xeWvau9yPy7g=
variables={"g1Request":{"entrypoints":["GEMINI_USAGE_SETTINGS_UPGRADE_BANNER"]},"workspaceRequest":{"recommendationsForSurfaceRequests":[]}}
```

The response is an array, possibly prefixed with Google's XSSI marker. Read `data.viewer.rpcs.getUsageInfo.pools`:

- `GXU_FIVE_HOURLY` and `GXU_WEEKLY` are separate counters.
- `percentageUsed` is a fraction: `0.24` means **24% used**, not 0.24% and not 76% remaining.
- `gxu.windowRefreshesAt` is that counter's ISO-8601 reset time. Never copy one window's reset onto another.
- `subscriptionTier == TIER1` is the verified Pro label. Unknown tiers remain `Gemini app`; do not guess from other Google subscriptions.
- Missing windows are absent, actual zero is zero, and an empty/invalid response is not a zero-usage account.

This is an internal web endpoint, not a Google-supported third-party quota API. A changed signature or response can require an application update. There is no CLI fallback.

## Authentication and Privacy

Google can block automated/embedded browser sign-in. Both Claude and Gemini now use a shared connection form: choose Chrome/Edge/Brave/Safari and a concrete profile/store, open a normal browser sign-in page, then consent and connect. Claude email sign-in still uses the isolated WKWebView. The Google navigation/popup intercept opens the browser connection form instead of attempting Google OAuth in that webview. Manual session input is a collapsed advanced fallback.

SweetCookieKit v0.6.0 is pinned to revision `5b09b844b656713a8fb8fdaa89c94566938e8c7f`; its MIT notice is bundled. Profile discovery reads metadata only. Cookie reads happen on explicit consent plus Connect, or the separately authorized build-30 Gemini expiry recovery below, off the main thread and against one selected store. A denied/empty/failed read never searches other profiles or browsers. The query uses exact provider domains; a second filter enforces cookie names, host-only/domain scope, path boundaries, expiry, and header-safe values. Conflicting duplicate sessions fail closed. Claude keeps only `sessionKey` and `lastActiveOrg`; Gemini keeps its Google authentication allowlist. Initial interactive Chromium connection may show a Safe Storage Keychain permission prompt. Safari may require Full Disk Access. The library temporarily copies the selected encrypted Chromium database and sidecars for reading and removes them after import; imported credentials are not written to plaintext app files or logs.

No anti-detection switches, remote debugging ports, Google passwords, or OAuth scopes are used. Chromium's normal profile-directory argument is used when opening the selected profile; Safari's profile choice remains in Safari. Normal periodic usage refresh uses the app's saved session, not a browser-database polling loop. The browser may be closed after connecting. Without separate recovery consent, expiry requires explicit reconnection. An in-flight cancelled import cannot reach validation/persistence.

Build 28 accepts same-origin HTTPS Set-Cookie renewal only after successfully decoding usage. Only allowed authentication names, secure cookies, matching Google/Gemini domains and request paths are accepted. Deletions are honored; unrelated cookies, redirects and invalid responses cannot update the stored session. Changed credentials are written to Keychain only if the connection generation still matches, preventing an old fetch from undoing disconnect/account changes. No raw credentials are logged. HTML alone now indicates a rejected request, not confirmed authentication expiry.

This fixes ignored renewal information, not Google's session lifetime. Logout/revocation, account routing or browser-bound checks can still require manual reconnect. No fixed session TTL is established. Build 30 adds separately authorized browser reimport on confirmed expiry; it is not automatic login to Google.

"Long-term validation pending" means no real-account multi-hour/multi-day observation has yet established renewal across sleep/wake or server-side rotation. It does not mean a deliberate app-side logout timer or that persistent login is impossible. The stored session is reused after relaunch while Google accepts it. Synthetic renewal tests verify parsing and safe persistence, not Google's future behavior. Claude also relies on a provider-controlled session and is not guaranteed to stay authenticated indefinitely. Build 29 retains build 28's renewal behavior without expanding credential access.

Only an allowlist of Google authentication cookie names is retained. These cookies are still sensitive account credentials, not narrowly scoped usage tokens. The UI requires explicit consent. The account index is user-selected; the app never cycles through accounts or browsers. After successful validation, the session is saved separately from Claude as `gemini.web-session` under Keychain service `app.claudeusage`, with `AfterFirstUnlockThisDeviceOnly`. Failed connection attempts leave the saved session untouched. Disconnect removes it, and an in-flight older fetch cannot reattach it.

Requests use an ephemeral URLSession, no cookie jar, no disk cache, a fixed HTTPS origin, a timeout, and no redirects. The app never sends cookies to a login redirect or logs response bodies/session strings. HTTP 401, an explicit null authenticated viewer, or the build-31 GraphQL authentication signal below requires reconnection; HTML, redirects and 403 have a separate request-rejected error rather than asserting session expiry. HTTP 429 backs off five minutes. Since build 32, the last successful reading can remain visible with an explicit reconnecting/stale status and its original timestamp; it is not recorded as fresh usage or replaced with fabricated zeroes.

The default Google account omits both `authuser=0` and `X-Goog-AuthUser: 0`, matching the usage-page request. Non-default explicit account routing is retained but has not been verified against a real multi-account session.

Gemini is disabled by default. Hidden Gemini does not initiate polling and is excluded from current Mimo pressure and trend calculations. Existing preferences and Claude/Codex keychain entries are preserved. The optional local history adds nullable numeric Gemini counters so old history remains readable. It never records Google cookies or account identities. Today's token totals remain Claude/Codex-only.

## Optional Expiry Recovery (Build 30)

- A separate, unchecked consent checkbox is available for Gemini browser connections, not manual cookie entry or Claude. Consent is persisted only after a successful usage check and Keychain save. Existing connections do not gain permission on upgrade. Reopening the connection form retains the configured source/account number without granting new consent.
- Only `authExpired` triggers recovery: HTTP 401, an explicit null authenticated viewer, or, since build 31, a structured GraphQL authentication error when usage is unavailable. Network failures, rate limiting, redirects, HTML, 403, response changes and missing quota data without this authentication signal do not cause browser reads. Normal polling continues to use Keychain.
- Consent binds one browser ID, profile ID, store kind, concrete database path and Google account number. There is no profile discovery/fallback during recovery. The consent UUID and SHA-256 of the immutable source scope are also stored with the Keychain session, so a changed settings record cannot widen the authorized read.
- The account number is a browser slot, **not a verified stable Google identity**. Changing signed-in accounts or their order requires explicit reconnection. The app does not probe other slots or claim to detect every account switch from quota-only responses.
- Background browser reads use SweetCookieKit's task-local no-interaction gate **inside** the detached worker. Recovered-session writes use `LAContext.interactionNotAllowed`. The app neither requests new browser Keychain interaction nor approves permission dialogs; denied/missing access produces a reconnect message. The normal initial Connect flow may request permission from macOS.
- Before an automatic read, its attempt time is persisted across restarts. Build 32 clears that marker after validated usage and any required Keychain write succeed; failed or interrupted recovery retains the 15-minute cooldown. A healthy saved-session check also clears a previous marker, including one left by older builds. The wait is bounded to ten seconds. A native read that ignores cancellation keeps its in-flight slot until it actually finishes, preventing repeated stuck workers; late results cannot be persisted. A fresh candidate is validated only at the existing Gemini HTTPS usage endpoint and saved only after successful decoding.
- Turning recovery off or disconnecting clears consent immediately without needing a successful Keychain write. Generation checks and task cancellation prevent an old read/response from restoring consent or overriding a newer connection. Hiding Gemini prevents new reads and discards pending results. Failure never replaces the prior saved credential with an unvalidated one.
- `gemini.automaticReconnect.v1` preferences contain source metadata, consent version/time, account slot, last-attempt time and a random connection ID, **not cookies**. The session remains in `gemini.web-session` Keychain storage. Consent can be revoked in the Gemini connection window. Disconnect also attempts to delete that Keychain item.

Implementation references: [SweetCookieKit's interaction gate](https://github.com/steipete/SweetCookieKit/blob/5b09b844b656713a8fb8fdaa89c94566938e8c7f/Sources/SweetCookieKit/BrowserCookieKeychainAccessGate.swift), [Apple LAContext interaction policy](https://developer.apple.com/documentation/localauthentication/lacontext/interactionnotallowed).

Automated verification uses injected session stores, synthetic cookies and fake usage responses, not this user's live browser. Live recovery after actual expiry, OS permission denial and multi-day sleep/wake remain user-verification gates. No existing account was opted in by the agent.

Build-30 full regression: 189 passed, 3 explicit opt-in tests skipped, zero failures (192 total). New tests cover legacy-session migration without permission, separate consent, manual/Claude exclusion, exact store/account binding, changed preference scope, validation before noninteractive persistence, denied access, restart-persistent cooldown, revoke/disconnect/new-connection races, hidden-provider suppression and stuck-read timeout without overlap. Korean/English connection forms render in light/dark appearances, including active-policy controls. Browser selection is restored by stable store identity; a missing saved store is not silently substituted on initial reopen.

Previous local installer: version 1.8.0 (30), 6.1 MiB, arm64/x86_64, retained as `build/ClaudeUsage-1.8.0-build30.dmg`. Read-only mounted bundle signature and DMG integrity checks passed; no XCTest payload is included. SHA-256: `209b639430b0686472cdd229a4cb95e2e699cde1ed2b0b6b968e4e1523c190d8`. This is an ad-hoc signed development installer, not notarized or publicly released.

## HTTP-200 Authentication Fix (Build 31, 2026-11-25)

The user authorized one request using the app's stored Gemini session. The diagnostic used a noninteractive Keychain read, the existing fixed usage endpoint, no redirects or credential writes, and no browser-profile import. Only allowlisted JSON field shapes and error codes were printed; neither credentials nor the response body were saved.

The response was HTTP 200 with a non-null `data.viewer`, null `rpcs.getUsageInfo`, and five GraphQL errors. Each carried `extensions.status.code == 16` and `UNAUTHENTICATED` details. Build 30 ignored these errors, returned `responseChanged`, and therefore never invoked its expiry-only recovery. This confirms the error-classification defect, not why Google invalidated the original session or whether the browser still has a valid one.

Build 31 recognizes numeric status code 16 only when usage is unavailable and the error is global or its GraphQL path identifies the usage RPC, a parent, or a child. Other RPC errors do not trigger recovery; valid usage wins over auxiliary errors. Free-text error messages are never used as authentication evidence. Unknown shapes still fail visibly, but the UI no longer asserts that the server schema has definitely changed. Consent scope, account binding, no-interaction policy, cooldown and credential persistence rules are unchanged.

Tests use a synthetic response shape, not a captured account payload. They cover the parser, HTTP-200 transport handling, suppression of renewal on errors, and the parser-to-consented-recovery path. End-to-end recovery of the installed app and long-duration login are still user-verification gates. No additional live request or automatic recovery attempt was made by the diagnostic.

Final regression: 196 tests, 193 passed, 3 opt-in tests skipped, zero failures. Before the parser fix, the three focused reproduction tests failed with `responseChanged`; after the fix, the full suite passed, including mixed/malformed auxiliary errors and recovery binding. Result bundle: `build/GeminiTests/Logs/Test/Test-ClaudeUsage-2026.11.25_13-48-45-+0900.xcresult`.

Installer: `build/ClaudeUsage-1.8.0-build31.dmg` (also `build/ClaudeUsage-1.8.0.dmg`), version 1.8.0 (31), 6.1 MiB, arm64/x86_64. DMG integrity and read-only mounted bundle signature checks passed; no XCTest payload was present. SHA-256: `e0944631510afc1cea2512191e695aa47d2264520dae388a690dbf5630f5df5b`. Build 30 is preserved. This is a local ad-hoc-signed installer, not notarized or publicly released; the installed test app has not been replaced.

## Recovery Feedback and Cooldown (Build 32, 2026-11-25)

Successful recovery no longer blocks another confirmed expiry within fifteen minutes. Failure still backs off across app restarts; no consent scope, account routing, permission policy, normal polling interval or browser-read trigger has expanded. There is at most one recovery attempt per fetch, not an immediate retry loop.

An explicit reconnecting state preserves the last successful in-memory usage and timestamp across dropdown/widget layouts. Failure retains these numbers as stale with an error and, only when needed, a reconnect action. The connection indicator is not green while reconnecting/stale. Initial connections without data still show no fabricated quota. Disconnect clears both numbers and timestamp; generation checks prevent late recovery results from restoring them. Cached readings are excluded from new Gemini history counters and are never passed to successful-usage notification evaluation. Google still controls session validity; this change does not promise indefinite login.

Verification uses synthetic sessions and injected browser reads. The user's earlier report confirms that automatic recovery can work in the installed build, not multi-day reliability or the cause of Google's recurring expiry. Build-32 live-account validation remains separate from automated tests.

Final regression: 205 tests, 202 passed, 3 explicit opt-in tests skipped, zero failures. New checks cover repeated expiry within fifteen minutes after successful recovery, clearing legacy cooldowns on a healthy response, failed Keychain writes retaining backoff, stale history exclusion, pending recovery feedback, overlapping fetches, cancellation, and disconnect races. Recovery/stale views render in all six themes, four widget modes and both languages; narrow widgets retain their 240-point width. Result bundle: `build/GeminiTests/Logs/Test/Test-ClaudeUsage-2026.11.25_18-10-59-+0900.xcresult`.

Installer: `build/ClaudeUsage-1.8.0-build32.dmg` (also `build/ClaudeUsage-1.8.0.dmg`), version 1.8.0 (32), arm64/x86_64. DMG integrity and read-only mounted bundle signature checks passed; no XCTest payload was present. SHA-256: `6d72289e5e8882cb906cfe77b05b0c93c44001a4294ddfb81b69fa91e110b3bc`. Build 31 is preserved. This is a local ad-hoc-signed development installer, not notarized or publicly released. The installed app was not replaced and no live credentials were read for this change.

## Compact Widget Status (Build 33, 2026-11-25)

Build 32's inline recovery/error text expanded the widget. Build 33 replaces that widget-only block with a persistent 16-point status button beside Gemini's name across all six themes. Hover shows connection status and the last successful fetch timestamp. Clicking opens a separate popover with error details and, when needed, the existing Connect action. The menu dropdown keeps its inline explanation. The status button uses static symbols, not an additional animation timer or polling loop.

Loaded, recovering and stale states keep the same widget dimensions for the same quota windows. Initial no-data states use a bounded status placeholder rather than fabricated gauges or an unbounded error paragraph. Connecting/disconnecting, changing which quota windows exist, themes, or layout preferences can still legitimately resize a widget. Credential access, recovery consent and cooldown rules are unchanged.

Final regression: 208 tests, 205 passed, 3 opt-in tests skipped, zero failures. Tests compare width and height through loaded/recovering/auth-failure/network-failure/recovered states, cover both languages and all themes, and click the native status control in actual nonactivating floating panels to verify the popover opens/closes without resizing or dragging the widget. Existing layout, recovery and notification tests still pass. Result bundle: `build/GeminiTests/Logs/Test/Test-ClaudeUsage-2026.11.25_19-28-17-+0900.xcresult`.

Installer: `build/ClaudeUsage-1.8.0-build33.dmg` (also `build/ClaudeUsage-1.8.0.dmg`), version 1.8.0 (33), arm64/x86_64. DMG integrity, SHA-256 and read-only mounted bundle signature checks passed; no XCTest payload is included. SHA-256: `3549bc774ab93ea5238ae91faab5289a2ae5d4f4a261ef6707e8e872535af8a9`. Build 32 is preserved. This is a local ad-hoc-signed development installer, not notarized or publicly released. The installed app was not replaced, and testing did not read live credentials.

## Overnight Recovery Follow-up (Build 34, 2026-11-26)

The user reported that usage had remained stale since approximately 20:30 KST on November 25 until a manual connection on November 26. Exact running-bundle metadata identified build 32, not 33; those builds share authentication logic. The exact recovery preference, inspected without credential access, was freshly approved at 11:22 KST after the manual connection. That post-connect state cannot establish whether consent existed or what failed overnight. Old builds persisted only the cooldown marker, which a successful manual connection clears, not a failure reason. No live session, browser database or network response was read for this follow-up.

- The connection form used to reopen with recovery unchecked even for the already approved source; pressing Connect could then remove the existing opt-in. It now restores that checkbox only for the exact source/account after the manager verifies its Keychain scope binding. Reconnecting keeps the consent ID/time. Different profiles/accounts, missing stores, manual entry and explicit revocation do not inherit consent. One-time session-read consent still requires an explicit check before manual Connect.
- Gemini Keychain reads now disallow permission UI and distinguish a missing item from denied/unreadable data. Access failures retain the last usage/time, do not delete the connection or import a browser session, and retry on the next regular poll. Claude's existing behavior is unchanged.
- `gemini.recoveryAttempt.v1` contains only the latest automatic attempt's start timestamp and an enum outcome. Permission failure, missing session, read timeout, still-running reader, rejected imported credentials, network failure, and failed persistence are distinguished. No raw error text, cookie, response body, database path or account ID is stored there. Manual reconnection to the same scope preserves this diagnostic instead of erasing the evidence; disconnect/revocation or a new scope clears it.
- Diagnostics appear inside the existing status popover and scrollable connection form, not as additional inline widget rows. Existing ten-second reader waits, no-overlap guard, fifteen-minute unsuccessful-recovery cooldown and confirmed-expiry-only trigger are unchanged.
- A fake-clock test runs twelve hours of minute polls with denied browser access, verifies 48 spaced recovery attempts, then removes the denial and verifies automatic recovery without Connect. This proves the tested retry path, not the cause of the user's overnight failure or Google session longevity.

Final regression: 214 tests, 211 passed, 3 explicit opt-in tests skipped, zero failures. New tests cover overnight retry/resumption, denied Keychain reads retaining usage, same-source consent preservation, explicit opt-out, changed/unverified scopes, and sanitized diagnostic persistence. Both-language connection forms still fit the existing window. Result bundle: `build/GeminiTests/Logs/Test/Test-ClaudeUsage-2026.11.26_11-36-50-+0900.xcresult`.

Installer: `build/ClaudeUsage-1.8.0-build34.dmg` (also `build/ClaudeUsage-1.8.0.dmg`), version 1.8.0 (34), arm64/x86_64. DMG integrity and read-only mounted bundle signature checks passed; no XCTest payload is included. SHA-256: `61f8cb86b20ddb43923ab32536ee2741f6f81463d0fa718b7282de42a2d51b43`. Build 33 remains available. This is a local ad-hoc-signed development installer, not notarized or publicly released. The installed test app was not replaced.

## Consent Labels and Pre-Recovery Diagnostics (Build 35, 2026-11-27)

The user's screenshot shows the top, one-time manual session-import consent, not the separately persisted automatic-recovery checkbox. Build 34 intentionally initialized that one-time field to false when reopening the form; its value is not consulted during background recovery. Build 35 labels the two sections separately without granting or expanding consent, changing retry behavior, or claiming that persisting the first checkbox would fix authentication.

Read-only verification found one running build-34 test app, launched November 26 at 14:09 KST. The exact recovery preference still contained the November 26 11:22 approval for Chrome Default/account 0. Its cooldown marker and build-34 attempt diagnostic were empty after the user's manual connection. Numeric history continued to be recorded, but Gemini counters were absent from November 26 14:33 through November 27 11:24; the later live widget showed a successful 11:28 reading. This supports a Gemini-specific failure, not a stopped overall history loop. It does not identify the server/Keychain error or prove that no recovery was ever attempted. No credentials were read and no additional live usage request was issued by these diagnostics.

`gemini.refreshFailure.v1` now stores the latest failure episode's start time, an allowlisted `GeminiUsageError`, and two booleans indicating configured/recognized recovery scope. It records errors before recovery starts as well as final recovery failures. It excludes raw messages, response bodies, cookies, paths, and account identifiers. Unchanged consecutive failures do not repeatedly write preferences. Success leaves the historical diagnosis visible and starts a new episode if failure recurs; same-source manual reconnection retains it even when Keychain read failure prevented the manager from recognizing the source. A different source or disconnect clears it. Stored metadata used to preserve a diagnostic never grants credential access. Cancellation, hiding, or replaced/revoked in-flight connections cannot write late failures.

The failure summary is shown in the existing status popover and connection form, not inline in the widget. This is an observability/consent-labeling update. The repeated live authentication/recovery failure remains unresolved pending a captured error classification; the app still does not reimport browser sessions on arbitrary network, HTML, redirect, or 403 errors.

Missing stored credentials with an existing recovery configuration now have a separate `storedSessionMissing` diagnosis, retain any cached numbers as stale, and require explicit connection. Preferences alone cannot authorize a browser read when the Keychain binding is absent. A first-time user with neither a session nor recovery settings still sees the normal Connect state, not an error.

Final regression: 219 tests, 216 passed, 3 explicit opt-in tests skipped, zero failures. New checks cover pre-recovery errors, unchanged-error write suppression, recurrence after success, diagnostic retention through manual connection despite an earlier Keychain failure, loss of the stored session, and refusal to import with an unverified scope. The fixed-size form renders both consent controls before its longer privacy explanation in both languages. Result bundle: `build/GeminiTests/Logs/Test/Test-ClaudeUsage-2026.11.27_11-35-09-+0900.xcresult`.

Installer: `build/ClaudeUsage-1.8.0-build35.dmg` (also `build/ClaudeUsage-1.8.0.dmg`), version 1.8.0 (35), arm64/x86_64. DMG integrity, read-only mounted version/architecture and strict bundle signature checks passed; no XCTest payload is included. SHA-256: `3b0d9b1b2d57ee2f672a154156443b29db40d5ad6cd9103954a0dc877355f941`. Build 34 is preserved. This is an ad-hoc-signed local development installer, not notarized or publicly released; the installed app was not replaced. A final read-only check of the still-running build 34 showed a successful 11:37 KST refresh, not another reproduced expiry.

## UI Coverage

- All six existing themes use the same metric renderer.
- Stacked, paged, separate, and horizontal layouts follow visible providers in stable Claude, Codex, Gemini order.
- A two-provider horizontal widget keeps its 480-point width; three providers use 716 points. Narrow widgets remain 240 points. Claude breakdown remains below Codex when available, or below the next visible provider.
- Gemini participates in menu-bar status, pressure, local charts, reset selection, and existing opt-in notification policies.
- Tests cover fractions, real zero/missing data, independent resets, response/auth errors, request scoping, local history compatibility, provider isolation, and rendered themes/layouts. Fixtures are synthetic, not live-account proof.
- A user's 2026-11-24 screenshot showed Pro, current 1%, weekly 2%, with distinct resets. This verifies the web UI's availability for that user, not a successful authenticated fetch by ClaudeUsage.

## Authorized Connection Diagnosis (27, 2026-11-24)

The user explicitly authorized a single Chrome Default primary store and Gemini usage endpoint, with session values in memory only and no new Keychain permission prompts. The read ran inside SweetCookieKit's `withUserInteractionDisallowed` gate. It did not try other profiles/accounts, save plaintext credentials, or log response bodies.

The existing default-account request returned HTTP 302. With the same restricted authentication-cookie set but no explicit default-account query/header, it returned HTTP 200 and both usage pools. A URL-scoped broader-cookie control also succeeded with identical values, so the fix does not expand the app's cookie allowlist. This establishes a default-account request construction bug, not an expired browser login. No redirects are followed. The user subsequently confirmed all three providers load in the installed build 27. Long-running renewal in build 28 remains unverified with a live account.

A second, separately compiled production-code check stalled inside macOS Keychain despite using the no-interaction gate. It was stopped without approving a prompt; its temporary encrypted database copy was removed. That follow-up did not complete and is not claimed as an end-to-end app connection test. The earlier successful scoped transport comparison remains the live evidence.

Build-27 clean regression: 164 passed, 3 explicit opt-in tests skipped, 0 failed. Synthetic checks assert that the default request does not include account-routing overrides and that redirects/403 are distinct from expired-session errors. Six themes, all widget layouts and both languages still render with the Gemini provider; the new cost-detail section has its own tests.

Installer verification: `build/ClaudeUsage-1.8.0.dmg` contains version 1.8.0 (27), arm64/x86_64 Universal binary. Read-only mounted bundle signature and DMG integrity checks passed. SHA-256: `84cee308fac2feb9f142f9427d74fd39d0d697e8086096e1498ad2906f921024`. Build 26 is preserved as `build/ClaudeUsage-1.8.0-build26.dmg`. This is an ad-hoc signed local build, not a notarized or published release; the installed app was not replaced.

Build 28 supersedes that local DMG: SHA-256 `19480183104c2e341ee92b5390effda42aea544ca9af65e2f303cf793f0827de`. Read-only mounted verification confirms 1.8.0 (28), arm64/x86_64, valid ad-hoc signature and no XCTest bundles. `hdiutil verify` passed. Build 27 is retained as `build/ClaudeUsage-1.8.0-build27.dmg`. The packaging script now performs a clean build to prevent stale Release test payloads from entering the installer. This build was not installed over the user's app or published.

Build-28 regression: 168 passed, 3 opt-in tests skipped, zero failures; a separate Release UI resource test passed. New renewal tests cover accepted same-origin updates, domain/path/name/security restrictions, deletion, unchanged-session stability and invalid-response rejection. Account badges and dashboard costs render in all six themes and both languages. Live long-term session renewal remains unverified.

Build 29 supersedes the local installer with Mimo's retained-layer animation optimization; authentication behavior is unchanged. Full regression: 171 passed, 3 explicit opt-in tests skipped, zero failures. The DMG is 1.8.0 (29), arm64/x86_64, ad-hoc signed and verified read-only with no XCTest payload. `hdiutil verify` passed. SHA-256: `b59ef5feb619dd805f58968b0d943437c3facd5e8080617decdec77d1d39ab4c`. Build 28 is preserved as `build/ClaudeUsage-1.8.0-build28.dmg`. No live credentials were accessed, and no installation, notarization or public publication was performed. See [animation measurements](PERFORMANCE_AND_PORTABILITY.md#mimo-animation-optimization-build-29).

## Browser Connection Checks (26, 2026-11-24)

- Full macOS regression: 155 passed, 3 opt-in checks skipped, 0 failed. Browser-import tests use synthetic records/injected readers, never the user's browser credentials.
- Checks include consent before access, exact selected store/domain, cookie scope/path/expiry, duplicate conflict rejection, denial without fallback, Safari's no-database placeholder rejection, cancellation before validation, and manual input without browser reads.
- Rendered both connection forms in Korean/English, light/dark appearance, and expanded/collapsed advanced mode (16 images). The 72 Gemini theme/layout/language fixtures also passed.
- The initial run exposed a mislabelled path-boundary fixture, an obsolete login-window size expectation, and two-provider tests inheriting Gemini visibility. Fixtures now explicitly preserve/restore their service configuration; production widget dimensions were not changed to satisfy these tests.
- Real-account browser import, macOS permission prompts, and matching live percentages remain user-verification gates. Neither a synthetic passing test nor the screenshot proves authenticated app success. Intel runtime testing and public release are also pending.
- `build/ClaudeUsage-1.8.0.dmg` was rebuilt as 1.8.0 (26). Read-only mounted verification confirmed arm64/x86_64, bundled help/license, and a valid ad-hoc signature. `hdiutil verify` passed. SHA-256: `7d5096fe6a3ccad1777f103ec5fa423c22bede26e01f233346214a58688ba915`. The build-25 installer is retained as `build/ClaudeUsage-1.8.0-build25.dmg`. No installed app replacement, notarization, GitHub publication, or website deployment was performed.

## Previous Build Checks (25, 2026-11-24)

- Full macOS regression rerun: 143 passed, 3 opt-in checks skipped, 0 failed. The first run had one theme-hover timing failure; the isolated theme/hover suite and full rerun both passed without weakening that test.
- After adding the local connection guide and Keychain deletion error handling, the focused Gemini suite passed all 9 tests, including 72 theme/layout/language renders and connection/settings/token-detail renders.
- Release Universal binary built for arm64 and x86_64. Execution/tests were on Apple Silicon; Intel runtime testing was not performed.
- `build/ClaudeUsage-1.8.0.dmg` passed `hdiutil verify`; its packaged application passed ad-hoc `codesign --verify --deep --strict`. This is not Developer ID notarization.
- The existing installed application, old 1.7.2 DMG, public GitHub Release, and deployed homepage were not replaced by this task.
- Remaining gate: user-approved session connection, then compare both percentages and reset timestamps against the same Google account's web page. No session credentials were supplied to the chat or included in test fixtures.

## References and Artwork

- [Google Gemini Apps limits](https://support.google.com/gemini/answer/16275805)
- [Google supported-browser sign-in](https://support.google.com/accounts/answer/7675428)
- [CodexBar Gemini source documentation](https://github.com/steipete/CodexBar/blob/main/docs/gemini.md)
- [CodexBar Gemini web protocol implementation](https://github.com/steipete/CodexBar/blob/main/Sources/CodexBarCore/Resources/Plugins/gemini-web.ts)
- [SweetCookieKit browser session importer](https://github.com/steipete/SweetCookieKit/tree/v0.6.0)
- Gemini identification artwork: Google's public Gemini homepage icon, downloaded from `https://www.gstatic.com/lamda/images/gemini_sparkle_4g_512_lt_f94943af3be039176192d.png`. Google/Gemini marks remain their owners' property; this application is unaffiliated.

The Swift implementation is written for this repository. CodexBar (Peter Steinberger and contributors) was the technical reference for the public web protocol; its source is MIT-licensed.
