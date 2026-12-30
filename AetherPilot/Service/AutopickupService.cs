using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using AetherPilot.Resources;
using AetherPilot.Utility;

namespace AetherPilot.Service
{
    /// <summary>
    /// Built-in "Auto Pickup" plugin (Autopickup.dll).
    /// The unlocker embeds the plugin DLL and its default config.ini; on game launch they are extracted to
    /// &lt;unlocker dir&gt;\plugins\Autopickup\ and the DLL is injected into the game process (LoadLibraryW).
    /// The plugin keeps its own files in that folder: config.ini (settings) and Autopickup.black (temporary blacklist).
    /// </summary>
    public static class AutopickupService
    {
        private const string DllResourceName = "Autopickup.dll";
        private const string ConfigResourceName = "Autopickup.default.ini";
        private const string PluginFolder = "Autopickup";

        public static string PluginDirectory => Path.Combine(AppContext.BaseDirectory, "plugins", PluginFolder);
        public static string DllPath => Path.Combine(PluginDirectory, "Autopickup.dll");
        public static string ConfigPath => Path.Combine(PluginDirectory, "config.ini");

        // Sections the plugin searches for PresetNames*/WhiteNames, in priority order (matches config.cpp).
        private static readonly string[] NameSections = { "General", "Blacklist", "Option_8", "Option_7", "Option_9" };

        public sealed class ListsData
        {
            public bool WhitelistMode;
            public int Preset = 1; // 1..3
            public string[][] PresetNames = { Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>() };
            public string[] WhiteNames = Array.Empty<string>();
        }

        /// <summary>Reads whitelist mode, active blacklist preset and the three preset lists / white list from config.ini.</summary>
        public static ListsData ReadLists(out string error)
        {
            var data = new ListsData();
            if (!EnsureExtracted(out error))
                return data;
            try {
                var content = File.ReadAllText(ConfigPath);
                data.WhitelistMode = ParseBoolOption(IniGet(content, "Option_9", "Value", "0"), false);
                data.Preset = ParsePreset(IniGet(content, "Option_7", "Value", "1"));
                for (var i = 0; i < 3; i++)
                    data.PresetNames[i] = SplitNames(GetNameValue(content, "PresetNames" + (i + 1)));
                data.WhiteNames = SplitNames(GetNameValue(content, "WhiteNames"));
                return data;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                error = ex.Message;
                return data;
            }
        }

