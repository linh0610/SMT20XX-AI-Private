using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace SMT20XXEN
{
    public static class Hooks
    {
        private static readonly Regex TagRegex = new Regex(@"<(?:FFF[0-9A-F]|FF[0-9A-F]{2}(?::[0-9a-fA-F]+)?|YESNO:0x[0-9a-fA-F]+|END|WEND)>", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new Regex(@"[\s\u3000]+", RegexOptions.Compiled);

        private static readonly object InitLock = new object();
        private static volatile bool initialized;

        private static Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> lines = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> normalized = new Dictionary<string, string>(StringComparer.Ordinal);
        private static List<KeyValuePair<string, string>> prefixList = new List<KeyValuePair<string, string>>();
        private static readonly Dictionary<string, string> prefixCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> loggedUntranslated = new HashSet<string>(StringComparer.Ordinal);
        private static readonly object logLock = new object();
        private static string untranslatedPath;

        private static void EnsureLoaded()
        {
            if (initialized) return;
            lock (InitLock)
            {
                if (initialized) return;
                try
                {
                    var asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
                    var stringsDir = Path.Combine(asmDir, "EN_strings");
                    untranslatedPath = Path.Combine(asmDir, "en_untranslated.txt");
                    Load(stringsDir);
                }
                catch
                {
                    // Never crash game loop on IO errors
                }
                finally
                {
                    initialized = true;
                }
            }
        }

        private static void Load(string stringsDir)
        {
            var nextExact = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextLines = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextNorm = new Dictionary<string, string>(StringComparer.Ordinal);

            if (Directory.Exists(stringsDir))
            {
                foreach (var file in Directory.GetFiles(stringsDir, "*.tsv"))
                {
                    LoadLines(File.ReadAllLines(file, Encoding.UTF8), nextExact, nextLines, nextNorm);
                }
            }
            else
            {
                // Android / APK fallback: load TSVs embedded directly in the assembly
                var asm = Assembly.GetExecutingAssembly();
                foreach (var resName in asm.GetManifestResourceNames())
                {
                    if (!resName.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase)) continue;
                    using var stream = asm.GetManifestResourceStream(resName);
                    if (stream == null) continue;
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    var content = reader.ReadToEnd();
                    LoadLines(content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None), nextExact, nextLines, nextNorm);
                }
            }

            var nextPrefix = new List<KeyValuePair<string, string>>(nextNorm);
            nextPrefix.Sort((a, b) => a.Key.Length.CompareTo(b.Key.Length));

            exact = nextExact;
            lines = nextLines;
            normalized = nextNorm;
            prefixList = nextPrefix;
        }

        private static void LoadLines(string[] rawLines, Dictionary<string, string> nextExact, Dictionary<string, string> nextLines, Dictionary<string, string> nextNorm)
        {
            foreach (var rawLine in rawLines)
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

        public static string TranslateDrawString(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            EnsureLoaded();

            var cleaned = CleanRaw(input);
            if (cleaned.Length == 0) return input;

            if (exact.TryGetValue(cleaned, out var en)) return en;
            if (lines.TryGetValue(cleaned, out en)) return en;

            var norm = Normalize(cleaned);
            if (normalized.TryGetValue(norm, out en)) return en;

            var typed = TryTypewriterPrefix(norm);
            if (typed != null) return typed;

            if (ContainsJapanese(cleaned))
                LogUntranslated(cleaned);

            return input;
        }

        private static string TryTypewriterPrefix(string norm)
        {
            if (norm.Length < 3 || norm.Length > 40) return null;
            lock (logLock)
            {
                if (prefixCache.TryGetValue(norm, out var cached)) return cached;
            }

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

        private static void RegisterNormalized(Dictionary<string, string> dict, string jp, string en)
        {
            var key = Normalize(jp);
            if (!string.IsNullOrEmpty(key) && !dict.ContainsKey(key))
                dict[key] = en;
        }

        private static string StripTags(string s) => TagRegex.Replace(s, "");

        private static string CleanRaw(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int nul = s.IndexOf('\0');
            if (nul >= 0) s = s.Substring(0, nul);
            return s.Trim();
        }

        private static string Normalize(string s) => MultiSpaceRegex.Replace(CleanRaw(s), " ");

        private static bool ContainsJapanese(string s)
        {
            foreach (char c in s)
                if ((c >= '\u3040' && c <= '\u30FF') || (c >= '\u4E00' && c <= '\u9FFF'))
                    return true;
            return false;
        }

        private static void LogUntranslated(string s)
        {
            if (string.IsNullOrEmpty(untranslatedPath)) return;
            lock (logLock)
            {
                if (!loggedUntranslated.Add(s)) return;
                try { File.AppendAllText(untranslatedPath, s.Replace("\n", "\\n") + Environment.NewLine, Encoding.UTF8); }
                catch { }
            }
        }

        private static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t");
    }
}
