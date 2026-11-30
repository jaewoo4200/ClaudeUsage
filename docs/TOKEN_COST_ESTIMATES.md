# Local Token Cost Estimates

Status: included in macOS 1.8.0 (36). Not a billing integration. Earlier build checks below document development measurements.

The shared estimate now appears in both token details and the scrollable usage-history dashboard. The provider filter applies to cost rows; Gemini has no cost estimate. The chart range does not turn today's cumulative estimate into a period total. No historical costs are persisted or backfilled, and repeated cumulative samples are not summed. The history chart uses compact date labels and omits invisible point marks on dense series.

## Meaning and Sources

The estimate answers: what would the available local token records cost at the bundled Standard API rates? It does not estimate subscription payments or the value of a quota percentage. Claude Code and Codex subtotals use this Mac's logs, while the existing Codex token counter still uses account-level daily RPC buckets. These scopes can differ substantially.

- Opt-in: local usage history enabled, provider visible. No new network calls for costs.
- Claude: `CLAUDE_CONFIG_DIR/projects` or `~/.claude/projects`; the existing token scan also computes cost, avoiding a second pass.
- Codex: `CODEX_HOME` or `~/.codex`, in `sessions` and `archived_sessions`. Only native `token_usage_record` request usage is priced. Cumulative thread/turn totals and legacy `token_count` events are never charged again. Response IDs deduplicate copied/archived records; turn IDs associate the correct model, including interleaved turns.
- Local day boundaries apply to event timestamps. Files modified today can contain sessions started on an earlier date. Scans run off the main thread, at most every five minutes; previous-day cached totals expire at midnight.
- JSONL is streamed in 64 KiB chunks with a 4 MiB line cap. Overlarge, unreadable, or unsupported records make coverage partial. Symlink files are skipped. No log content, request IDs, credentials, or per-request cost ledger is persisted by this feature. Only in-memory aggregates are exposed.

## Arithmetic and Coverage

Cost = sum of token categories multiplied by their USD-per-million rates, divided by one million. Claude input excludes cache reads/writes; Codex input includes cache reads, which are subtracted before pricing. Reasoning output is already part of output and is not added twice. Claude streaming snapshots replace the previous maximum-usage snapshot for a message.

Claude cache writes require the recorded 5-minute/1-hour breakdown to match the aggregate. Codex's current request records do not establish cache-write lifetime, so requests with nonzero writes are excluded. Unknown models, missing required input/output counts, invalid counts and expired promotional prices are also excluded. Supported model IDs are explicit in `TokenCostPricing`; dated snapshot suffixes may map to the same known model, but unknown families do not inherit a price.

Only priced requests contribute to subtotals and the combined estimate. No priced requests yields unavailable, not zero. The UI always identifies limited local coverage and additionally reports priced/unpriced counts when incomplete. Legacy Codex events do not supply a reliable count of excluded requests, so they mark partial coverage without inventing a request count.

Rates are **Standard API reference rates**, deliberately independent of subscription tier, Fast/Ultrafast selection, regional processing, tools, credits, taxes or other fees. GPT models with a verified >272K prompt premium apply it per request (input/cache 2x, output 1.5x). Gemini, remote devices and cloud-only usage are not estimated. This is not a historical bill: changing the bundled price table can change the estimate for available records. GPT-5.6 Sol's promotional rate is disabled from 2026-12-01 UTC pending a verified replacement.

## Pricing References

Checked 2026-11-24; bundled prices are not automatically downloaded.

- [OpenAI API pricing](https://developers.openai.com/api/docs/pricing)
- [GPT-6.2 Astra](https://developers.openai.com/api/docs/models/gpt-6.2-astra), [GPT-6.2 Sol](https://developers.openai.com/api/docs/models/gpt-6.2-sol), [GPT-6 Astra](https://developers.openai.com/api/docs/models/gpt-6-astra), [GPT-6.1 Sol](https://developers.openai.com/api/docs/models/gpt-6.1-sol)
- [GPT-5.6 Sol](https://developers.openai.com/api/docs/models/gpt-5.6-sol), [GPT-5.3 Codex](https://developers.openai.com/api/docs/models/gpt-5.3-codex)
- [OpenAI cache billing semantics](https://developers.openai.com/api/docs/guides/prompt-caching)
- [Anthropic pricing and cache lifetimes](https://platform.claude.com/docs/en/about-claude/pricing)
- [CodexBar request-record parser reference](https://github.com/steipete/CodexBar/blob/main/Sources/CodexBarCore/Vendored/CostUsage/CostUsageScanner.swift)

The implementation is local to this project, not a copy of CodexBar's cost engine. No provider account or authentication scope is expanded by enabling cost estimates.

## Verification (2026-11-24)

Build 28: 168 passed, 3 opt-in checks skipped, zero failures (171 total). Added tests cover metadata-only Codex decoding with large irrelevant content, invalid-usage accounting, account badges and dashboard cost rendering across themes/languages, and safe Gemini renewal. A fixed 300-request synthetic cost fixture retained the same USD 9.00 total while reducing single-run CPU time from 0.26 to 0.18 seconds and peak RSS from 84.3 to 46.2 MiB. See [measurement boundaries](PERFORMANCE_AND_PORTABILITY.md). These parser results do not quantify the whole app's CPU.

Earlier build 27 baseline:

- Full clean macOS test run: 164 passed, 3 opt-in checks skipped, 0 failed. No live-account credentials in fixtures.
- Nine new cost tests cover cache/ordinary input partitioning, reasoning output, lifetime ambiguity, malformed counts, known/unknown models, long context, promotion expiry, local midnight, response deduplication, turn-model attribution, legacy cumulative-record exclusion, Claude streaming snapshots and bounded line reading.
- Cost detail rendered in all six themes and both languages. The shared token popover has a bounded scrollable height; widget dimensions are unchanged.
- A read-only local smoke check confirmed real Codex records are priced without reading authentication files or retaining transcripts. One combined Claude/Codex scan took about 2.8 seconds on the development Mac; this is a single measurement, not a general performance guarantee.
- The first incremental run mixed old enum-layout objects with the new Gemini error case; a clean rebuild passed the complete suite. The final cost-render-only rerun also passed.
