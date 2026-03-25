using System.Collections.Concurrent;
using System.Diagnostics.Eventing.Reader;
using System.Text.RegularExpressions;

namespace EvtxExporterCLI.ProviderDatabase;

/// <summary>
/// Resolves event descriptions using provider databases when local providers are not available
/// </summary>
public partial class ProviderDatabaseResolver : IDisposable
{
    private readonly List<ProviderDbContext> _databases = [];
    private readonly ConcurrentDictionary<string, ProviderDetails?> _providerCache = new();
    private readonly object _lock = new();
    private bool _disposed;

    public int DatabaseCount => _databases.Count;
    public IReadOnlyList<string> LoadedDatabases => _databases.Select(db => db.Name).ToList();

    /// <summary>
    /// Load provider databases from the specified paths
    /// </summary>
    public void LoadDatabases(IEnumerable<string> databasePaths)
    {
        lock (_lock)
        {
            foreach (var db in _databases)
            {
                db.Dispose();
            }
            _databases.Clear();
            _providerCache.Clear();

            var sortedPaths = SortDatabases(databasePaths);

            foreach (var path in sortedPaths)
            {
                if (!File.Exists(path)) continue;

                try
                {
                    var context = new ProviderDbContext(path);
                    _ = context.Database.CanConnect();
                    _databases.Add(context);
                }
                catch
                {
                    // Skip invalid databases
                }
            }
        }
    }

    /// <summary>
    /// Try to resolve the description for an event using loaded databases
    /// </summary>
    public string? TryResolveDescription(EventRecord record)
    {
        if (_databases.Count == 0 || string.IsNullOrEmpty(record.ProviderName))
            return null;

        var providerDetails = GetProviderDetails(record.ProviderName);
        if (providerDetails == null)
            return null;

        var modernEvent = GetModernEvent(record, providerDetails);
        if (modernEvent?.Description != null)
        {
            return FormatDescription(modernEvent.Description, modernEvent.Template, record);
        }

        var message = providerDetails.Messages
            .FirstOrDefault(m => m.ShortId == record.Id || m.RawId == record.Id);

        if (message?.Text != null)
        {
            return FormatDescription(message.Text, message.Template, record);
        }

        return null;
    }

    private ProviderDetails? GetProviderDetails(string providerName)
    {
        if (_providerCache.TryGetValue(providerName, out var cached))
            return cached;

        lock (_lock)
        {
            foreach (var db in _databases)
            {
                try
                {
                    var details = db.ProviderDetails
                        .FirstOrDefault(p => p.ProviderName.ToLower() == providerName.ToLower());

                    if (details != null)
                    {
                        _providerCache[providerName] = details;
                        return details;
                    }
                }
                catch
                {
                    // Skip database errors
                }
            }
        }

        _providerCache[providerName] = null;
        return null;
    }

    private static EventModel? GetModernEvent(EventRecord record, ProviderDetails details)
    {
        var modernEvent = details.Events
            .FirstOrDefault(e => e.Id == record.Id &&
                e.Version == record.Version &&
                string.Equals(e.LogName, record.LogName, StringComparison.OrdinalIgnoreCase));

        if (modernEvent != null)
            return modernEvent;

        return details.Events
            .FirstOrDefault(e => (short)e.Id == record.Id && e.Version == record.Version);
    }

    private static string FormatDescription(string description, string? template, EventRecord record)
    {
        if (record.Properties == null || record.Properties.Count == 0)
            return CleanDescription(description);

        var result = description;

        for (int i = 0; i < record.Properties.Count; i++)
        {
            var placeholder = $"%{i + 1}";
            var value = record.Properties[i].Value?.ToString() ?? "";
            result = result.Replace(placeholder, value);
        }

        result = ParameterRegex().Replace(result, m =>
        {
            if (int.TryParse(m.Groups[1].Value, out int index) && index > 0 && index <= record.Properties.Count)
            {
                return record.Properties[index - 1].Value?.ToString() ?? "";
            }
            return m.Value;
        });

        return CleanDescription(result);
    }

    private static string CleanDescription(string text)
    {
        return text
            .Replace("%n", "\n")
            .Replace("%t", "\t")
            .Replace("%%", "%")
            .Trim();
    }

    [GeneratedRegex(@"%%(\d+)")]
    private static partial Regex ParameterRegex();

    private static IEnumerable<string> SortDatabases(IEnumerable<string> databasePaths)
    {
        var regex = SplitProductVersionRegex();

        return databasePaths
            .Select(path =>
            {
                var name = Path.GetFileName(path);
                var directory = Path.GetDirectoryName(path) ?? "";
                var match = regex.Match(name);

                return match.Success
                    ? (Directory: directory, FirstPart: match.Groups[1].Value + " ", SecondPart: match.Groups[2].Value)
                    : (Directory: directory, FirstPart: name, SecondPart: "");
            })
            .OrderBy(n => n.FirstPart)
            .ThenByDescending(n => n.SecondPart)
            .Select(n => Path.Join(n.Directory, n.FirstPart + n.SecondPart));
    }

    [GeneratedRegex(@"^(.+) (\S+)$")]
    private static partial Regex SplitProductVersionRegex();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        lock (_lock)
        {
            foreach (var db in _databases)
            {
                db.Dispose();
            }
            _databases.Clear();
        }
    }
}
