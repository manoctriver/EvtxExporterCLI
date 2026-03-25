using EvtxExporterCLI.Models;

namespace EvtxExporterCLI.Services;

/// <summary>
/// Filters events based on criteria
/// </summary>
public class EventFilter
{
    public string[]? Levels { get; set; }
    public string[]? Sources { get; set; }
    public int[]? EventIds { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }

    public bool HasFilters =>
        (Levels?.Length > 0) ||
        (Sources?.Length > 0) ||
        (EventIds?.Length > 0) ||
        StartTime.HasValue ||
        EndTime.HasValue;

    public IEnumerable<EventItem> Apply(IEnumerable<EventItem> events)
    {
        var query = events.AsEnumerable();

        // Filter by level
        if (Levels?.Length > 0)
        {
            query = query.Where(e => Levels.Any(l =>
                e.Level.Equals(l, StringComparison.OrdinalIgnoreCase)));
        }

        // Filter by source (supports wildcards with *)
        if (Sources?.Length > 0)
        {
            query = query.Where(e => Sources.Any(s => MatchWildcard(e.Source, s)));
        }

        // Filter by event ID
        if (EventIds?.Length > 0)
        {
            query = query.Where(e => EventIds.Contains(e.Id));
        }

        // Filter by time range
        if (StartTime.HasValue)
        {
            query = query.Where(e => e.TimeCreated >= StartTime.Value);
        }

        if (EndTime.HasValue)
        {
            query = query.Where(e => e.TimeCreated <= EndTime.Value);
        }

        return query;
    }

    private static bool MatchWildcard(string text, string pattern)
    {
        if (string.IsNullOrEmpty(pattern))
            return true;

        // Simple wildcard matching with *
        if (pattern.Contains('*'))
        {
            var parts = pattern.Split('*', StringSplitOptions.RemoveEmptyEntries);
            
            if (parts.Length == 0)
                return true;

            int currentIndex = 0;
            
            // If pattern doesn't start with *, text must start with first part
            if (!pattern.StartsWith('*'))
            {
                if (!text.StartsWith(parts[0], StringComparison.OrdinalIgnoreCase))
                    return false;
                currentIndex = parts[0].Length;
                parts = parts.Skip(1).ToArray();
            }

            foreach (var part in parts)
            {
                int index = text.IndexOf(part, currentIndex, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                    return false;
                currentIndex = index + part.Length;
            }

            // If pattern doesn't end with *, text must end at current position
            if (!pattern.EndsWith('*') && currentIndex != text.Length)
                return false;

            return true;
        }

        return text.Equals(pattern, StringComparison.OrdinalIgnoreCase);
    }
}
