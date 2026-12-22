using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace LBEN
{
    public static class Hooks
    {
        private const int WrapWidth = 26;
        private const int MaxCacheEntries = 4096;

        private static readonly Regex TagRegex = new Regex(@"\[(?:n|m|%000|\*name\d+|#\d+)\]", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new Regex(@"[\s\u3000]+", RegexOptions.Compiled);

        private static readonly object InitLock = new object();
        private static volatile bool initialized;

        private static Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> lines = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> normalized = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> drawCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> windowCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> loggedUntranslated = new HashSet<string>(StringComparer.Ordinal);
        private static readonly object cacheLock = new object();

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
                    // Never crash the game loop on IO errors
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

            exact = nextExact;
            lines = nextLines;
            normalized = nextNorm;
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

                // Never register 1-char keys created by stripping tags (e.g. "[*name0]が" -> "が")
                var jpClean = StripTags(jp);
                var enClean = StripTags(en);

                if (jp.Length >= 2)
                    nextExact[jp] = enClean;
                if (jpClean.Length >= 2)
                {
                    if (jpClean != jp)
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
                        if (ljp.Length < 2 || string.IsNullOrEmpty(len)) continue;
                        if (!nextLines.ContainsKey(ljp))
                            nextLines[ljp] = len;
                        RegisterNormalized(nextNorm, ljp, len);
                    }
                }
            }
        }

        public static string TranslateDrawString(string input)
        {
            if (string.IsNullOrEmpty(input) || input.Length < 2) return input;
            EnsureLoaded();

            lock (cacheLock)
            {
                if (drawCache.TryGetValue(input, out var cached)) return cached;
            }

            var cleaned = CleanRaw(input);
            string result = input;
            if (cleaned.Length >= 2)
            {
                var tr = TranslateExactOrLine(cleaned);
                if (tr != cleaned)
                    result = tr;
                else if (ContainsJapanese(cleaned))
                    LogUntranslated(cleaned);
            }

            lock (cacheLock)
            {
                if (drawCache.Count >= MaxCacheEntries) drawCache.Clear();
                drawCache[input] = result;
            }
            return result;
        }

        public static string TranslateWindowWrap(string input) => TranslateWindowText(input, true);

        public static string TranslateWindowNoWrap(string input) => TranslateWindowText(input, false);

        public static void TranslateSelectArray(string[] items)
        {
            if (items == null) return;
            EnsureLoaded();
            for (int i = 0; i < items.Length; i++)
            {
                if (!string.IsNullOrEmpty(items[i]))
                    items[i] = TranslateWindowText(items[i], false);
            }
        }

        private static string TranslateWindowText(string input, bool wrap)
        {
            if (string.IsNullOrEmpty(input) || input.Length < 2) return input;
            EnsureLoaded();

            var cacheKey = wrap ? "W:" + input : "N:" + input;
            lock (cacheLock)
            {
                if (windowCache.TryGetValue(cacheKey, out var cached)) return cached;
            }

            var cleaned = CleanRaw(input);
            string result = input;
            if (cleaned.Length >= 2)
            {
                string sep = cleaned.Contains("[n]") ? "[n]" : "\n";
                if (exact.TryGetValue(cleaned, out var en))
                {
                    result = wrap ? WrapLines(en, sep, WrapWidth) : en;
                }
                else
                {
                    var norm = Normalize(cleaned);
                    if (normalized.TryGetValue(norm, out en))
                    {
                        result = wrap ? WrapLines(en, sep, WrapWidth) : en;
                    }
                    else
                    {
                        var parts = cleaned.Split(new[] { sep }, StringSplitOptions.None);
                        bool anyChanged = false;
                        for (int i = 0; i < parts.Length; i++)
                        {
                            var p = parts[i].Trim();
                            if (p.Length < 2) continue;
                            var tr = TranslateExactOrLine(p);
                            if (tr != p)
                            {
                                parts[i] = wrap ? WrapSingleLine(tr, sep, WrapWidth) : tr;
                                anyChanged = true;
                            }
                            else if (ContainsJapanese(p))
                            {
                                LogUntranslated(p);
                            }
                        }
                        if (anyChanged)
                            result = string.Join(sep, parts);
                    }
                }
            }

            lock (cacheLock)
            {
                if (windowCache.Count >= MaxCacheEntries) windowCache.Clear();
                windowCache[cacheKey] = result;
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

        private static string TranslateExactOrLine(string cleaned)
        {
            if (exact.TryGetValue(cleaned, out var en)) return en;
            if (lines.TryGetValue(cleaned, out en)) return en;
            var norm = Normalize(cleaned);
            if (normalized.TryGetValue(norm, out en)) return en;
            return cleaned;
        }

        private static string WrapLines(string text, string sep, int maxLen)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLen) return text;
            var parts = text.Split(new[] { sep }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
                parts[i] = WrapSingleLine(parts[i], sep, maxLen);
            return string.Join(sep, parts);
        }

        private static string WrapSingleLine(string line, string sep, int maxLen)
        {
            if (string.IsNullOrEmpty(line) || line.Length <= maxLen) return line;
            var words = line.Split(' ');
            var outLines = new List<string>(words.Length / 3 + 1);
            var cur = new StringBuilder(maxLen);
            foreach (var w in words)
            {
                if (cur.Length == 0)
                    cur.Append(w);
                else if (cur.Length + 1 + w.Length <= maxLen)
                    cur.Append(' ').Append(w);
                else
                {
                    outLines.Add(cur.ToString());
                    cur.Length = 0;
                    cur.Append(w);
                }
            }
            if (cur.Length > 0) outLines.Add(cur.ToString());
            return string.Join(sep, outLines);
        }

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
            lock (cacheLock)
            {
                if (!loggedUntranslated.Add(s)) return;
                try { File.AppendAllText(untranslatedPath, s.Replace("\n", "\\n") + Environment.NewLine, Encoding.UTF8); }
                catch { }
            }
        }

        private static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t");
    }
}
