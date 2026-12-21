using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorPin
{
    internal enum PlaceMode { Relative, Center, Maximize, Fill }

    /// <summary>"When &lt;app&gt; opens a window, put it on &lt;monitor&gt; like &lt;mode&gt;."</summary>
    internal sealed class Rule
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12);
        public bool Enabled = true;
        /// <summary>Process name without ".exe", matched case-insensitively (e.g. "notepad").</summary>
        public string Process = "";
        public string ExePath = "";
        public string AppName = "";
        /// <summary>Optional: only windows whose title contains this text.</summary>
        public string TitleContains = "";
        // Target monitor: matched by device path first, then EDID name, then GDI name, so a rule survives re-ordering.
        public string MonitorPath = "";
        public string MonitorName = "";
        public string MonitorGdi = "";
        public PlaceMode Mode = PlaceMode.Maximize;
        public bool FirstWindowOnly;
        public int DelayMs;

        public string ExeFile => (Process ?? "") + ".exe";
        public string Label => string.IsNullOrWhiteSpace(AppName) ? Process : AppName;

        public void SetMonitor(MonitorInfo m)
        {
            MonitorPath = m.DevicePath ?? "";
            MonitorName = m.FriendlyName ?? "";
            MonitorGdi = m.GdiName ?? "";
        }

        public MonitorInfo ResolveMonitor(IList<MonitorInfo> mons)
        {
            if (!string.IsNullOrEmpty(MonitorPath))
            {
                var m = mons.FirstOrDefault(x => x.DevicePath.Equals(MonitorPath, StringComparison.OrdinalIgnoreCase));
                if (m != null) return m;
            }
            if (!string.IsNullOrEmpty(MonitorName))
            {
                var same = mons.Where(x => x.FriendlyName.Equals(MonitorName, StringComparison.OrdinalIgnoreCase)).ToList();
                if (same.Count == 1) return same[0];
                if (same.Count > 1) return same.FirstOrDefault(x => x.GdiName.Equals(MonitorGdi, StringComparison.OrdinalIgnoreCase)) ?? same[0];
            }
            if (!string.IsNullOrEmpty(MonitorGdi) && string.IsNullOrEmpty(MonitorPath))
                return mons.FirstOrDefault(x => x.GdiName.Equals(MonitorGdi, StringComparison.OrdinalIgnoreCase));
            return null;
        }

        public bool Matches(string process, string title)
        {
            if (!process.Equals(Process ?? "", StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrWhiteSpace(TitleContains) && (title ?? "").IndexOf(TitleContains.Trim(), StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        public Rule Clone() => (Rule)MemberwiseClone();

        public static string ModeName(PlaceMode m)
        {
            switch (m)
            {
                case PlaceMode.Relative: return "Same spot";
                case PlaceMode.Center: return "Center";
                case PlaceMode.Fill: return "Fill screen";
                default: return "Maximize";
            }
        }
    }

    internal sealed class Settings
    {
        public List<Rule> Rules = new List<Rule>();
        public bool Paused;

        public bool ReadOnly;
        [ScriptIgnore] public bool IsNew = true;

        /// <summary>Portable mode: a settings.json next to MonitorPin.exe wins over %APPDATA%.</summary>
        public static string Dir
        {
            get
            {
                try
                {
                    var exeDir = Path.GetDirectoryName(Application.ExecutablePath);
                    if (File.Exists(Path.Combine(exeDir, "settings.json"))) return exeDir;
                }
                catch { }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorPin");
            }
        }
        public static string FilePath => Path.Combine(Dir, "settings.json");

        sealed class Dto
        {
            public int Version { get; set; } = 1;
            public bool Paused { get; set; }
            public List<Dictionary<string, object>> Rules { get; set; } = new List<Dictionary<string, object>>();
        }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                s.IsNew = false;
                var js = new JavaScriptSerializer();
                var d = js.Deserialize<Dto>(File.ReadAllText(FilePath, Encoding.UTF8));
                if (d == null) return s;
                s.Paused = d.Paused;
                foreach (var r in d.Rules ?? new List<Dictionary<string, object>>())
                {
                    string S(string k) => r.TryGetValue(k, out var v) && v != null ? Convert.ToString(v) : "";
                    bool B(string k, bool def) => r.TryGetValue(k, out var v) && v is bool b ? b : def;
                    int I(string k) => r.TryGetValue(k, out var v) && v != null && int.TryParse(Convert.ToString(v), out int i) ? i : 0;
                    var rule = new Rule
                    {
                        Id = S("id").Length > 0 ? S("id") : Guid.NewGuid().ToString("N").Substring(0, 12),
                        Enabled = B("enabled", true),
                        Process = S("process"),
                        ExePath = S("exePath"),
                        AppName = S("appName"),
                        TitleContains = S("titleContains"),
                        MonitorPath = S("monitorPath"),
                        MonitorName = S("monitorName"),
                        MonitorGdi = S("monitorGdi"),
                        Mode = Enum.TryParse(S("mode"), true, out PlaceMode pm) ? pm : PlaceMode.Maximize,
                        FirstWindowOnly = B("firstWindowOnly", false),
                        DelayMs = Math.Max(0, Math.Min(10000, I("delayMs"))),
                    };
                    if (rule.Process.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) rule.Process = rule.Process.Substring(0, rule.Process.Length - 4);
                    if (rule.Process.Length > 0) s.Rules.Add(rule);
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            if (ReadOnly) return;
            try
            {
                var d = new Dto { Paused = Paused };
                foreach (var r in Rules)
                    d.Rules.Add(new Dictionary<string, object>
                    {
                        ["id"] = r.Id, ["enabled"] = r.Enabled, ["process"] = r.Process, ["exePath"] = r.ExePath, ["appName"] = r.AppName,
                        ["titleContains"] = r.TitleContains ?? "", ["monitorName"] = r.MonitorName, ["monitorPath"] = r.MonitorPath,
                        ["monitorGdi"] = r.MonitorGdi, ["mode"] = r.Mode.ToString(), ["firstWindowOnly"] = r.FirstWindowOnly, ["delayMs"] = r.DelayMs,
                    });
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, PrettyJson(new JavaScriptSerializer().Serialize(d)), new UTF8Encoding(false));
                IsNew = false;
            }
            catch { }
        }

        /// <summary>Indents the serializer's one-line output so the file is pleasant to hand-edit.</summary>
        static string PrettyJson(string json)
        {
            var sb = new StringBuilder();
            int ind = 0; bool str = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && (i == 0 || json[i - 1] != '\\')) str = !str;
                if (str) { sb.Append(c); continue; }
                switch (c)
                {
                    case '{': case '[':
                        sb.Append(c).Append('\n').Append(' ', ++ind * 2); break;
                    case '}': case ']':
                        sb.Append('\n').Append(' ', --ind * 2).Append(c); break;
                    case ',':
                        sb.Append(c).Append('\n').Append(' ', ind * 2); break;
                    case ':':
                        sb.Append(": "); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }

    internal sealed class ActivityEntry
    {
        public DateTime Time;
        public string Process = "", AppName = "", Monitor = "", Mode = "";
        public bool Ok;
        public string Note = "";
    }

    /// <summary>Last moves, kept in %APPDATA%\MonitorPin\activity.log (process name + monitor only, never window titles).</summary>
    internal static class ActivityLog
    {
        public static readonly List<ActivityEntry> Items = new List<ActivityEntry>();
        public static bool ReadOnly;
        static string FilePath => Path.Combine(Settings.Dir, "activity.log");

        public static void Load()
        {
            Items.Clear();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8).Reverse().Take(50))
                {
                    var p = line.Split('\t');
                    if (p.Length < 7 || !DateTime.TryParse(p[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) continue;
                    Items.Add(new ActivityEntry { Time = t, Process = p[1], AppName = p[2], Monitor = p[3], Mode = p[4], Ok = p[5] == "ok", Note = p[6] });
                }
            }
            catch { }
        }

        public static void Add(ActivityEntry e)
        {
            Items.Insert(0, e);
            if (Items.Count > 50) Items.RemoveRange(50, Items.Count - 50);
            if (ReadOnly) return;
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
                var lines = Items.AsEnumerable().Reverse().Select(x => string.Join("\t", x.Time.ToString("o"), Clean(x.Process), Clean(x.AppName),
                    Clean(x.Monitor), Clean(x.Mode), x.Ok ? "ok" : "fail", Clean(x.Note)));
                File.WriteAllLines(FilePath, lines, new UTF8Encoding(false));
            }
            catch { }
        }
    }

    internal static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "MonitorPin";

        public static bool IsEnabled
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(ValueName) != null; }
                catch { return false; }
            }
        }

        public static void Set(bool enable)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enable) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --background");
                    else k.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }
    }
}
