using System.Globalization;

namespace POE2Radar.Overlay.Config;

/// <summary>Parse once per settings change. The renderer reads a complete palette without allocating.</summary>
internal sealed class RainbowPalette
{
    internal const int MaxColors = 24;
    internal static RainbowPalette Default { get; } = new(
        ["#78FAFF", "#AC91FF", "#FF99E7", "#FF666E", "#FFFF78", "#58FFC2"]);

    private readonly (byte R, byte G, byte B)[] _colors;
    internal int Count => _colors.Length;
    internal (byte R, byte G, byte B) this[int index] => _colors[index];
    internal string[] HexColors => _colors.Select(c => $"#{c.R:X2}{c.G:X2}{c.B:X2}").ToArray();

    private RainbowPalette(string[] hex)
    {
        _colors = new (byte, byte, byte)[hex.Length];
        for (int i = 0; i < hex.Length; i++)
        {
            int rgb = int.Parse(hex[i].AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            _colors[i] = ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }
    }

    internal static RainbowPalette From(string[]? colors)
    {
        if (colors is not { Length: > 0 and <= MaxColors } ||
            colors.Any(c => c is not { Length: 7 } || c[0] != '#' || !c.Skip(1).All(char.IsAsciiHexDigit)))
            return Default;
        return new RainbowPalette(colors);
    }
}
