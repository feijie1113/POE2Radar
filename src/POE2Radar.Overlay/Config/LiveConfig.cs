using System.Text;
using System.Text.Json;
using POE2Radar.Overlay.Web;

namespace POE2Radar.Overlay.Config;

// The dashboard and the background poller share a fixed list, never a caller-supplied path.
// All parsing, backups and disk I/O happen off the render loop.
internal sealed class LiveConfig : IDisposable
{
    private sealed class Section(string path)
    {
        internal readonly string Path = path;
        internal string Disk = "", Good = "", Model = "";
        internal string? Error;
        internal long Revision;
        internal (long Time, long Size) Stamp;
    }

    private readonly RadarSettings _settings;
    private readonly DisplayRules _rules;
    private readonly LiveSections _sections;
    private readonly Dictionary<string, Section> _files;
    private readonly string? _archive;
    private readonly System.Threading.Timer? _timer;
    private bool _disposed;
    private (int Settings, int Rules) _generation;
    internal readonly object Gate = new();
    internal sealed record View(string Text, long Revision, string? Error, bool Backup);
    private const int Limit = 1024 * 1024;

    internal LiveConfig(RadarSettings settings, DisplayRules rules, string directory,
        bool watch = true, string? archive = null, bool import = false)
    {
        _settings = settings;
        _rules = rules;
        _sections = new(settings, rules);
        _archive = archive;
        _files = LiveSections.Names.ToDictionary(n => n, n => new Section(Path.Combine(directory, n + ".json")));
        foreach (var (name, f) in _files)
        {
            try
            {
                f.Model = f.Good = _sections.Export(name);
                if (import && archive != null && !File.Exists(f.Path))
                {
                    var source = Path.Combine(archive, name + ".json");
                    if (File.Exists(source))
                    {
                        var text = Read(source);
                        _sections.Prepare(name, text);
                        Write(f.Path, text);
                    }
                }
                Sync(name, f, true);
                if (f.Error == null) Archive(f);
            }
            catch (Exception ex) { f.Error = ex.Message; }
        }
        if (watch) _timer = new(_ => Poll(), null, 650, 650);
    }

    private static string Read(string path)
    {
        if (new FileInfo(path).Length > Limit) throw new InvalidDataException("設定檔超過 1 MiB");
        return File.ReadAllText(path, new UTF8Encoding(false, true));
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private void Archive(Section f)
    {
        if (_archive == null) return;
        try
        {
            var path = Path.Combine(_archive, Path.GetFileName(f.Path));
            if (!File.Exists(path) || Read(path) != f.Good) Write(path, f.Good);
        }
        catch (Exception ex) { Console.Error.WriteLine($"Config archive: {ex.Message}"); }
    }

    private static (long, long) Stamp(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? (info.LastWriteTimeUtc.Ticks, info.Length) : default;
    }

    private void Accept(Section f, string name, string text, Action? apply, bool external)
    {
        if (Encoding.UTF8.GetByteCount(text) > Limit) throw new InvalidDataException("設定檔超過 1 MiB");
        if (!external && File.Exists(f.Path) && Read(f.Path) != f.Disk)
            throw new InvalidDataException("檔案已變更，請重新載入");
        if (f.Good != text && f.Good.Length != 0) Write(f.Path + ".bak", f.Good);
        if (!external) Write(f.Path, text);
        if (apply != null)
        {
            apply();
            _settings.Save();
        }
        f.Model = _sections.Export(name);
        f.Disk = f.Good = text;
        f.Error = null;
        f.Stamp = Stamp(f.Path);
        f.Revision++;
        Archive(f);
    }

    private void Sync(string name, Section f, bool checkModel, bool force = false)
    {
        try
        {
            var stamp = Stamp(f.Path);
            if (stamp == default)
            {
                Accept(f, name, _sections.Export(name), null, false);
                return;
            }
            if (force || stamp != f.Stamp)
            {
                var text = Read(f.Path);
                if (stamp != Stamp(f.Path)) return;
                if (text != f.Disk || f.Revision == 0)
                {
                    f.Disk = text;
                    f.Stamp = stamp;
                    f.Revision++;
                    var apply = _sections.Prepare(name, text);
                    Accept(f, name, text, text == f.Model ? null : apply, true);
                    return;
                }
                f.Stamp = stamp;
            }
            if (!checkModel || f.Error != null) return;
            var model = _sections.Export(name);
            if (model != f.Model) Accept(f, name, model, null, false);
        }
        catch (Exception ex)
        {
            if (f.Error != ex.Message) Console.Error.WriteLine($"{name}.json: {ex.Message}");
            f.Error = ex.Message;
        }
    }

    internal void Poll()
    {
        lock (Gate)
        {
            if (_disposed) return;
            IconLibrary.Refresh();
            var generation = (_settings.SaveVersion, _rules.Generation);
            foreach (var (name, f) in _files) Sync(name, f, generation != _generation);
            _generation = generation;
        }
    }

    internal object Preview(string name, string text)
    {
        lock (Gate)
        {
            if (_disposed || !_files.ContainsKey(name)) throw new InvalidDataException("未知設定檔");
            return _sections.Preview(name, text);
        }
    }

    internal View Editor(string name, string action = "read", long revision = -1, string? text = null)
    {
        lock (Gate)
        {
            if (_disposed || !_files.TryGetValue(name, out var f)) throw new InvalidDataException("未知設定檔");
            Sync(name, f, true, true);
            if (action != "read")
            {
                if (revision != f.Revision) throw new InvalidOperationException("設定已在別處變更，請先重新載入");
                if (action == "restore") text = f.Error != null ? f.Good : Read(f.Path + ".bak");
                if (text == null || action is not ("save" or "restore" or "validate")) throw new InvalidDataException("無效操作");
                var apply = _sections.Prepare(name, text);
                if (action == "validate") return new(text, f.Revision, null, File.Exists(f.Path + ".bak"));
                Accept(f, name, text, apply, false);
            }
            // Show new defaults alongside imported diagnostics without rewriting a user's file on read.
            var editorText = name == "diagnostics" && f.Error == null ? f.Model : f.Disk;
            return new(editorText, f.Revision, f.Error, f.Error != null || File.Exists(f.Path + ".bak"));
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        lock (Gate)
        {
            Poll();
            _disposed = true;
        }
    }
}
