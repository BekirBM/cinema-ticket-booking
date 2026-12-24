using System.Text.Json;
using System.Text.Json.Serialization;

namespace CinemaBooking;

public static class CinemaStorage
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CinemaBookingCombined");
    public static readonly string FilePath = Path.Combine(Folder, "cinema.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Loads the data file; starts empty if it is missing or damaged.</summary>
    public static CinemaData Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new CinemaData();
            return JsonSerializer.Deserialize<CinemaData>(File.ReadAllText(FilePath), Options) ?? new CinemaData();
        }
        catch
        {
            return new CinemaData();
        }
    }

    public static void Save(CinemaData data)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(data, Options));
    }
}
