using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Import-time localization only. Original IDs and numeric formulas stay intact.</summary>
internal sealed class VietnameseText
{
    private readonly Dictionary<string, string> _native = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _reviewed;
    private readonly Dictionary<string, string> _numberPatterns = new(StringComparer.Ordinal);
    private readonly List<object> _pending = [];
    public int Translated { get; private set; }
    public int Pending => _pending.Count;
    public IReadOnlyList<object> PendingReferences => _pending;

    public VietnameseText(string sourceWww, string overridesFile)
    {
        using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(sourceWww, "html5", "m81331_locale_catalog.json")));
        foreach (var value in catalog.RootElement.GetProperty("translations").EnumerateObject())
            Add(value.Name, value.Value.GetString()!);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(sourceWww, "rez", "vi_VN", "mo"), "*.mo").Order(StringComparer.Ordinal))
            LoadMo(file);
        _reviewed = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(overridesFile))!;
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in _native)
        {
            var sourceNumbers = Digits.Matches(pair.Key).Select(m => m.Value).ToArray();
            var targetNumbers = Digits.Matches(pair.Value).Select(m => m.Value).ToArray();
            if (sourceNumbers.Length == 0 || !sourceNumbers.SequenceEqual(targetNumbers)) continue;
            string key = Signature(pair.Key), value = Signature(pair.Value);
            if (_numberPatterns.TryGetValue(key, out string? previous) && previous != value) ambiguous.Add(key);
            else _numberPatterns[key] = value;
        }
        foreach (string key in ambiguous) _numberPatterns.Remove(key);
    }
    private void Add(string source, string value)
    {
        if (source.Length > 0 && value.Length > 0 && !HasHan(value)) _native.TryAdd(source, value);
    }
    private void LoadMo(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length < 28) throw new InvalidDataException("Invalid MO header.");
        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        if (magic is not (0x950412de or 0xde120495)) throw new InvalidDataException("Unknown MO byte order.");
        bool little = magic == 0x950412de;
        uint Read(int offset) => little ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4)) : BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset, 4));
        int count = checked((int)Read(8)), original = checked((int)Read(12)), translated = checked((int)Read(16));
        if (count > 100_000 || original < 0 || translated < 0 || (long)original + count * 8L > bytes.Length || (long)translated + count * 8L > bytes.Length)
            throw new InvalidDataException("MO index out of bounds.");
        string Text(int table, int index)
        {
            int length = checked((int)Read(table + index * 8)), offset = checked((int)Read(table + index * 8 + 4));
            if ((long)length + offset > bytes.Length) throw new InvalidDataException("MO string out of bounds.");
            return Encoding.UTF8.GetString(bytes, offset, length);
        }
        for (int i = 0; i < count; i++)
        {
            string key = Text(original, i), value = Text(translated, i);
            if (!key.Contains('\0') && !value.Contains('\0')) Add(key, value);
        }
    }
    public string Translate(string source, string table, string field, string reference)
    {
        if (!HasHan(source)) return source;
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant();
        if (_reviewed.TryGetValue(digest, out var reviewed) || _native.TryGetValue(source, out reviewed))
        { Translated++; return reviewed; }
        if (_numberPatterns.TryGetValue(Signature(source), out var template))
        {
            var values = Digits.Matches(source).Select(m => m.Value).ToArray();
            string translated = Regex.Replace(template, @"\{BBNUM(\d+)\}", m => values[int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)]);
            Translated++; return translated;
        }
        // Keep the original text in the untouched Python source. Do not ship a
        // Chinese fallback or fabricate a translation. Preserve lookup references.
        _pending.Add(new { sourceTable = table, field, reference, sourceTextSha256 = digest, status = "needs-vietnamese-review" });
        return $"Chưa có bản dịch tiếng Việt (mục {reference})";
    }
    public static bool HasHan(string text) => text.Any(c => c is >= '\u3400' and <= '\u9fff' or >= '\uf900' and <= '\ufaff');
    private static readonly Regex Digits = new(@"\d+(?:\.\d+)?", RegexOptions.CultureInvariant);
    private static string Signature(string text)
    { int index = 0; return Digits.Replace(text, _ => "{BBNUM" + (index++) + "}"); }
}
