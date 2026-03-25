using System.Diagnostics.Eventing.Reader;
using System.Text.RegularExpressions;
using EvtxExporterCLI.Models;
using EvtxExporterCLI.ProviderDatabase;

namespace EvtxExporterCLI.Services;

/// <summary>
/// Reads events from EVTX files with support for wildcards and provider database resolution
/// </summary>
public partial class EventReader
{
    private readonly ProviderDatabaseResolver? _dbResolver;
    private readonly bool _quiet;

    public EventReader(ProviderDatabaseResolver? dbResolver = null, bool quiet = false)
    {
        _dbResolver = dbResolver;
        _quiet = quiet;
    }

    /// <summary>
    /// Expand input patterns (supporting wildcards) to actual file paths
    /// </summary>
    public static IEnumerable<string> ExpandInputPaths(IEnumerable<string> inputPatterns)
    {
        var files = new List<string>();

        foreach (var pattern in inputPatterns)
        {
            if (pattern.Contains('*') || pattern.Contains('?'))
            {
                // Wildcard pattern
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
                // If a directory is passed, get all .evtx files in it
                files.AddRange(Directory.GetFiles(pattern, "*.evtx"));
            }
        }

        return files.Distinct().OrderBy(f => f);
    }

    /// <summary>
    /// Read events from multiple EVTX files
    /// </summary>
    public List<EventItem> ReadEvents(IEnumerable<string> filePaths, CancellationToken ct = default)
    {
        var allEvents = new List<EventItem>();

        foreach (var filePath in filePaths)
        {
            if (!_quiet)
                Console.Error.WriteLine($"Reading: {filePath}");

            try
            {
                var events = ReadEventsFromFile(filePath, ct);
                allEvents.AddRange(events);
                
                if (!_quiet)
                    Console.Error.WriteLine($"  Found {events.Count:N0} events");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"  Error: {ex.Message}");
            }
        }

        return allEvents;
    }

    /// <summary>
    /// Read events from a single EVTX file
    /// </summary>
    public List<EventItem> ReadEventsFromFile(string filePath, CancellationToken ct = default)
    {
        var events = new List<EventItem>();
        
        // Include parent folder in source file name for better context
        var sourceFile = GetSourceFileLabel(filePath);

        // Warn if the EVTX file has the DIRTY flag (not cleanly closed)
        if (!_quiet && HasDirtyFlag(filePath))
        {
            Console.Error.WriteLine($"  Warning: {Path.GetFileName(filePath)} has the DIRTY flag set (not cleanly closed). Some records may be unreadable.");
        }

        using var reader = new EventLogReader(filePath, PathType.FilePath);
        int skippedCount = 0;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            EventRecord? record;
            try
            {
                record = reader.ReadEvent();
            }
            catch (Exception)
            {
                skippedCount++;
                continue;
            }

            if (record == null)
                break;

            using (record)
            {
                try
                {
                    var item = new EventItem
                    {
                        TimeCreated = record.TimeCreated,
                        Level = GetLevelName(record.Level),
                        Source = record.ProviderName ?? "",
                        Id = record.Id,
                        Description = TryGetMessage(record),
                        SourceFile = sourceFile
                    };
                    events.Add(item);
                }
                catch
                {
                    skippedCount++;
                }
            }
        }

        if (skippedCount > 0 && !_quiet)
        {
            Console.Error.WriteLine($"  Warning: Skipped {skippedCount} corrupted record(s)");
        }

        return events;
    }

    private static string GetLevelName(byte? level) => level switch
    {
        0 => "Information",
        1 => "Critical",
        2 => "Error",
        3 => "Warning",
        4 => "Information",
        5 => "Verbose",
        _ => level?.ToString() ?? ""
    };

    private string TryGetMessage(EventRecord record)
    {
        // First, try to get the message from local providers
        try
        {
            var description = record.FormatDescription();
            if (!string.IsNullOrEmpty(description))
            {
                return description;
            }
        }
        catch
        {
            // Local provider not available or failed
        }

        // Try to resolve from loaded provider databases
        if (_dbResolver != null)
        {
            try
            {
                var dbDescription = _dbResolver.TryResolveDescription(record);
                if (!string.IsNullOrEmpty(dbDescription))
                {
                    return dbDescription;
                }
            }
            catch
            {
                // Database resolution failed
            }
        }

        // Fall back to event data properties
        try
        {
            if (record.Properties?.Count > 0)
            {
                return string.Join(", ", record.Properties.Select(p => p.Value?.ToString() ?? ""));
            }
        }
        catch
        {
            // Properties access can fail on corrupted records
        }

        return "";
    }

    /// <summary>
    /// Get a descriptive label for the source file including parent folder context
    /// Converts "C:\Logs\ServerA\Microsoft-Windows-SMBClient%4Operational.evtx" 
    /// to "ServerA\Microsoft-Windows-SMBClient-Operational.evtx"
    /// </summary>
    private static string GetSourceFileLabel(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        var directory = Path.GetDirectoryName(filePath);
        var parentFolder = !string.IsNullOrEmpty(directory) ? Path.GetFileName(directory) : null;

        // Clean up the filename - decode %4 to - for readability
        var cleanFileName = fileName
            .Replace("%4", "-")
            .Replace("%2F", "-")
            .Replace("%20", " ");

        // If we have a parent folder that's not a drive root, include it
        if (!string.IsNullOrEmpty(parentFolder) && parentFolder.Length > 1)
        {
            return $"{parentFolder}\\{cleanFileName}";
        }

        return cleanFileName;
    }

    /// <summary>
    /// Check if an EVTX file has the DIRTY flag set in its header
    /// </summary>
    private static bool HasDirtyFlag(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            if (stream.Length < 0x7C) return false;

            var header = new byte[0x80];
            stream.ReadExactly(header, 0, header.Length);

            // Verify ElfFile magic
            if (header[0] != 0x45 || header[1] != 0x6C || header[2] != 0x66) return false;

            var flags = BitConverter.ToInt32(header, 0x78);
            return (flags & 1) != 0;
        }
        catch
        {
            return false;
        }
    }
}
