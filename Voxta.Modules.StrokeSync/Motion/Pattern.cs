using System.Text.Json;

namespace Voxta.Modules.StrokeSync.Motion;

/// <summary>One section of a motion. <see cref="HzFrom"/> is null when the section holds still.</summary>
public sealed record Segment(double Seconds, double? HzFrom, double? HzTo, double Min, double Max, double Up)
{
    public bool Moving => HzFrom != null;

    public double? HzAt(double u) => HzFrom + (HzTo - HzFrom) * u;
}

/// <summary>A named motion from actions.json (the same file as the Python version).</summary>
public sealed record Pattern(
    string Name,
    bool Keep,
    double? Duration,
    string? Then,
    bool Repeat,
    bool Shuffle,
    IReadOnlyList<Segment> Segments)
{
    public const string Stop = "toy_stop";

    public bool IsStop => !Segments.Any(s => s.Moving);

    public static IReadOnlyDictionary<string, Pattern> LoadEmbedded()
    {
        using var stream = typeof(Pattern).Assembly.GetManifestResourceStream("Voxta.Modules.StrokeSync.Assets.actions.json")
                           ?? throw new InvalidOperationException("actions.json is missing from the module");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static IReadOnlyDictionary<string, Pattern> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var patterns = doc.RootElement.GetProperty("actions").EnumerateArray().Select(ParseOne).ToDictionary(p => p.Name);
        patterns.TryAdd(Stop, new Pattern(Stop, false, null, null, true, false, []));
        if (!patterns[Stop].IsStop)
            throw new InvalidDataException($"{Stop} must not move");
        foreach (var p in patterns.Values)
        {
            if (p.Then != null && !patterns.ContainsKey(p.Then))
                throw new InvalidDataException($"{p.Name}: unknown 'then' motion '{p.Then}'");
        }
        return patterns;
    }

    private static Pattern ParseOne(JsonElement d)
    {
        JsonElement? stroke = d.TryGetProperty("stroke", out var st) && st.ValueKind == JsonValueKind.Object ? st : null;
        Segment[] segments = d.TryGetProperty("segments", out var list) && list.GetArrayLength() > 0
            ? list.EnumerateArray().Select(s => ParseSegment(s, stroke)).ToArray()
            : stroke != null ? [ParseSegment(null, stroke)] : [];
        return new Pattern(
            d.GetProperty("name").GetString()!,
            Bool(d, "keep", false),
            Num(d, null, "duration"),
            d.TryGetProperty("then", out var then) ? then.GetString() : null,
            Bool(d, "repeat", true),
            Bool(d, "shuffle", false),
            segments);
    }

    private static Segment ParseSegment(JsonElement? s, JsonElement? stroke)
    {
        double? from = null, to = null;
        if (!(s is { } e && Bool(e, "pause", false)) && Find(s, stroke, "hz") is { } hz)
        {
            from = hz.ValueKind == JsonValueKind.Array ? hz[0].GetDouble() : hz.GetDouble();
            to = hz.ValueKind == JsonValueKind.Array ? hz[hz.GetArrayLength() - 1].GetDouble() : from;
        }
        return new Segment(
            Num(s, null, "seconds") ?? 0,
            from,
            to,
            Num(s, stroke, "min") ?? 0,
            Num(s, stroke, "max") ?? 100,
            Num(s, stroke, "up") ?? 0.5);
    }

    private static JsonElement? Find(JsonElement? a, JsonElement? b, string name)
    {
        if (a is { } x && x.TryGetProperty(name, out var v))
            return v.ValueKind == JsonValueKind.Null ? null : v;
        return b is { } y && y.TryGetProperty(name, out v) && v.ValueKind != JsonValueKind.Null ? v : null;
    }

    private static double? Num(JsonElement? a, JsonElement? b, string name) => Find(a, b, name)?.GetDouble();

    private static bool Bool(JsonElement e, string name, bool fallback) =>
        e.TryGetProperty(name, out var v) ? v.GetBoolean() : fallback;
}
