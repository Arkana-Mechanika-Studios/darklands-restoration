using System.Text.Json;

namespace Darklands.CardMap;

/// <summary>The map as JSON (the file the viewer and later the Workshop read).</summary>
public static class CardMapJson
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static string Serialize(CardMapDocument doc) => JsonSerializer.Serialize(doc, Options);

    public static CardMapDocument? Deserialize(string json) => JsonSerializer.Deserialize<CardMapDocument>(json, Options);
}
