namespace EvtxExporterCLI.Models;

/// <summary>
/// Simple event model for display and export
/// </summary>
public class EventItem
{
    public DateTime? TimeCreated { get; set; }
    public string Level { get; set; } = "";
    public string Source { get; set; } = "";
    public int Id { get; set; }
    public string Description { get; set; } = "";
    public string? SourceFile { get; set; } // Track which file this came from
}
