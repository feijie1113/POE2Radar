using System.Reflection;
using System.Text;

namespace POE2Radar.Overlay.Web;

/// <summary>Loads the dashboard's Traditional Chinese UI strings from an isolated embedded resource.</summary>
internal static class DashboardLocalization
{
    private const string ResourceName = "POE2Radar.Overlay.Web.DashboardTranslations.zh-TW.json";
    private static readonly Lazy<string> TranslationJson = new(LoadTranslationJson);

    public static string TraditionalChineseJson => TranslationJson.Value;

    private static string LoadTranslationJson()
    {
        using var stream = typeof(DashboardLocalization).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            Console.Error.WriteLine($"Dashboard translation resource not found: {ResourceName}");
            return "{}";
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
