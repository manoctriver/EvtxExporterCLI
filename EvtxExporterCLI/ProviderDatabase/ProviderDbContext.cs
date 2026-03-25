using Microsoft.EntityFrameworkCore;

namespace EvtxExporterCLI.ProviderDatabase;

/// <summary>
/// Database context for reading EventLogExpert provider databases (.db files)
/// </summary>
public sealed class ProviderDbContext : DbContext
{
    public string Name { get; }
    private string DbPath { get; }

    public ProviderDbContext(string path)
    {
        Name = Path.GetFileNameWithoutExtension(path);
        DbPath = path;
    }

    public DbSet<ProviderDetails> ProviderDetails { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder options)
        => options.UseSqlite($"Data Source={DbPath};Mode=ReadOnly");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProviderDetails>()
            .HasKey(e => e.ProviderName);

        modelBuilder.Entity<ProviderDetails>()
            .Property(e => e.Messages)
            .HasConversion<CompressedJsonValueConverter<IEnumerable<MessageModel>>>();

        modelBuilder.Entity<ProviderDetails>()
            .Property(e => e.Parameters)
            .HasConversion<CompressedJsonValueConverter<IEnumerable<MessageModel>>>();

        modelBuilder.Entity<ProviderDetails>()
            .Property(e => e.Events)
            .HasConversion<CompressedJsonValueConverter<IEnumerable<EventModel>>>();

        modelBuilder.Entity<ProviderDetails>()
            .Property(e => e.Keywords)
            .HasConversion<CompressedJsonValueConverter<IDictionary<long, string>>>();

        modelBuilder.Entity<ProviderDetails>()
            .Property(e => e.Opcodes)
            .HasConversion<CompressedJsonValueConverter<IDictionary<int, string>>>();

        modelBuilder.Entity<ProviderDetails>()
            .Property(e => e.Tasks)
            .HasConversion<CompressedJsonValueConverter<IDictionary<int, string>>>();
    }
}
