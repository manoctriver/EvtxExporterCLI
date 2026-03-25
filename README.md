# EvtxExporterCLI

A command-line tool to export Windows Event Log files (.evtx) to CSV, TXT, or JSON format with support for provider databases to resolve event descriptions when local providers are unavailable.

## Features

- ✅ Export EVTX files to **CSV**, **TXT**, or **JSON**
- ✅ **Wildcard support** for input files (`*.evtx`)
- ✅ **Provider database support** for offline description resolution
- ✅ **Filter events** by level, source, event ID, or time range
- ✅ **Timezone conversion** for output timestamps (UTC offset or named timezone)
- ✅ **Per-file output** or combined output
- ✅ **Resilient processing** - skips corrupted records instead of aborting
- ✅ **Elapsed time tracking** in progress output
- ✅ **Self-contained executable** - no .NET installation required

## Installation

### Option 1: Build from source
```bash
cd EvtxExporterCLI
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

The executable will be at:
```
bin\Release\net8.0-windows\win-x64\publish\EvtxExporterCLI.exe
```

### Option 2: Use pre-built release
Copy `EvtxExporterCLI.exe` to any location.

## Usage

### Basic Examples

```bash
# Export single file to CSV (auto-named output)
EvtxExporterCLI -i "C:\Logs\Security.evtx"

# Export all EVTX files in a folder (creates one CSV per file)
EvtxExporterCLI -i "C:\Logs\*.evtx"

# Export with provider databases for better descriptions
EvtxExporterCLI -i "C:\Logs\*.evtx" -d "C:\ProvidersDB\*.db"

# Export to JSON format
EvtxExporterCLI -i "C:\Logs\*.evtx" -f json

# Combine all files into single output
EvtxExporterCLI -i "C:\Logs\*.evtx" -o "C:\Output\combined.csv"
```

### Timezone Examples

```bash
# Export with UTC offset
EvtxExporterCLI -i "*.evtx" -tz -4

# Export with fractional offset
EvtxExporterCLI -i "*.evtx" -tz +5:30

# Export with named timezone
EvtxExporterCLI -i "*.evtx" -tz "Eastern Standard Time"

# List all available timezone IDs
EvtxExporterCLI --list-timezones
```

### Filtering Examples

```bash
# Filter by level (Error and Warning only)
EvtxExporterCLI -i "*.evtx" -l Error -l Warning

# Filter by source/provider name
EvtxExporterCLI -i "*.evtx" -s "Microsoft-Windows-Security*"

# Filter by event ID
EvtxExporterCLI -i "*.evtx" --id 4624 --id 4625

# Filter by time range
EvtxExporterCLI -i "*.evtx" --start-time "2026-01-01" --end-time "2026-02-01"

# Combine filters
EvtxExporterCLI -i "*.evtx" -l Error -l Critical --start-time "2026-01-01" -f json
```

## Command Reference

| Option | Short | Description |
|--------|-------|-------------|
| `--input` | `-i` | Input EVTX file(s). Supports wildcards (`*.evtx`) |
| `--output` | `-o` | Output file path. If omitted, creates per-file output |
| `--format` | `-f` | Output format: `csv`, `txt`, or `json` (default: csv) |
| `--database` | `-d` | Provider database file(s). Supports wildcards (`*.db`) |
| `--level` | `-l` | Filter by level: Critical, Error, Warning, Information, Verbose |
| `--source` | `-s` | Filter by source/provider name (supports `*` wildcard) |
| `--id` | | Filter by event ID(s) |
| `--start-time` | | Include events on or after this time |
| `--end-time` | | Include events on or before this time |
| `--sort` | | Sort order by time: `asc` or `desc` (default: desc) |
| `--timezone` | `-tz` | Timezone for output timestamps. UTC offset (e.g. `-4`, `+5:30`) or named ID (default: UTC) |
| `--list-timezones` | | List available timezone IDs and exit |
| `--no-header` | | Suppress header row in CSV/TXT output |
| `--quiet` | `-q` | Suppress progress messages |
| `--help` | `-h` | Show help |

## Provider Databases

Provider databases contain event message templates for resolving descriptions when analyzing logs from another machine. Use databases from [EventLogExpert](https://github.com/microsoft/EventLogExpert).

Available databases:
- `Windows 2022.db`, `Windows 2019.db`, `Windows 2016.db`, `Windows 2012R2.db`
- `Exchange 2019.db`, `Exchange 2016.db`
- `SQL 2017.db`

```bash
# Load all databases from a folder
EvtxExporterCLI -i "*.evtx" -d "C:\ProvidersDB\*.db"

