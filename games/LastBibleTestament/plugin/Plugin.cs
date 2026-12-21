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

namespace LB1EN
{
    [BepInPlugin(Guid, "Last Bible: New Testament English", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "lastbible1.en";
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
            var drawStr = DrawStringPatch.TargetMethod();
            if (drawStr != null)
            {
                try { harmony.CreateClassProcessor(typeof(DrawStringPatch)).Patch(); ok++; }
                catch (Exception e) { failed++; Log.LogError($"Patch DrawStringPatch failed: {e.InnerException?.Message ?? e.Message}"); }
            }
            var drawStr2 = DrawString2Patch.TargetMethod();
            if (drawStr2 != null)
            {
                try { harmony.CreateClassProcessor(typeof(DrawString2Patch)).Patch(); ok++; }
                catch (Exception e) { failed++; Log.LogError($"Patch DrawString2Patch failed: {e.InnerException?.Message ?? e.Message}"); }
            }
            // Full-line dialogue / battle / shop / menu funnel BEFORE 1-char splitting!
            var gtWndText = GtWndTextPatch.TargetMethod();
            if (gtWndText != null)
            {
                try { harmony.CreateClassProcessor(typeof(GtWndTextPatch)).Patch(); ok++; }
                catch (Exception e) { failed++; Log.LogError($"Patch GtWndTextPatch failed: {e.InnerException?.Message ?? e.Message}"); }
            }
            var gtWndSelect = GtWndSelectPatch.TargetMethod();
            if (gtWndSelect != null)
            {
                try { harmony.CreateClassProcessor(typeof(GtWndSelectPatch)).Patch(); ok++; }
                catch (Exception e) { failed++; Log.LogError($"Patch GtWndSelectPatch failed: {e.InnerException?.Message ?? e.Message}"); }
            }
            var mapGetStr = Map2DGetStringPatch.TargetMethod();
            if (mapGetStr != null)
            {
                try { harmony.CreateClassProcessor(typeof(Map2DGetStringPatch)).Patch(); ok++; }
                catch (Exception e) { failed++; Log.LogError($"Patch Map2DGetStringPatch failed: {e.InnerException?.Message ?? e.Message}"); }
            }
            try { harmony.CreateClassProcessor(typeof(XInputDpadAxisPatch)).Patch(); ok++; }
            catch (Exception e) { failed++; Log.LogError($"Patch XInputDpadAxisPatch failed: {e.InnerException?.Message ?? e.Message}"); }
            try { harmony.CreateClassProcessor(typeof(XInputDpadKeyPatch)).Patch(); ok++; }
            catch (Exception e) { failed++; Log.LogError($"Patch XInputDpadKeyPatch failed: {e.InnerException?.Message ?? e.Message}"); }
            try { harmony.CreateClassProcessor(typeof(XInputDpadKeyDownPatch)).Patch(); ok++; }
            catch (Exception e) { failed++; Log.LogError($"Patch XInputDpadKeyDownPatch failed: {e.InnerException?.Message ?? e.Message}"); }

            Log.LogInfo($"Last Bible: New Testament English {Version}: {TranslationTable.ExactCount} exact, {TranslationTable.LineCount} line, {TranslationTable.NormCount} norm keys loaded; patches {ok} ok, {failed} failed");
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
            XInputDpad.Poll();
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
        private static readonly Regex TagRegex = new Regex(@"\[(?:n|m|%000|\*name\d+|#\d+)\]", RegexOptions.Compiled);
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

                        // Skip any row whose JP key becomes empty or a bare 1-char particle after stripping tags
                        // (e.g. "[*name0]が" MUST NOT become key "が" -> overwrites every "が" in dialogue!)
                        var jpClean = StripTags(jp);
                        var enClean = StripTags(en);

                        if (jp.Length >= 2)
                            nextExact[jp] = enClean;
                        if (jpClean.Length >= 2 && jpClean != jp)
                        {
                            nextExact[jpClean] = enClean;
                            RegisterNormalized(nextNorm, jpClean, enClean);
                        }
                        else if (jpClean.Length >= 2)
                        {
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

        private static string StripTags(string s) => TagRegex.Replace(s, "");

        private static string CleanRaw(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int nul = s.IndexOf('\0');
            if (nul >= 0) s = s.Substring(0, nul);
            return s.Trim();
        }

        private static string Normalize(string s) => MultiSpaceRegex.Replace(CleanRaw(s), " ");

        public static string TranslateWindowText(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            var cleaned = CleanRaw(input);
            if (cleaned.Length == 0) return input;

            // 1. Try whole-block exact match (e.g. messages.tsv with [n] preserved)
            if (exact.TryGetValue(cleaned, out var en)) return WrapLines(en, cleaned.Contains("[n]") ? "[n]" : "\n", 30);
            var norm = Normalize(cleaned);
            if (normalized.TryGetValue(norm, out en)) return WrapLines(en, cleaned.Contains("[n]") ? "[n]" : "\n", 30);

            // 2. Translate line-by-line preserving [n] and \n delimiters!
            string sep = cleaned.Contains("[n]") ? "[n]" : "\n";
            var parts = cleaned.Split(new[] { sep }, StringSplitOptions.None);
            bool anyChanged = false;
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i].Trim();
                if (p.Length == 0) continue;
                var tr = TranslateExactOrLine(p);
                if (tr != p)
                {
                    parts[i] = WrapSingleLine(tr, sep, 30);
                    anyChanged = true;
                }
                else if (ContainsJapanese(p) && p.Length >= 2)
                {
                    LogUntranslated(p);
                }
            }
            return anyChanged ? string.Join(sep, parts) : input;
        }

        private static string WrapLines(string text, string sep, int maxLen)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLen) return text;
            var parts = text.Split(new[] { sep }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
                parts[i] = WrapSingleLine(parts[i], sep, maxLen);
            return string.Join(sep, parts);
        }

