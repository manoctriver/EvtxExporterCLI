using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EvtxExporterCLI.ProviderDatabase;

/// <summary>
/// Converts compressed JSON blobs to/from .NET objects (compatible with EventLogExpert database format)
/// </summary>
public class CompressedJsonValueConverter<T> : ValueConverter<T, byte[]> where T : class
{
    public CompressedJsonValueConverter() :
        base(v => ConvertToCompressedJson(v), v => ConvertFromCompressedJson(v)!)
    { }

    public static byte[] ConvertToCompressedJson(T value)
    {
        var json = JsonSerializer.Serialize(value);
        var buffer = Encoding.UTF8.GetBytes(json);
        var memoryStream = new MemoryStream();
        using (var gZipStream = new GZipStream(memoryStream, CompressionLevel.SmallestSize))
        {
            gZipStream.Write(buffer, 0, buffer.Length);
        }
        return memoryStream.ToArray();
    }

    public static T? ConvertFromCompressedJson(byte[] value)
    {
        using var memoryStream = new MemoryStream(value);
        using var gZipStream = new GZipStream(memoryStream, CompressionMode.Decompress);
        using var streamReader = new StreamReader(gZipStream);
        return JsonSerializer.Deserialize<T>(streamReader.ReadToEnd());
    }
}
