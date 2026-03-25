# Changelog

All notable changes to EvtxExporterCLI will be documented in this file.

## [1.1.0] - 2026-03-25

### Added
- **Timezone support** (`--timezone` / `-tz`) — Convert output timestamps to any timezone using UTC offsets (e.g. `-4`, `+5:30`) or named IDs (e.g. `Eastern Standard Time`). Default: UTC.
- **`--list-timezones`** flag — Lists all available timezone IDs without requiring other arguments.
- **DIRTY flag detection** — Warns when an EVTX file was not cleanly closed (common with offline disk collection).
- **Elapsed time tracking** — Progress output now shows time taken per file and overall.
- **Corrupted record handling** section in README.

### Fixed
- **Crash on corrupted EVTX records** (Issue #1) — The tool now skips corrupted records and reports how many were skipped, instead of aborting the entire file with "The data is invalid."
- **`ReadEvent()` exceptions** — Errors thrown by `EventLogReader.ReadEvent()` itself are now caught and counted as skipped records, preventing loss of all previously-read events.
- **`record.Properties` access** — Wrapped in try/catch in the fallback description path, as it can throw on corrupted records.
- **`OperationCanceledException` swallowed** — Real cancellation now propagates correctly instead of being caught as a generic file error.
- **`-tz -5` crash** — Numeric offsets like `-5` were incorrectly parsed as -5 days by `TimeSpan.TryParse`. Now parsed as hours first.
- **`--list-timezones` required `-i`** — Moved to early-exit before command validation.

### Optimized
- **`CleanText` performance** — Replaced O(n²) `while (Contains("  ")) Replace("  ", " ")` loop with single-pass space collapsing. This method is called per event description (46K+ calls on typical files).

## [1.0.0] - 2026-03-11

### Initial Release
- Export EVTX files to CSV, TXT, or JSON format.
- Wildcard support for input files (`*.evtx`).
- Provider database support for offline event description resolution.
- Filter events by level, source, event ID, or time range.
- Per-file or combined output modes.
- Self-contained single-file executable.