        /// <summary>
        /// Writes whitelist mode / active preset / PresetNames1..3 / WhiteNames back to config.ini while preserving
        /// all other options, comments and formatting. The plugin notices the changed file within about a second.
        /// </summary>
        public static bool SaveLists(bool whitelistMode, int preset, IReadOnlyList<string>[] presets, IReadOnlyList<string> whiteNames, out string error)
        {
            if (!EnsureExtracted(out error))
                return false;
            try {
                var lines = File.ReadAllLines(ConfigPath).ToList();
                SetSectionValue(lines, "Option_9", "Value", whitelistMode ? "1" : "0");
                SetSectionValue(lines, "Option_7", "Value", Math.Clamp(preset, 1, 3).ToString());
                for (var i = 0; i < 3; i++) {
                    var names = i < presets.Length && presets[i] != null ? presets[i] : Array.Empty<string>();
                    SetNameValue(lines, "PresetNames" + (i + 1), string.Join(" ", names.Select(NormalizeName).Where(n => n.Length > 0)));
                }
                SetNameValue(lines, "WhiteNames", string.Join(" ", whiteNames.Select(NormalizeName).Where(n => n.Length > 0)));

                var text = string.Join("\r\n", lines) + "\r\n";
                var tempPath = ConfigPath + ".tmp";
                File.WriteAllText(tempPath, text, new System.Text.UTF8Encoding(false));
                File.Move(tempPath, ConfigPath, overwrite: true);
                error = string.Empty;
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Splits user input (new lines, spaces, commas, semicolons or pipes) into deduplicated item names.</summary>
        public static string[] ParseNames(string text)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in (text ?? string.Empty).Split(new[] { ' ', '\t', '\r', '\n', ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)) {
                var name = NormalizeName(raw);
                if (name.Length == 0 || !seen.Add(name))
                    continue;
                result.Add(name);
            }
            return result.ToArray();
        }

        private static string NormalizeName(string raw) => (raw ?? string.Empty).Trim();

        private static bool ParseBoolOption(string value, bool defaultIfNone)
        {
            foreach (var ch in value) {
                if (ch is '1' or 'T' or 'Y' or 't' or 'y') return true;
                if (ch is '0' or 'F' or 'N' or 'f' or 'n') return false;
            }
            return defaultIfNone;
        }

        private static int ParsePreset(string value)
        {
            var preset = int.TryParse(value.Trim(), out var parsed) ? parsed : 1;
            return Math.Clamp(preset, 1, 3);
        }

        private static string[] SplitNames(string value)
        {
            var result = new List<string>();
            foreach (var raw in (value ?? string.Empty).Split(new[] { ' ', '\t', '\r', '\n', ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)) {
                var name = NormalizeName(raw);
                if (name.Length > 0)
                    result.Add(name);
            }
            return result.ToArray();
        }

        // Mirrors the plugin's INI reader: exact [Section] header, trimmed key, ';'/'#' comments ignored.
        private static string IniGet(string content, string section, string key, string fallback)
        {
            var header = "[" + section + "]";
            var inSection = false;
            foreach (var rawLine in content.Split('\n')) {
                var line = rawLine.Trim(' ', '\t', '\r');
                if (line.Length == 0)
                    continue;
                if (line[0] == '[') {
                    inSection = line == header;
                    continue;
                }
                if (!inSection || line[0] == ';' || line[0] == '#')
                    continue;
                var eq = line.IndexOf('=');
                if (eq < 0)
                    continue;
                if (line[..eq].TrimEnd(' ', '\t') == key)
                    return line[(eq + 1)..].TrimStart(' ', '\t');
            }
            return fallback;
        }

        private static string GetNameValue(string content, string key)
        {
            foreach (var section in NameSections) {
                var value = IniGet(content, section, key, "");
                if (value.Length > 0)
                    return value;
            }
            return "";
        }

        private static void SetSectionValue(List<string> lines, string section, string key, string value)
        {
            var header = "[" + section + "]";
            var sectionStart = -1;
            var sectionEnd = lines.Count;
            for (var i = 0; i < lines.Count; i++) {
                var t = lines[i].Trim();
                if (t.StartsWith("[") && t.EndsWith("]")) {
                    if (sectionStart >= 0) {
                        sectionEnd = i;
                        break;
                    }
                    if (t == header)
                        sectionStart = i;
                }
            }

            if (sectionStart < 0) {
                if (lines.Count > 0 && lines[^1].Trim().Length > 0)
                    lines.Add("");
                lines.Add(header);
                lines.Add($"{key} = {value}");
                return;
            }

            for (var i = sectionStart + 1; i < sectionEnd; i++) {
                var t = lines[i].Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#')
                    continue;
                var eq = t.IndexOf('=');
                if (eq > 0 && t[..eq].TrimEnd(' ', '\t') == key) {
                    lines[i] = $"{key} = {value}";
                    return;
                }
            }
            lines.Insert(sectionEnd, $"{key} = {value}");
        }

        private static void SetNameValue(List<string> lines, string key, string value)
        {
            var found = false;
            for (var i = 0; i < lines.Count; i++) {
                var t = lines[i].Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#' || t[0] == '[')
                    continue;
                var eq = t.IndexOf('=');
                if (eq <= 0 || t[..eq].TrimEnd(' ', '\t') != key)
                    continue;
                var indent = lines[i][..(lines[i].Length - lines[i].TrimStart().Length)];
                lines[i] = indent + $"{key} = {value}";
                found = true;
            }
            if (!found)
                SetSectionValue(lines, "Option_9", key, value);
        }

        /// <summary>
        /// Extracts the embedded plugin DLL (updated when the embedded copy differs) and, if missing, the default config.ini.
        /// An existing config.ini is never overwritten. Returns false with a reason in <paramref name="error"/>.
        /// </summary>
        public static bool EnsureExtracted(out string error)
        {
            error = string.Empty;
            try {
                Directory.CreateDirectory(PluginDirectory);

                // plugin DLL: refresh when the embedded copy changed (e.g. after updating the unlocker)
                if (!Extract(DllResourceName, DllPath, keepExisting: false, out error))
                    return false;

                // user config: write the default template only if there is none yet
                if (!Extract(ConfigResourceName, ConfigPath, keepExisting: true, out error))
                    return false;

                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Extracts the plugin and injects it into the game process with CreateRemoteThread(LoadLibraryW).</summary>
        public static bool Inject(IntPtr processHandle, out string error)
        {
            if (!EnsureExtracted(out error))
                return false;

            return ProcessUtils.InjectDll(processHandle, DllPath, out error);
        }

        /// <summary>Opens the plugin config.ini in Notepad (extracting the plugin / default config first if needed).</summary>
        public static void OpenConfig()
        {
            if (!EnsureExtracted(out var error)) {
                ShowError(string.Format(Strings.AutoPickupConfigOpenFailedFormat, error));
                return;
            }

            try {
                Process.Start(new ProcessStartInfo {
                    FileName = "notepad.exe",
                    ArgumentList = { ConfigPath },
                    UseShellExecute = false
                });
            }
            catch (Exception ex) when (ex is Win32Exception or IOException) {
                ShowError(string.Format(Strings.AutoPickupConfigOpenFailedFormat, ex.Message));
            }
        }

        private static bool Extract(string resourceName, string destPath, bool keepExisting, out string error)
        {
            error = string.Empty;

            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream == null) {
                error = $"embedded resource not found: {resourceName}";
                return false;
            }

            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);

            if (keepExisting && File.Exists(destPath))
                return true;

            if (File.Exists(destPath)) {
                var existing = File.ReadAllBytes(destPath);
                if (existing.AsSpan().SequenceEqual(bytes))
                    return true;
            }

            var tempPath = destPath + ".tmp";
            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, destPath, overwrite: true);
            return true;
        }

        private static void ShowError(string message)
            => MessageBox.Show(message, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
