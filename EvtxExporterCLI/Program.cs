using System.CommandLine;
using System.Diagnostics;
using EvtxExporterCLI.ProviderDatabase;
using EvtxExporterCLI.Services;

namespace EvtxExporterCLI;

class Program
{
    static async Task<int> Main(string[] args)
    {
        // Handle --list-timezones before command parsing (no other args required)
        if (args.Contains("--list-timezones"))
        {
            foreach (var tz in TimeZoneInfo.GetSystemTimeZones())
            {
                Console.WriteLine($"{tz.Id,-45} {tz.DisplayName}");
            }
            return 0;
        }

        // Define options
        var inputOption = new Option<string[]>(
            aliases: ["-i", "--input"],
            description: "Input EVTX file(s). Supports wildcards like *.evtx")
        {
            IsRequired = true,
            AllowMultipleArgumentsPerToken = true
        };

        var outputOption = new Option<FileInfo?>(
            aliases: ["-o", "--output"],
            description: "Output file path. Writes to stdout if not specified");

        var formatOption = new Option<ExportFormat>(
            aliases: ["-f", "--format"],
            getDefaultValue: () => ExportFormat.Csv,
            description: "Output format: csv, txt, or json");

        var databaseOption = new Option<string[]?>(
            aliases: ["-d", "--database"],
            description: "Provider database file(s) for resolving descriptions")
        {
            AllowMultipleArgumentsPerToken = true
        };

        var levelOption = new Option<string[]?>(
            aliases: ["-l", "--level"],
            description: "Filter by level(s): Critical, Error, Warning, Information, Verbose")
        {
            AllowMultipleArgumentsPerToken = true
        };

        var sourceOption = new Option<string[]?>(
            aliases: ["-s", "--source"],
            description: "Filter by source/provider name (supports * wildcard)")
        {
            AllowMultipleArgumentsPerToken = true
        };

        var idOption = new Option<int[]?>(
            aliases: ["--id"],
            description: "Filter by event ID(s)")
        {
            AllowMultipleArgumentsPerToken = true
        };

        var startTimeOption = new Option<DateTime?>(
            aliases: ["--start-time"],
            description: "Include events on or after this time");

        var endTimeOption = new Option<DateTime?>(
            aliases: ["--end-time"],
            description: "Include events on or before this time");

        var sortOption = new Option<string>(
            aliases: ["--sort"],
            getDefaultValue: () => "desc",
            description: "Sort order by time: asc or desc");

        var noHeaderOption = new Option<bool>(
            aliases: ["--no-header"],
            description: "Suppress header row in CSV/TXT output");

        var quietOption = new Option<bool>(
            aliases: ["-q", "--quiet"],
            description: "Suppress progress messages");

        var timezoneOption = new Option<string>(
            aliases: ["-tz", "--timezone"],
            getDefaultValue: () => "UTC",
            description: "Timezone for output timestamps. Accepts UTC offset (e.g. -4, +5:30, -05:00) or timezone ID (e.g. 'Eastern Standard Time'). Use --list-timezones for IDs");

        var listTimezonesOption = new Option<bool>(
            aliases: ["--list-timezones"],
            description: "List available timezone IDs and exit");

        // Create root command
        var rootCommand = new RootCommand("EVTX Exporter CLI - Export Windows Event Log files to CSV, TXT, or JSON")
        {
            inputOption,
            outputOption,
            formatOption,
            databaseOption,
            levelOption,
            sourceOption,
            idOption,
            startTimeOption,
            endTimeOption,
            sortOption,
            noHeaderOption,
            quietOption,
            timezoneOption,
            listTimezonesOption
        };

        rootCommand.SetHandler(async (context) =>
        {
            var input = context.ParseResult.GetValueForOption(inputOption)!;
            var output = context.ParseResult.GetValueForOption(outputOption);
            var format = context.ParseResult.GetValueForOption(formatOption);
            var databases = context.ParseResult.GetValueForOption(databaseOption);
            var levels = context.ParseResult.GetValueForOption(levelOption);
            var sources = context.ParseResult.GetValueForOption(sourceOption);
            var ids = context.ParseResult.GetValueForOption(idOption);
            var startTime = context.ParseResult.GetValueForOption(startTimeOption);
            var endTime = context.ParseResult.GetValueForOption(endTimeOption);
            var sort = context.ParseResult.GetValueForOption(sortOption);
            var noHeader = context.ParseResult.GetValueForOption(noHeaderOption);
            var quiet = context.ParseResult.GetValueForOption(quietOption);
            var timezone = context.ParseResult.GetValueForOption(timezoneOption);

            context.ExitCode = await RunExport(
                input, output, format, databases,
                levels, sources, ids, startTime, endTime,
                sort, noHeader, quiet, timezone,
                context.GetCancellationToken());
        });

        return await rootCommand.InvokeAsync(args);
    }

