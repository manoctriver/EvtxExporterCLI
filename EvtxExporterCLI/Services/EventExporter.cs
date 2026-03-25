using System.Text;
using System.Text.Json;
using EvtxExporterCLI.Models;

namespace EvtxExporterCLI.Services;

/// <summary>
/// Export format options
/// </summary>
public enum ExportFormat
{
    Csv,
    Txt,
    Json
}

/// <summary>
/// Exports events to various formats
/// </summary>
public class EventExporter
{
    private readonly bool _noHeader;

    public EventExporter(bool noHeader = false)
    {
        _noHeader = noHeader;
    }

    /// <summary>
    /// Export events to the specified format
    /// </summary>
    public void Export(IEnumerable<EventItem> events, TextWriter writer, ExportFormat format)
    {
        switch (format)
        {
            case ExportFormat.Csv:
                ExportToCsv(events, writer);
                break;
            case ExportFormat.Txt:
                ExportToTxt(events, writer);
                break;
            case ExportFormat.Json:
                ExportToJson(events, writer);
                break;
        }
    }

    private void ExportToCsv(IEnumerable<EventItem> events, TextWriter writer)
    {
        if (!_noHeader)
        {
            writer.WriteLine("TimeCreated,Level,Source,EventID,Description,SourceFile");
        }

        foreach (var evt in events)
        {
            var time = evt.TimeCreated?.ToString("yyyy-MM-dd HH:mm:ss") ?? "";
            var level = EscapeCsv(evt.Level);
            var source = EscapeCsv(evt.Source);
            var id = evt.Id.ToString();
            var description = EscapeCsv(CleanText(evt.Description));
            var sourceFile = EscapeCsv(evt.SourceFile ?? "");

            writer.WriteLine($"{time},{level},{source},{id},{description},{sourceFile}");
        }
    }

    private void ExportToTxt(IEnumerable<EventItem> events, TextWriter writer)
    {
        if (!_noHeader)
        {
            writer.WriteLine("TimeCreated\tLevel\tSource\tEventID\tDescription\tSourceFile");
            writer.WriteLine(new string('-', 140));
        }

        foreach (var evt in events)
        {
            var time = evt.TimeCreated?.ToString("M/d/yyyy h:mm:ss tt") ?? "";
            var level = evt.Level;
            var source = evt.Source;
            var id = evt.Id.ToString();
            var description = CleanText(evt.Description);
            var sourceFile = evt.SourceFile ?? "";

            writer.WriteLine($"{time}\t{level}\t{source}\t{id}\t{description}\t{sourceFile}");
        }
    }

    private void ExportToJson(IEnumerable<EventItem> events, TextWriter writer)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        var eventList = events.Select(e => new
        {
            timeCreated = e.TimeCreated,
            level = e.Level,
            source = e.Source,
            id = e.Id,
            description = CleanText(e.Description),
            sourceFile = e.SourceFile
        });

        writer.Write(JsonSerializer.Serialize(eventList, options));
    }

    private static string EscapeCsv(string value)
    {
        value = CleanText(value);
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }

    private static string CleanText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            // Skip invisible/formatting Unicode characters
            if (c == '\u200E' || c == '\u200F' || c == '\u200B' ||
                c == '\u200C' || c == '\u200D' || c == '\u2028' ||
                c == '\u2029' || c == '\uFEFF')
            {
                continue;
            }
            // Convert non-breaking space to regular space
            else if (c == '\u00A0')
            {
                sb.Append(' ');
            }
            // Convert newlines/tabs to spaces
            else if (c == '\r' || c == '\n' || c == '\t')
            {
                sb.Append(' ');
            }
            // Keep printable characters
            else if (!char.IsControl(c) || c == ' ')
            {
                sb.Append(c);
            }
        }

        // Collapse multiple spaces into one
        var result = sb.ToString();
        while (result.Contains("  "))
        {
            result = result.Replace("  ", " ");
        }

        return result.Trim();
    }
}
