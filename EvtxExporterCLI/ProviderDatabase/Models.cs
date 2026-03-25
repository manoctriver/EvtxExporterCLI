namespace EvtxExporterCLI.ProviderDatabase;

/// <summary>
/// Provider details from the database
/// </summary>
public class ProviderDetails
{
    public string ProviderName { get; set; } = string.Empty;
    public IEnumerable<MessageModel> Messages { get; set; } = [];
    public IEnumerable<MessageModel> Parameters { get; set; } = [];
    public IEnumerable<EventModel> Events { get; set; } = [];
    public IDictionary<long, string> Keywords { get; set; } = new Dictionary<long, string>();
    public IDictionary<int, string> Opcodes { get; set; } = new Dictionary<int, string>();
    public IDictionary<int, string> Tasks { get; set; } = new Dictionary<int, string>();
}

/// <summary>
/// Message from provider message file
/// </summary>
public class MessageModel
{
    public string? LogLink { get; set; }
    public string ProviderName { get; set; } = "";
    public long RawId { get; set; }
    public short ShortId { get; set; }
    public string? Tag { get; set; }
    public string? Template { get; set; }
    public string Text { get; set; } = "";
}

/// <summary>
/// Event definition from modern provider
/// </summary>
public class EventModel
{
    public long Id { get; set; }
    public byte Version { get; set; }
    public string? LogName { get; set; }
    public int Level { get; set; }
    public int Opcode { get; set; }
    public int Task { get; set; }
    public long[]? Keywords { get; set; }
    public string? Template { get; set; }
    public string? Description { get; set; }
}
