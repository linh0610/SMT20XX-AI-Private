using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace LB3EN
{
    [BepInPlugin(Guid, "Last Bible: New Testament III English", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "lastbible3.en";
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

            TryPatch(harmony, typeof(DrawStringPatch), DrawStringPatch.TargetMethod(), ref ok, ref failed);
            TryPatch(harmony, typeof(GtWndTextPatch), GtWndTextPatch.TargetMethod(), ref ok, ref failed);
            TryPatch(harmony, typeof(GtWndSelectPatch), GtWndSelectPatch.TargetMethod(), ref ok, ref failed);
            TryPatch(harmony, typeof(Map2DGetStringPatch), Map2DGetStringPatch.TargetMethod(), ref ok, ref failed);
            TryPatch(harmony, typeof(XInputDpadAxisPatch), null, ref ok, ref failed);
            TryPatch(harmony, typeof(XInputDpadKeyPatch), null, ref ok, ref failed);
            TryPatch(harmony, typeof(XInputDpadKeyDownPatch), null, ref ok, ref failed);

            Log.LogInfo($"Last Bible: New Testament III English {Version}: {TranslationTable.ExactCount} exact, {TranslationTable.LineCount} line, {TranslationTable.NormCount} norm keys loaded; patches {ok} ok, {failed} failed");
            WatchTables(stringsDir);
        }

        private static void TryPatch(Harmony harmony, Type patchType, System.Reflection.MethodBase explicitTarget, ref int ok, ref int failed)
        {
            if (explicitTarget == null && patchType.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0)
                return;
            try
            {
                harmony.CreateClassProcessor(patchType).Patch();
                ok++;
            }
            catch (Exception e)
            {
                failed++;
                Log.LogError($"Patch {patchType.Name} failed: {e.InnerException?.Message ?? e.Message}");
            }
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
            XInputDpad.Poll();

            if (!reloadPending) return;
            if (reloadAt == 0) { reloadAt = Time.realtimeSinceStartup + 1f; return; }
            if (Time.realtimeSinceStartup < reloadAt) return;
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
        // Safe character width inside the 240x240 G-MODE window without clipping left/right borders
        private const int WrapWidth = 26;
        private const int MaxCacheEntries = 4096;

        private static readonly Regex TagRegex = new Regex(@"\[(?:n|m|%000|\*name\d+|#\d+)\]", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new Regex(@"[\s\u3000]+", RegexOptions.Compiled);

        private static Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> lines = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> normalized = new Dictionary<string, string>(StringComparer.Ordinal);

        // O(1) runtime caches to eliminate repeated regex/wrapping allocations on every frame
        private static readonly Dictionary<string, string> drawCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> windowCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> loggedUntranslated = new HashSet<string>(StringComparer.Ordinal);
        private static readonly object cacheLock = new object();

        public static int ExactCount => exact.Count;
        public static int LineCount => lines.Count;
        public static int NormCount => normalized.Count;

        public static void Load(string stringsDir)
        {
            var nextExact = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextLines = new Dictionary<string, string>(StringComparer.Ordinal);
            var nextNorm = new Dictionary<string, string>(StringComparer.Ordinal);

            if (Directory.Exists(stringsDir))
            {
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

                        // Never register 1-char keys created by stripping tags (e.g. "[*name0]ãŒ" -> "ãŒ")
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
            }

            exact = nextExact;
            lines = nextLines;
            normalized = nextNorm;
            lock (cacheLock)
            {
                drawCache.Clear();
                windowCache.Clear();
            }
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

        // Fast-path translation for Graph2D.DrawString / StGraphics.DrawString
        public static string Translate(string input)
        {
            // Skip null, empty, and 1-char DrawChar calls immediately (zero allocations on hot path!)
            if (string.IsNullOrEmpty(input) || input.Length < 2) return input;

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

        // Translates full dialogue/window text (and optionally wraps cleanly to WrapWidth)
        public static string TranslateWindowText(string input, bool wrap)
        {
            if (string.IsNullOrEmpty(input) || input.Length < 2) return input;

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
                {
                    cur.Append(w);
                }
                else if (cur.Length + 1 + w.Length <= maxLen)
                {
                    cur.Append(' ').Append(w);
                }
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
            lock (cacheLock)
            {
                if (!loggedUntranslated.Add(s)) return;
                try { File.AppendAllText(Plugin.UntranslatedPath, s.Replace("\n", "\\n") + Environment.NewLine, Encoding.UTF8); }
                catch { }
            }
        }

        private static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t");
    }

    [HarmonyPatch]
    internal static class DrawStringPatch
    {
        internal static System.Reflection.MethodBase TargetMethod()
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

        static void Prefix(ref string str) => str = TranslationTable.Translate(str);
    }

    // Primary hook: GT_Wnd.Text(string, int[]) â€” wraps cleanly ONCE right before rendering
    [HarmonyPatch]
    internal static class GtWndTextPatch
    {
        internal static System.Reflection.MethodBase TargetMethod()
        {
            var type = AccessTools.TypeByName("GT_Wnd");
            if (type == null) return null;
            return AccessTools.Method(type, "Text", new[] { typeof(string), typeof(int[]) });
        }

        static void Prefix(ref string textDat)
        {
            if (!string.IsNullOrEmpty(textDat))
                textDat = TranslationTable.TranslateWindowText(textDat, wrap: true);
        }
    }

    [HarmonyPatch]
    internal static class GtWndSelectPatch
    {
        internal static System.Reflection.MethodBase TargetMethod()
        {
            var type = AccessTools.TypeByName("GT_Wnd");
            if (type == null) return null;
            return AccessTools.Method(type, "Select", new[] { typeof(int), typeof(int), typeof(string[]) });
        }

        static void Prefix(string[] selText)
        {
            if (selText == null) return;
            for (int i = 0; i < selText.Length; i++)
            {
                if (!string.IsNullOrEmpty(selText[i]))
                    selText[i] = TranslationTable.TranslateWindowText(selText[i], wrap: false);
            }
        }
    }

    // Decodes Shift-JIS map scripts without double-wrapping (GT_Wnd.Text wraps once to exact width)
    [HarmonyPatch]
    internal static class Map2DGetStringPatch
    {
        internal static System.Reflection.MethodBase TargetMethod()
        {
            var type = AccessTools.TypeByName("Map2D");
            if (type == null) return null;
            return AccessTools.Method(type, "Get_string", Type.EmptyTypes);
        }

        static void Postfix(ref string __result)
        {
            if (!string.IsNullOrEmpty(__result))
                __result = TranslationTable.TranslateWindowText(__result, wrap: false);
        }
    }

    // Optimized XInput D-pad fix: only re-scans disconnected slots every 2 seconds
    internal static class XInputDpad
    {
        private const ushort DPAD_UP = 0x0001;
        private const ushort DPAD_DOWN = 0x0002;
        private const ushort DPAD_LEFT = 0x0004;
        private const ushort DPAD_RIGHT = 0x0008;

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);

        private static ushort prevButtons;
        private static ushort curButtons;
        private static bool xinputAvailable = true;
        private static readonly bool[] connected = new bool[4];
        private static float nextRescanAt;

        public static void Poll()
        {
            if (!xinputAvailable) return;
            try
            {
                bool rescan = Time.realtimeSinceStartup >= nextRescanAt;
                if (rescan) nextRescanAt = Time.realtimeSinceStartup + 2f;

                prevButtons = curButtons;
                curButtons = 0;
                for (uint i = 0; i < 4; i++)
                {
                    if (!connected[i] && !rescan) continue;
                    if (XInputGetState(i, out var st) == 0)
                    {
                        connected[i] = true;
                        curButtons |= st.Gamepad.wButtons;
                    }
                    else
                    {
                        connected[i] = false;
                    }
                }
            }
            catch
            {
                xinputAvailable = false;
            }
        }

        public static bool Held(ushort mask) => (curButtons & mask) != 0;
        public static bool Down(ushort mask) => (curButtons & mask) != 0 && (prevButtons & mask) == 0;

        public static float VerticalOverride() => Held(DPAD_UP) ? 1f : Held(DPAD_DOWN) ? -1f : 0f;
        public static float HorizontalOverride() => Held(DPAD_RIGHT) ? 1f : Held(DPAD_LEFT) ? -1f : 0f;

        public static bool KeyHeld(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.UpArrow: return Held(DPAD_UP);
                case KeyCode.DownArrow: return Held(DPAD_DOWN);
                case KeyCode.LeftArrow: return Held(DPAD_LEFT);
                case KeyCode.RightArrow: return Held(DPAD_RIGHT);
                default: return false;
            }
        }

        public static bool KeyDown(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.UpArrow: return Down(DPAD_UP);
                case KeyCode.DownArrow: return Down(DPAD_DOWN);
                case KeyCode.LeftArrow: return Down(DPAD_LEFT);
                case KeyCode.RightArrow: return Down(DPAD_RIGHT);
                default: return false;
            }
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetAxisRaw), new[] { typeof(string) })]
    internal static class XInputDpadAxisPatch
    {
        static void Postfix(string axisName, ref float __result)
        {
            if (axisName == "Vertical")
            {
                var v = XInputDpad.VerticalOverride();
                if (v != 0f) __result = v;
            }
            else if (axisName == "Horizontal")
            {
                var h = XInputDpad.HorizontalOverride();
                if (h != 0f) __result = h;
            }
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetKey), new[] { typeof(KeyCode) })]
    internal static class XInputDpadKeyPatch
    {
        static void Postfix(KeyCode key, ref bool __result)
        {
            if (!__result && XInputDpad.KeyHeld(key)) __result = true;
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(KeyCode) })]
    internal static class XInputDpadKeyDownPatch
    {
        static void Postfix(KeyCode key, ref bool __result)
        {
            if (!__result && XInputDpad.KeyDown(key)) __result = true;
        }
    }
}