# Load specific databases
EvtxExporterCLI -i "*.evtx" -d "Windows 2022.db" -d "Exchange 2019.db"
```

## Output Behavior

| Input | Output Flag | Result |
|-------|-------------|--------|
| Single file | None | `FileName.csv` (same folder as input) |
| Wildcard `*.evtx` | None | One `.csv` per input file |
| Any | `-o combined.csv` | Single combined file |

## Output Format Examples

### CSV
```csv
TimeCreated,Level,Source,EventID,Description,SourceFile
2026-02-05 02:43:32,Information,Microsoft-Windows-SMBServer,1905,"The server closed...",ServerA\SMBServer-Operational.evtx
```

### JSON
```json
[
  {
    "timeCreated": "2026-02-05T02:43:32",
    "level": "Information",
    "source": "Microsoft-Windows-SMBServer",
    "id": 1905,
    "description": "The server closed...",
    "sourceFile": "ServerA\\SMBServer-Operational.evtx"
  }
]
```

> **Note:** Timestamps in output reflect the timezone specified by `--timezone` (default: UTC).

## Corrupted Record Handling

EVTX files collected from running systems (e.g. via offline disk inspection) may have the DIRTY flag set and contain corrupted records. The tool handles this gracefully:

- **Detects the DIRTY flag** in EVTX file headers and warns before processing
- **Skips corrupted records** instead of aborting the entire file
- **Reports skipped count** so you know how many records were unreadable
- **Exports all valid records** — no data is lost

Example output:
```
Reading: System.evtx
  Warning: System.evtx has the DIRTY flag set (not cleanly closed). Some records may be unreadable.
  Found 161,513 events (8.2s)
  Warning: Skipped 47 corrupted record(s)
```

---

## Future Iterations

### High Priority
- [ ] **XML output format** - Include raw XML for complete event data
- [ ] **Parallel processing** - Process multiple files concurrently for speed
- [ ] **Progress bar** - Show progress when processing large files
- [ ] **Config file support** - Save common options to `config.json`

### Medium Priority
- [ ] **Filter by keyword** - Search description text (`--search "failed"`)
- [ ] **Regex source filter** - Use regex for `--source` matching
- [ ] **Event count limit** - `--limit 1000` to export only first N events
- [ ] **Skip/offset** - `--skip 100` for pagination
- [ ] **Tail mode** - `--tail 50` to get last N events quickly
- [ ] **Statistics mode** - `--stats` to show event counts by level/source

### Low Priority
- [ ] **Live log monitoring** - Watch for new events in real-time
- [ ] **Remote log access** - Read from remote machine event logs
- [ ] **Zip output** - Compress output files automatically
- [ ] **HTML report** - Generate styled HTML report with charts
- [ ] **PowerShell module** - Publish as PowerShell cmdlet

### Architecture Improvements
- [ ] **Shared library** - Extract common code to `EvtxExporter.Core` NuGet package
- [ ] **Plugin system** - Support custom output formatters
- [ ] **Async streaming** - Stream events instead of loading all into memory
- [ ] **Cross-platform** - Support Linux/macOS for offline analysis

---

## Build Options

### Windows

```bash
# Self-contained (71MB, no dependencies)
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true

# Framework-dependent (smaller, requires .NET 8)
dotnet publish -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true

# Trimmed (smallest ~35MB, may have compatibility issues)
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true

# ARM64 Windows
dotnet publish -c Release -r win-arm64 --self-contained -p:PublishSingleFile=true
```

### Linux / WSL

> **Note:** EvtxExporterCLI uses the Windows Event Log API (`System.Diagnostics.Eventing.Reader`) which is Windows-only. The tool **cannot run natively on Linux**. However, you can build and run it from Linux/WSL using these approaches:

#### Option 1: Cross-compile from WSL for Windows (recommended)

Build a Windows executable from WSL, then run it via WSL's Windows interop:

```bash
# Install .NET SDK in WSL
# Ubuntu/Debian:
sudo apt-get update && sudo apt-get install -y dotnet-sdk-8.0

# Cross-compile for Windows from WSL
cd EvtxExporterCLI
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true

# Run the Windows exe from WSL (WSL auto-invokes Windows binaries)
./bin/Release/net8.0-windows/win-x64/publish/EvtxExporterCLI.exe -i "/mnt/c/Logs/*.evtx"
```

#### Option 2: Use the pre-built exe directly in WSL

WSL can run Windows `.exe` files natively:

```bash
# Copy the exe to WSL or reference it on the Windows filesystem
/mnt/c/Tools/EvtxExporterCLI.exe -i "/mnt/c/Logs/*.evtx" -d "/mnt/c/ProvidersDB/*.db" -o output.csv
```

#### Option 3: Build framework-dependent from WSL

If .NET 8 Desktop Runtime is installed on Windows, build a smaller exe:

```bash
dotnet publish -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true
# Results in a ~1MB exe that requires .NET 8 Windows Desktop Runtime on the target machine
```

#### WSL Tips
- Use `/mnt/c/` to access Windows drives from WSL
- EVTX files and provider databases must be accessible from the Windows filesystem for the exe to read them
- Output files can be written to either WSL or Windows paths

## License

MIT License

---

## Acknowledgments & Attributions

### EventLogExpert

This project uses the **provider database format** from [EventLogExpert](https://github.com/microsoft/EventLogExpert), a Windows Event Log viewer by Microsoft.

The provider database reading code (Entity Framework Core models, compressed JSON converters, and database schema) is derived from EventLogExpert's `EventLogExpert.Eventing` library.

```
MIT License

Copyright (c) Microsoft Corporation.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE
```

**EventLogExpert Key Features:**
- Quickly load huge .evtx files with multi-file support
- View multiple .evtx files in an interleaved combined view
- See event description previews right in the table
- Filter using friendly drop-downs or LINQ expressions
- Create event databases to view logs on machines without the product installed

For the full GUI experience, download EventLogExpert from:
https://github.com/microsoft/EventLogExpert/releases/latest/
