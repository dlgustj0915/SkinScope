namespace SkinScope.Models;

public enum Severity
{
    Unknown = 0,
    Normal = 1,
    Mild = 2,
    Moderate = 3,
    Severe = 4,
}

public sealed record DiseaseInfo(
    string Key,
    Severity Severity,
    string SeverityLabel,
    string Care,
    string Hospital);

public sealed record Detection(
    string ClassName,
    float Confidence,
    int X1,
    int Y1,
    int X2,
    int Y2,
    DiseaseInfo? Info)
{
    public int Width => X2 - X1;
    public int Height => Y2 - Y1;
}
