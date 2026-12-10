using System.Text.Json;
using System.Text.Json.Serialization;
using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Map;

/// <summary>Định dạng file bản đồ JSON (vd: wwwroot/data/autumn_map.json), hỗ trợ đủ 4 góc xuất phát cho 4 phe quân sự.</summary>
public sealed record MapDefinition(
    string Name,
    int CatKeepClearing,
    int EyrieStartClearing,
    List<ClearingDefinition> Clearings,
    int DuchyStartClearing = 3,
    int HundredsStartClearing = 4);

public sealed record ClearingDefinition(
    int Id,
    Suit Suit,
    int Slots,
    double X,
    double Y,
    List<int> Connections,
    bool HasRuin = false);

public static class MapLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static MapDefinition Parse(string json) =>
        JsonSerializer.Deserialize<MapDefinition>(json, Options)
        ?? throw new InvalidDataException("File bản đồ rỗng.");

    /// <summary>Tạo danh sách Clearing mới (trạng thái trống). Tự đối xứng hoá các đường nối.</summary>
    public static List<Clearing> CreateClearings(MapDefinition map)
    {
        var links = map.Clearings.ToDictionary(c => c.Id, c => new HashSet<int>(c.Connections));
        foreach (var c in map.Clearings)
            foreach (var n in c.Connections)
            {
                if (!links.ContainsKey(n))
                    throw new InvalidDataException($"Bãi {c.Id} nối tới bãi không tồn tại {n}.");
                links[n].Add(c.Id);
            }

        return map.Clearings.Select(c => new Clearing
        {
            Id = c.Id,
            Suit = c.Suit,
            BuildingSlots = c.Slots,
            HasRuinSlot = c.HasRuin,
            X = c.X,
            Y = c.Y,
            ConnectedClearings = links[c.Id].OrderBy(x => x).ToList()
        }).ToList();
    }
}
