using System.Drawing;
using SkinScope.Models;

namespace SkinScope.Services;

public sealed class DiseaseDb
{
    private readonly Dictionary<string, DiseaseInfo> _byKey;

    public IReadOnlyDictionary<string, DiseaseInfo> Entries => _byKey;
    public int Count => _byKey.Count;

    private DiseaseDb(IEnumerable<DiseaseInfo> entries)
    {
        _byKey = entries.ToDictionary(e => Normalize(e.Key), e => e);
    }

    public static DiseaseDb LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"질환 DB 파일을 찾을 수 없습니다: {path}");

        var entries = new List<DiseaseInfo>();
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            var parts = line.Split('|');
            if (parts.Length < 4) continue;

            var key = parts[0].Trim();
            var severityLabel = parts[1].Trim();
            var care = parts[2].Trim();
            var hospital = parts[3].Trim();

            entries.Add(new DiseaseInfo(
                Key: key,
                Severity: ParseSeverity(severityLabel),
                SeverityLabel: severityLabel,
                Care: care,
                Hospital: hospital));
        }
        return new DiseaseDb(entries);
    }

    public DiseaseInfo? Lookup(string className)
    {
        if (string.IsNullOrWhiteSpace(className)) return null;
        return _byKey.TryGetValue(Normalize(className), out var info) ? info : null;
    }

    private static string Normalize(string key) => key.Trim().ToLowerInvariant();

    private static Severity ParseSeverity(string label) => label switch
    {
        "정상" => Severity.Normal,
        "경증" => Severity.Mild,
        "중등도" => Severity.Moderate,
        "중증" => Severity.Severe,
        _ => Severity.Unknown,
    };
}

public static class SeverityColors
{
    public static Color For(Severity severity) => severity switch
    {
        Severity.Normal => Color.FromArgb(46, 204, 113),
        Severity.Mild => Color.FromArgb(241, 196, 15),
        Severity.Moderate => Color.FromArgb(230, 126, 34),
        Severity.Severe => Color.FromArgb(231, 76, 60),
        _ => Color.FromArgb(149, 165, 166),
    };
}
