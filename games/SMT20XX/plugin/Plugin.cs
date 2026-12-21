using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace SMT20XXEN
{
    [BepInPlugin(Guid, "Shin Megami Tensei 20XX English", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "smt20xx.en";
        public const string Version = "0.3.0";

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

            Log.LogInfo($"SMT 20XX English {Version}: {TranslationTable.ExactCount} exact, {TranslationTable.LineCount} line, {TranslationTable.NormCount} norm keys loaded; patches {ok} ok, {failed} failed");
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
                Log.LogInfo($"Hot-reloaded {TranslationTable.ExactCount} exact, {TranslationTable.LineCount} line, {TranslationTable.NormCount} norm keys");
            }
            catch (Exception e)
            {
                Log.LogError($"Hot reload failed: {e.Message}");
            }
        }
    }

    internal static class TranslationTable
    {
        private static readonly Regex TagRegex = new Regex(@"<(?:FFF[0-9A-F]|FF[0-9A-F]{2}(?::[0-9a-fA-F]+)?|YESNO:0x[0-9a-fA-F]+|END|WEND)>", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new Regex(@"[\s\u3000]+", RegexOptions.Compiled);

        private static Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> lines = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> normalized = new Dictionary<string, string>(StringComparer.Ordinal);
        private static List<KeyValuePair<string, string>> prefixList = new List<KeyValuePair<string, string>>();
        private static readonly Dictionary<string, string> prefixCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> loggedUntranslated = new HashSet<string>(StringComparer.Ordinal);
        private static readonly object logLock = new object();

        public static int ExactCount => exact.Count;
        public static int LineCount => lines.Count;
        public static int NormCount => normalized.Count;

        public static void Load(string stringsDir)
        {
            var nextExact = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextLines = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextNorm = new Dictionary<string, string>(StringComparer.Ordinal);

            if (!Directory.Exists(stringsDir))
            {
                exact = nextExact;
                lines = nextLines;
                normalized = nextNorm;
                prefixList = new List<KeyValuePair<string, string>>();
                prefixCache.Clear();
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

                    var jpClean = StripTags(jp);
                    var enClean = StripTags(en);

                    nextExact[jp] = enClean;
                    if (!string.IsNullOrEmpty(jpClean))
                    {
                        nextExact[jpClean] = enClean;
                        RegisterNormalized(nextNorm, jpClean, enClean);
                    }

                    var jpLines = jpClean.Split('\n');
                    var enLines = enClean.Split('\n');
                    if (jpLines.Length == enLines.Length)
                    {
                        for (int i = 0; i < jpLines.Length; i++)
                        {
                            var ljp = CleanRaw(jpLines[i]);
                            var len = CleanRaw(enLines[i]);
                            if (string.IsNullOrEmpty(ljp) || string.IsNullOrEmpty(len)) continue;
                            if (!nextLines.ContainsKey(ljp))
                                nextLines[ljp] = len;
                            RegisterNormalized(nextNorm, ljp, len);
                        }
                    }
                    else
                    {
                        var flatJp = CleanRaw(jpClean);
                        if (!string.IsNullOrEmpty(flatJp) && !nextLines.ContainsKey(flatJp))
                            nextLines[flatJp] = CleanRaw(enClean);
                    }
                }
            }

            // Build sorted list for typewriter prefix lookup (longest JP first only on tie? Actually shortest JP first matches exact line fastest!)
            var nextPrefix = new List<KeyValuePair<string, string>>(nextNorm);
            nextPrefix.Sort((a, b) => a.Key.Length.CompareTo(b.Key.Length));

            exact = nextExact;
            lines = nextLines;
            normalized = nextNorm;
            prefixList = nextPrefix;
            lock (logLock)
            {
                prefixCache.Clear();
            }
        }

        private static void RegisterNormalized(Dictionary<string, string> dict, string jp, string en)
        {
            var key = Normalize(jp);
            if (!string.IsNullOrEmpty(key) && !dict.ContainsKey(key))
                dict[key] = en;
        }

        private static string StripTags(string s)
        {
            return TagRegex.Replace(s, "");
        }

        // SMT 20XX passes fixed-size Shift-JIS buffers converted to C# strings WITH trailing '\0' bytes!
        private static string CleanRaw(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int nul = s.IndexOf('\0');
            if (nul >= 0) s = s.Substring(0, nul);
            return s.Trim();
        }

        private static string Normalize(string s)
        {
            return MultiSpaceRegex.Replace(CleanRaw(s), " ");
        }

        public static string Translate(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;

            // Strip null-terminated padding immediately
            var cleaned = CleanRaw(input);
            if (cleaned.Length == 0) return input;

            // 1. Exact match (with or without trailing \0 padding)
            if (exact.TryGetValue(cleaned, out var en)) return en;

            // 2. Per-line match
            if (lines.TryGetValue(cleaned, out en)) return en;

            // 3. Space-normalized match (full-width vs half-width spaces)
            var norm = Normalize(cleaned);
            if (normalized.TryGetValue(norm, out en)) return en;

            // 4. Typewriter prefix match: game draws "男の", "男の声", "…起きろ" char-by-char!
            var typed = TryTypewriterPrefix(norm);
            if (typed != null) return typed;

            if (ContainsJapanese(cleaned))
                LogUntranslated(cleaned);

            return input;
        }

        private static string TryTypewriterPrefix(string norm)
        {
            // Never prefix-match 1-2 char strings (prevents corrupting name-entry/menu characters!)
            if (norm.Length < 3 || norm.Length > 40) return null;
            lock (logLock)
            {
                if (prefixCache.TryGetValue(norm, out var cached)) return cached;
            }

            // First try shortest key that starts with this prefix (and doesn't contain newlines)
            string result = null;
            for (int i = 0; i < prefixList.Count; i++)
            {
                var kv = prefixList[i];
                if (kv.Key.Length <= norm.Length) continue;
                if (kv.Key.IndexOf('\n') >= 0) continue;
                if (kv.Key.StartsWith(norm, StringComparison.Ordinal))
                {
                    float frac = (float)norm.Length / kv.Key.Length;
                    int chars = Math.Max(1, (int)Math.Ceiling(kv.Value.Length * frac));
                    if (chars > kv.Value.Length) chars = kv.Value.Length;
                    result = kv.Value.Substring(0, chars);
                    break;
                }
            }

            lock (logLock)
            {
                if (prefixCache.Count > 4096) prefixCache.Clear();
                prefixCache[norm] = result;
            }
            return result;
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
