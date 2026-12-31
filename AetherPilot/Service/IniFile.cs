using System.Text;

namespace AetherPilot.Service
{
    /// <summary>
    /// Minimal read-only INI reader used by the plugin guards (game version rule, conflicting DLL scan).
    /// Mirrors the plugin-style INI syntax: [Section], key = value, ';' / '#' comment lines, case-insensitive names.
    /// </summary>
    internal static class IniFile
    {
        public static Dictionary<string, Dictionary<string, string>> ReadAll(string path)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            Dictionary<string, string>? current = null;
            foreach (var raw in lines) {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#')
                    continue;

                if (line.Length >= 2 && line[0] == '[' && line[^1] == ']') {
                    var name = line[1..^1].Trim();
                    if (name.Length == 0) {
                        current = null;
                        continue;
                    }
                    if (!result.TryGetValue(name, out current)) {
                        current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        result[name] = current;
                    }
                    continue;
                }

                if (current == null)
                    continue;
                var eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;
                var key = line[..eq].Trim();
                if (key.Length == 0)
                    continue;
                current[key] = line[(eq + 1)..].Trim();
            }
            return result;
        }

        public static Dictionary<string, string>? ReadSection(string path, string section)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;
            try {
                return ReadAll(path).GetValueOrDefault(section);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException) {
                return null;
            }
        }

        public static string GetValue(Dictionary<string, string>? section, string key)
            => section != null && section.TryGetValue(key, out var value) ? value : string.Empty;
    }
}
