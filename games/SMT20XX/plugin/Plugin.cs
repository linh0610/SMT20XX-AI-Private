using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace SMT20XXEN
{
    [BepInPlugin(Guid, "Shin Megami Tensei 20XX English", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "smt20xx.en";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
        internal static string Dir;
        internal static string UntranslatedPath;

        private FileSystemWatcher watcher;
        private volatile bool reloadPending;
        private float reloadAt;

        private void Awake()
        {
            Log = Logger;
            Dir = Path.GetDirectoryName(Info.Location);
            UntranslatedPath = Path.Combine(Dir, "untranslated.txt");

            var stringsDir = Path.Combine(Dir, "strings");
            TranslationTable.Load(stringsDir);

            var harmony = new Harmony(Guid);
            int ok = 0, failed = 0;
            foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                    ok++;
                }
                catch (Exception e)
                {
                    failed++;
                    Log.LogError($"Patch {type.Name} failed: {e.InnerException?.Message ?? e.Message}");
                }
            }

            Log.LogInfo($"SMT 20XX English {Version}: {TranslationTable.ExactCount} strings loaded; patches {ok} ok, {failed} failed");
            WatchTables(stringsDir);
        }

        private void WatchTables(string dir)
        {
            if (!Directory.Exists(dir)) return;
            watcher = new FileSystemWatcher(dir, "*.tsv")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
            };
            FileSystemEventHandler onChange = (_, __) => reloadPending = true;
            watcher.Changed += onChange;
            watcher.Created += onChange;
            watcher.EnableRaisingEvents = true;
        }

        private void Update()
        {
            if (!reloadPending) return;
            if (reloadAt == 0) { reloadAt = UnityEngine.Time.realtimeSinceStartup + 1f; return; }
            if (UnityEngine.Time.realtimeSinceStartup < reloadAt) return;
            reloadPending = false;
            reloadAt = 0;
            try
            {
                TranslationTable.Load(Path.Combine(Dir, "strings"));
                Log.LogInfo($"Hot-reloaded {TranslationTable.ExactCount} strings");
            }
            catch (Exception e)
            {
                Log.LogError($"Hot reload failed: {e.Message}");
            }
        }
    }

    internal static class TranslationTable
    {
        private static Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> trimmed = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> loggedUntranslated = new HashSet<string>(StringComparer.Ordinal);
        private static readonly object logLock = new object();

        public static int ExactCount => exact.Count;

        public static void Load(string stringsDir)
        {
            var nextExact = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextTrimmed = new Dictionary<string, string>(StringComparer.Ordinal);

            if (!Directory.Exists(stringsDir))
            {
                exact = nextExact;
                trimmed = nextTrimmed;
                return;
            }

            foreach (var file in Directory.GetFiles(stringsDir, "*.tsv"))
            {
                foreach (var rawLine in File.ReadAllLines(file, Encoding.UTF8))
                {
                    if (string.IsNullOrEmpty(rawLine) || rawLine[0] == '#') continue;
                    var cols = rawLine.Split('\t');
                    if (cols.Length < 3) continue;

                    var jp = Unescape(cols[1]);
                    var en = Unescape(cols[2]);
                    if (string.IsNullOrEmpty(jp) || string.IsNullOrEmpty(en)) continue;

                    nextExact[jp] = en;
                    var jpTrim = jp.Trim();
                    if (!string.IsNullOrEmpty(jpTrim) && !nextTrimmed.ContainsKey(jpTrim))
                        nextTrimmed[jpTrim] = en;

                    // Also register individual lines so DrawString calls per line match cleanly
                    var jpLines = jp.Split('\n');
                    var enLines = en.Split('\n');
                    if (jpLines.Length == enLines.Length && jpLines.Length > 1)
                    {
                        for (int i = 0; i < jpLines.Length; i++)
                        {
                            var ljp = jpLines[i].Trim();
                            var len = enLines[i];
                            if (!string.IsNullOrEmpty(ljp) && !string.IsNullOrEmpty(len) && !nextTrimmed.ContainsKey(ljp))
                                nextTrimmed[ljp] = len;
                        }
                    }
                }
            }

            exact = nextExact;
            trimmed = nextTrimmed;
        }

        public static string Translate(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            if (exact.TryGetValue(input, out var en)) return en;

            var t = input.Trim();
            if (trimmed.TryGetValue(t, out en))
            {
                // Preserve leading/trailing whitespace if present
                var lead = input.Length - input.TrimStart().Length;
                var trail = input.Length - input.TrimEnd().Length;
                return input.Substring(0, lead) + en + input.Substring(input.Length - trail);
            }

            if (ContainsJapanese(input))
                LogUntranslated(input);

            return input;
        }

        private static bool ContainsJapanese(string s)
        {
            foreach (char c in s)
            {
                if ((c >= '\u3040' && c <= '\u30FF') || (c >= '\u4E00' && c <= '\u9FFF'))
                    return true;
            }
            return false;
        }

        private static void LogUntranslated(string s)
        {
            lock (logLock)
            {
                if (!loggedUntranslated.Add(s)) return;
                try
                {
                    File.AppendAllText(Plugin.UntranslatedPath, s.Replace("\n", "\\n") + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // Ignore logging failures in game loop
                }
            }
        }

        private static string Unescape(string s)
        {
            return s.Replace("\\n", "\n").Replace("\\t", "\t");
        }
    }

    [HarmonyPatch]
    internal static class DrawStringPatch
    {
        static System.Reflection.MethodBase TargetMethod()
        {
            var type = AccessTools.TypeByName("StGraphics");
            if (type == null) return null;
            foreach (var m in AccessTools.GetDeclaredMethods(type))
            {
                if (m.Name != "DrawString") continue;
                var ps = m.GetParameters();
                if (ps.Length >= 1 && ps[0].ParameterType == typeof(string))
                    return m;
            }
            return null;
        }

        static void Prefix(ref string str)
        {
            str = TranslationTable.Translate(str);
        }
    }
}