    static async Task<int> RunExport(
        string[] input,
        FileInfo? output,
        ExportFormat format,
        string[]? databases,
        string[]? levels,
        string[]? sources,
        int[]? ids,
        DateTime? startTime,
        DateTime? endTime,
        string? sort,
        bool noHeader,
        bool quiet,
        string? timezone,
        CancellationToken ct)
    {
        try
        {
            // Resolve timezone
            TimeZoneInfo tz;
            try
            {
                tz = ParseTimezone(timezone ?? "UTC");
            }
            catch (TimeZoneNotFoundException)
            {
                Console.Error.WriteLine($"Error: Unknown timezone '{timezone}'. Use a UTC offset (e.g. -4, +5:30) or --list-timezones to see named IDs.");
                return 1;
            }

            if (!quiet && tz.Id != "UTC")
            {
                Console.Error.WriteLine($"Timezone: {tz.DisplayName}");
            }

            // Expand wildcards in input paths
            var inputFiles = EventReader.ExpandInputPaths(input).ToList();

            if (inputFiles.Count == 0)
            {
                Console.Error.WriteLine("Error: No matching EVTX files found.");
                return 1;
            }

            if (!quiet)
            {
                Console.Error.WriteLine($"Found {inputFiles.Count} file(s) to process");
            }

            // Load provider databases if specified (supports wildcards)
            ProviderDatabaseResolver? dbResolver = null;
            if (databases?.Length > 0)
            {
                var dbFiles = ExpandDatabasePaths(databases).ToList();
                
                if (dbFiles.Count > 0)
                {
                    dbResolver = new ProviderDatabaseResolver();
                    dbResolver.LoadDatabases(dbFiles);

                    if (!quiet && dbResolver.DatabaseCount > 0)
                    {
                        Console.Error.WriteLine($"Loaded {dbResolver.DatabaseCount} provider database(s): {string.Join(", ", dbResolver.LoadedDatabases)}");
                    }
                }
            }

            var totalStopwatch = Stopwatch.StartNew();

            var reader = new EventReader(dbResolver, quiet);
            var exporter = new EventExporter(noHeader, tz);
            var filter = new EventFilter
            {
                Levels = levels,
                Sources = sources,
                EventIds = ids,
                StartTime = startTime,
                EndTime = endTime
            };

            // If explicit output is specified, combine all files into one output
            if (output != null)
            {
                var allEvents = reader.ReadEvents(inputFiles, ct);
                
                if (!quiet)
                {
                    Console.Error.WriteLine($"Total events read: {allEvents.Count:N0} ({totalStopwatch.Elapsed.TotalSeconds:F1}s)");
                }

                if (filter.HasFilters)
                {
                    allEvents = filter.Apply(allEvents).ToList();
                    if (!quiet)
                    {
                        Console.Error.WriteLine($"Events after filtering: {allEvents.Count:N0}");
                    }
                }

                allEvents = sort?.ToLower() == "asc"
                    ? allEvents.OrderBy(e => e.TimeCreated).ToList()
                    : allEvents.OrderByDescending(e => e.TimeCreated).ToList();

                using var writer = new StreamWriter(output.FullName);
                exporter.Export(allEvents, writer, format);
                
                if (!quiet)
                {
                    Console.Error.WriteLine($"Exported to: {output.FullName} ({totalStopwatch.Elapsed.TotalSeconds:F1}s)");
                }
            }
            else
            {
                // No output specified - create separate file per input
                foreach (var inputFile in inputFiles)
                {
                    var outputPath = GenerateOutputFileNameForFile(inputFile, format);
                    var fileStopwatch = Stopwatch.StartNew();
                    
                    if (!quiet)
                    {
                        Console.Error.WriteLine($"Processing: {Path.GetFileName(inputFile)}");
                    }

                    var events = reader.ReadEventsFromFile(inputFile, ct);
                    
                    if (!quiet)
                    {
                        Console.Error.WriteLine($"  Read {events.Count:N0} events ({fileStopwatch.Elapsed.TotalSeconds:F1}s)");
                    }

                    if (filter.HasFilters)
                    {
                        events = filter.Apply(events).ToList();
                        if (!quiet)
                        {
                            Console.Error.WriteLine($"  After filtering: {events.Count:N0}");
                        }
                    }

                    events = sort?.ToLower() == "asc"
                        ? events.OrderBy(e => e.TimeCreated).ToList()
                        : events.OrderByDescending(e => e.TimeCreated).ToList();

                    using var writer = new StreamWriter(outputPath);
                    exporter.Export(events, writer, format);
                    
                    if (!quiet)
                    {
                        Console.Error.WriteLine($"  Exported to: {outputPath} ({fileStopwatch.Elapsed.TotalSeconds:F1}s)");
                    }
                }
            }

            // Cleanup
            dbResolver?.Dispose();

            totalStopwatch.Stop();
            if (!quiet)
            {
                Console.Error.WriteLine($"Completed in {totalStopwatch.Elapsed.TotalSeconds:F1}s");
            }

            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Operation cancelled.");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Generate output filename based on input pattern when using wildcards
    /// e.g., "C:\Logs\ServerA\*.evtx" -> "ServerA_events.csv"
    /// </summary>
    static FileInfo? GenerateOutputFileName(string[] inputPatterns, List<string> resolvedFiles, ExportFormat format)
    {
        if (resolvedFiles.Count == 0)
            return null;

        string baseName;
        string? outputDir = null;

        // Check if input contains wildcards
        var hasWildcard = inputPatterns.Any(p => p.Contains('*') || p.Contains('?'));

        if (hasWildcard && inputPatterns.Length == 1)
        {
            // Single wildcard pattern - use parent folder name
            var pattern = inputPatterns[0];
            var directory = Path.GetDirectoryName(pattern);
            
            if (!string.IsNullOrEmpty(directory))
            {
                baseName = Path.GetFileName(directory) ?? "events";
                outputDir = directory;
            }
            else
            {
                baseName = "events";
                outputDir = Environment.CurrentDirectory;
            }
        }
        else if (resolvedFiles.Count == 1)
        {
            // Single file - use its name without extension
            var file = resolvedFiles[0];
            baseName = Path.GetFileNameWithoutExtension(file)
                .Replace("%4", "-")
                .Replace("%2F", "-");
            outputDir = Path.GetDirectoryName(file);
        }
        else
        {
            // Multiple files - find common parent folder
            var firstFile = resolvedFiles[0];
            var directory = Path.GetDirectoryName(firstFile);
            baseName = !string.IsNullOrEmpty(directory) 
                ? Path.GetFileName(directory) ?? "events"
                : "events";
            outputDir = directory ?? Environment.CurrentDirectory;
        }

        // Clean up the base name
        baseName = baseName.Replace(" ", "_").Replace("\\", "_").Replace("/", "_");

        // Add format extension
        var extension = format switch
        {
            ExportFormat.Csv => ".csv",
            ExportFormat.Txt => ".txt",
            ExportFormat.Json => ".json",
            _ => ".csv"
        };

        var outputPath = Path.Combine(outputDir ?? ".", $"{baseName}_events{extension}");
        return new FileInfo(outputPath);
    }

    /// <summary>
    /// Parse a timezone string: supports UTC offsets (e.g. -4, +5:30, -05:00) and named IDs
    /// </summary>
    static TimeZoneInfo ParseTimezone(string value)
    {
        var trimmed = value.Trim();

        // Try parsing as a numeric UTC offset (e.g. -4, +5:30, -05:00, 0)
        if (trimmed == "0" || trimmed == "+0" || trimmed == "-0")
            return TimeZoneInfo.Utc;

        if (trimmed.StartsWith('+') || trimmed.StartsWith('-'))
        {
            // Try as a number of hours first (e.g. -4, +5, -05)
            if (double.TryParse(trimmed, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var hours)
                && hours >= -14 && hours <= 14)
            {
                var ts = TimeSpan.FromHours(hours);
                return TimeZoneInfo.CreateCustomTimeZone(
                    $"UTC{(ts >= TimeSpan.Zero ? "+" : "")}{(int)ts.TotalHours}:{Math.Abs(ts.Minutes):D2}",
                    ts,
                    $"(UTC{(ts >= TimeSpan.Zero ? "+" : "")}{(int)ts.TotalHours}:{Math.Abs(ts.Minutes):D2})",
                    $"UTC{(ts >= TimeSpan.Zero ? "+" : "")}{(int)ts.TotalHours}:{Math.Abs(ts.Minutes):D2}");
            }

            // Try as h:mm or hh:mm offset (e.g. +5:30, -05:00)
            var colonPart = trimmed.StartsWith('+') ? trimmed.Substring(1) : trimmed;
            if (colonPart.Contains(':') && TimeSpan.TryParse(colonPart, out var offset)
                && offset.TotalHours >= -14 && offset.TotalHours <= 14)
            {
                if (trimmed.StartsWith('-') && offset > TimeSpan.Zero)
                    offset = offset.Negate();
                return TimeZoneInfo.CreateCustomTimeZone(
                    $"UTC{(offset >= TimeSpan.Zero ? "+" : "")}{(int)offset.TotalHours}:{Math.Abs(offset.Minutes):D2}",
                    offset,
                    $"(UTC{(offset >= TimeSpan.Zero ? "+" : "")}{(int)offset.TotalHours}:{Math.Abs(offset.Minutes):D2})",
                    $"UTC{(offset >= TimeSpan.Zero ? "+" : "")}{(int)offset.TotalHours}:{Math.Abs(offset.Minutes):D2}");
            }
        }

        // Fall back to named timezone ID
        return TimeZoneInfo.FindSystemTimeZoneById(trimmed);
    }

    /// <summary>
    /// Generate output filename for a single input file
    /// e.g., "Microsoft-Windows-SMBClient%4Operational.evtx" -> "Microsoft-Windows-SMBClient-Operational.csv"
    /// </summary>
    static string GenerateOutputFileNameForFile(string inputFile, ExportFormat format)
    {
        var directory = Path.GetDirectoryName(inputFile) ?? ".";
        var baseName = Path.GetFileNameWithoutExtension(inputFile)
            .Replace("%4", "-")
            .Replace("%2F", "-")
            .Replace("%20", " ");

        var extension = format switch
        {
            ExportFormat.Csv => ".csv",
            ExportFormat.Txt => ".txt",
            ExportFormat.Json => ".json",
            _ => ".csv"
        };

        return Path.Combine(directory, $"{baseName}{extension}");
    }

    /// <summary>
    /// Expand database paths supporting wildcards
    /// e.g., "C:\ProvidersDB\*.db" -> all .db files in that folder
    /// </summary>
    static IEnumerable<string> ExpandDatabasePaths(IEnumerable<string> databasePatterns)
    {
        var files = new List<string>();

        foreach (var pattern in databasePatterns)
        {
            if (pattern.Contains('*') || pattern.Contains('?'))
            {
                var directory = Path.GetDirectoryName(pattern);
                if (string.IsNullOrEmpty(directory))
                    directory = ".";

                var searchPattern = Path.GetFileName(pattern);

                if (Directory.Exists(directory))
                {
                    files.AddRange(Directory.GetFiles(directory, searchPattern));
                }
            }
            else if (File.Exists(pattern))
            {
                files.Add(pattern);
            }
            else if (Directory.Exists(pattern))
            {
                // If a directory is passed, get all .db files in it
                files.AddRange(Directory.GetFiles(pattern, "*.db"));
            }
        }

        return files.Distinct().OrderBy(f => f);
    }
}
