using System.Text;

namespace POE2Radar.Overlay.Web;

internal static class DashboardLocalization
{
    public static readonly string TraditionalChineseJson = Read("DashboardTranslations.zh-TW.json", "{}");
    public static readonly string ConfigNotes = Read("ConfigNotes.js", "");
    public static readonly string MapPreview = Read("MapPreview.js", "");
    public static readonly string Script = Read("DashboardLocalization.js", "");

    private static string Read(string file, string fallback)
    {
        using var stream = typeof(DashboardLocalization).Assembly.GetManifestResourceStream(
            $"POE2Radar.Overlay.Web.{file}");
        if (stream is null)
        {
            Console.Error.WriteLine($"Dashboard resource not found: {file}");
            return fallback;
        }
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