        // Word-wrap long English lines so nothing overflows or clips off the 240x240 frame
        private static string WrapSingleLine(string line, string sep, int maxLen)
        {
            if (string.IsNullOrEmpty(line) || line.Length <= maxLen) return line;
            var words = line.Split(' ');
            var outLines = new List<string>();
            var cur = new StringBuilder();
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

        private static string TranslateExactOrLine(string cleaned)
        {
            if (exact.TryGetValue(cleaned, out var en)) return en;
            if (lines.TryGetValue(cleaned, out en)) return en;
            var norm = Normalize(cleaned);
            if (normalized.TryGetValue(norm, out en)) return en;
            return cleaned;
        }

        public static string Translate(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            var cleaned = CleanRaw(input);
            if (cleaned.Length == 0) return input;

            if (exact.TryGetValue(cleaned, out var en)) return en;
            if (lines.TryGetValue(cleaned, out en)) return en;

            var norm = Normalize(cleaned);
            if (normalized.TryGetValue(norm, out en)) return en;

            if (ContainsJapanese(cleaned) && cleaned.Length >= 2)
                LogUntranslated(cleaned);

            return input;
        }

        private static string TryTypewriterPrefix(string norm)
        {
            // Never prefix-match 1-2 char strings (breaks kana/kanji menus, name entry, & stat labels!)
            if (norm.Length < 3 || norm.Length > 40) return null;
            lock (logLock)
            {
                if (prefixCache.TryGetValue(norm, out var cached)) return cached;
            }

            string result = null;
            for (int i = 0; i < prefixList.Count; i++)
            {
                var kv = prefixList[i];
                if (kv.Key.Length <= norm.Length || kv.Key.IndexOf('\n') >= 0) continue;
                if (kv.Key.StartsWith(norm, StringComparison.Ordinal))
                {
                    float frac = (float)norm.Length / kv.Key.Length;
                    int chars = Math.Max(1, Math.Min(kv.Value.Length, (int)Math.Ceiling(kv.Value.Length * frac)));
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
                if ((c >= '\u3040' && c <= '\u30FF') || (c >= '\u4E00' && c <= '\u9FFF'))
                    return true;
            return false;
        }

        private static void LogUntranslated(string s)
        {
            lock (logLock)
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

    [HarmonyPatch]
    internal static class DrawString2Patch
    {
        internal static System.Reflection.MethodBase TargetMethod()
        {
            var type = AccessTools.TypeByName("StGraphics");
            if (type == null) return null;
            foreach (var m in AccessTools.GetDeclaredMethods(type))
            {
                if (m.Name != "DrawString2") continue;
                var ps = m.GetParameters();
                if (ps.Length >= 1 && ps[0].ParameterType == typeof(string))
                    return m;
            }
            return null;
        }

        static void Prefix(ref string str) => str = TranslationTable.Translate(str);
    }

    // PRIMARY HOOK: GT_Wnd.Text(string textDat, int[] localTbl)
    // Intercepts ALL dialogue, battle logs, shop/inn text, and menu boxes BEFORE
    // Expand_text / DrawChar splits them into 1-character StGraphics.DrawString calls!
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
                textDat = TranslationTable.TranslateWindowText(textDat);
        }
    }

    // Intercepts GT_Wnd.Select choice menus before drawing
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
                    selText[i] = TranslationTable.TranslateWindowText(selText[i]);
            }
        }
    }

    // Intercepts Map2D.Get_string() Shift-JIS script strings right as they're decoded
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
                __result = TranslationTable.TranslateWindowText(__result);
        }
    }

    // Native XInput D-pad fix: LastBibleTestament's legacy InputManager lacks D-pad axes,
    // so D-pad down/up/left/right are ignored on XInput controllers. Reading xinput1_4.dll
    // directly restores clean 4-way D-pad input without affecting keyboard or analog sticks.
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

        public static void Poll()
        {
            if (!xinputAvailable) return;
            try
            {
                prevButtons = curButtons;
                curButtons = 0;
                for (uint i = 0; i < 4; i++)
                {
                    if (XInputGetState(i, out var st) == 0)
                    {
                        curButtons |= st.Gamepad.wButtons;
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

        public static float VerticalOverride()
        {
            if (Held(DPAD_UP)) return 1f;
            if (Held(DPAD_DOWN)) return -1f;
            return 0f;
        }

        public static float HorizontalOverride()
        {
            if (Held(DPAD_RIGHT)) return 1f;
            if (Held(DPAD_LEFT)) return -1f;
            return 0f;
        }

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
