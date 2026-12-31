using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AetherPilot.Service
{
    internal enum PluginOptionKind
    {
        Boolean,
        Integer,
        Number,
        Text,
        Key,
        Enumeration
    }

    internal sealed record PluginOptionChoice(string Value, string Label);

    internal sealed class PluginConfigOption
    {
        public required string SectionName { get; init; }
        public required string DisplayName { get; init; }
        public required string Help { get; init; }
        public required PluginOptionKind Kind { get; init; }
        public required IReadOnlyList<PluginOptionChoice> Choices { get; init; }
        public string Value { get; set; } = string.Empty;
        internal string OriginalValue { get; set; } = string.Empty;
        internal int HeaderLine { get; init; }
        internal List<int> ValueLines { get; init; } = new();

        public bool BooleanValue => Kind == PluginOptionKind.Boolean && ParseBool(Value);

        /// <summary>True when this option represents an "enabled" state for the "on only" filter.</summary>
        public bool IsEnabledOption => Kind == PluginOptionKind.Boolean && ParseBool(Value);

        public static bool ParseBool(string? value)
        {
            var text = (value ?? string.Empty).Trim();
            return text.Equals("true", StringComparison.OrdinalIgnoreCase)
                || text.Equals("yes", StringComparison.OrdinalIgnoreCase)
                || text.Equals("on", StringComparison.OrdinalIgnoreCase)
                || text == "1";
        }
    }

    /// <summary>
    /// Editable INI plugin configuration document (ported from FocalorsLauncher's PluginConfiguration).
    /// Builds typed options from sections carrying Name / Type / Value / help and writes edited values back
    /// while preserving comments, formatting, key order, line endings and the original text encoding (with BOM).
    /// </summary>
    internal sealed class PluginConfigDocument
    {
        private readonly List<string> _lines;
        private readonly string _lineEnding;
        private readonly Encoding _encoding;
        private readonly List<OptionSource> _sources = new();
        private bool _hasChanges;

        private PluginConfigDocument(string text, Encoding encoding)
        {
            _encoding = encoding;
            _lineEnding = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n"
                : text.Contains('\r') ? "\r"
                : text.Contains('\n') ? "\n"
                : Environment.NewLine;
            _lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n').ToList();

            var general = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            OptionSection? section = null;

            for (var index = 0; index < _lines.Count; index++) {
                var line = _lines[index].Trim();
                if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#'))
                    continue;

                if (line.StartsWith('[') && line.EndsWith(']')) {
                    AddSection(section, general);
                    var name = line[1..^1].Trim();
                    section = new OptionSection(name, index);
                    continue;
                }

                if (section == null)
                    continue;

                var separator = line.IndexOf('=');
                if (separator <= 0)
                    continue;

                var key = line[..separator].Trim();
                if (key.Length == 0)
                    continue;
                section.Items[key] = line[(separator + 1)..].Trim();
                if (key.Equals("Value", StringComparison.OrdinalIgnoreCase))
                    section.ValueLines.Add(index);
            }
            AddSection(section, general);
            GeneralInfo = general;
            Options = _sources.Select(source => source.Option).ToArray();
            foreach (var source in _sources)
                source.Option.OriginalValue = source.Option.Value;
        }

        public IReadOnlyDictionary<string, string> GeneralInfo { get; }
        public IReadOnlyList<PluginConfigOption> Options { get; }
        public bool HasChanges => _hasChanges;

        public static PluginConfigDocument Load(string path)
        {
            var bytes = File.ReadAllBytes(path);
            (Encoding encoding, var offset) = DetectEncoding(bytes);
            var text = encoding.GetString(bytes, offset, bytes.Length - offset);
            return new PluginConfigDocument(text, encoding);
        }

        public bool SetValue(PluginConfigOption option, string? value)
        {
            var next = (value ?? string.Empty).Trim();
            if (string.Equals(option.Value, next, StringComparison.Ordinal))
                return false;
            option.Value = next;
            _hasChanges = true;
            return true;
        }

        public void Save(string path)
        {
            var replacements = new Dictionary<int, string>();
            var insertions = new Dictionary<int, string>();
            foreach (var source in _sources) {
                if (string.Equals(source.Option.Value, source.Option.OriginalValue, StringComparison.Ordinal))
                    continue;

                if (source.Option.ValueLines.Count == 0) {
                    // append the missing Value line at the end of the section (before the next section header / EOF)
                    var insertAfter = source.Option.HeaderLine;
                    for (var i = source.Option.HeaderLine + 1; i < _lines.Count; i++) {
                        var trimmed = _lines[i].Trim();
                        if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
                            break;
                        if (trimmed.Length > 0)
                            insertAfter = i;
                    }
                    insertions[insertAfter] = "Value = " + source.Option.Value;
                    continue;
                }

                foreach (var index in source.Option.ValueLines) {
                    var line = _lines[index];
                    var start = line.IndexOf('=') + 1;
                    while (start < line.Length && char.IsWhiteSpace(line[start]))
                        start++;
                    var end = line.Length;
                    while (end > start && char.IsWhiteSpace(line[end - 1]))
                        end--;
                    replacements[index] = line[..start] + source.Option.Value + line[end..];
                }
            }

            var lines = new List<string>(_lines.Count + insertions.Count);
            for (var index = 0; index < _lines.Count; index++) {
                lines.Add(replacements.GetValueOrDefault(index, _lines[index]));
                if (insertions.TryGetValue(index, out var inserted))
                    lines.Add(inserted);
            }

            var content = string.Join(_lineEnding, lines);
            var temp = path + ".tmp";
            try {
                File.WriteAllText(temp, content, _encoding);
                File.Move(temp, path, overwrite: true);
            }
            finally {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* best effort */ }
            }

            foreach (var option in Options)
                option.OriginalValue = option.Value;
            _hasChanges = false;
        }

        private void AddSection(OptionSection? section, Dictionary<string, string> general)
        {
            if (section == null)
                return;
            if (section.Name.Equals("General", StringComparison.OrdinalIgnoreCase)) {
                foreach (var item in section.Items)
                    general[item.Key] = item.Value;
                return;
            }

            var typeText = section.Items.GetValueOrDefault("Type") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(typeText))
                return;
            var name = section.Items.GetValueOrDefault("Name");
            var displayName = string.IsNullOrWhiteSpace(name) ? section.Name : name!.Trim();
            var help = FirstNonEmpty(
                section.Items.GetValueOrDefault("Help"),
                section.Items.GetValueOrDefault("help"),
                section.Items.GetValueOrDefault("Description"),
                section.Items.GetValueOrDefault("Comment"),
                section.Items.GetValueOrDefault("说明")) ?? string.Empty;

            var kind = typeText.Trim().ToLowerInvariant() switch
            {
                "bool" or "boolean" => PluginOptionKind.Boolean,
                "int" or "integer" => PluginOptionKind.Integer,
                "number" or "float" or "double" or "decimal" => PluginOptionKind.Number,
                "key" => PluginOptionKind.Key,
                "enum" => PluginOptionKind.Enumeration,
                _ => PluginOptionKind.Text
            };

            IReadOnlyList<PluginOptionChoice> choices = Array.Empty<PluginOptionChoice>();
            if (kind == PluginOptionKind.Enumeration) {
                choices = ParseChoices(section.Items.GetValueOrDefault("Options") ?? string.Empty);
                if (choices.Count == 0)
                    kind = PluginOptionKind.Text;
            }

            var value = section.Items.GetValueOrDefault("Value") ?? string.Empty;
            var option = new PluginConfigOption {
                SectionName = section.Name,
                DisplayName = displayName,
                Help = help.Trim(),
                Kind = kind,
                Choices = choices,
                Value = value,
                HeaderLine = section.HeaderLine,
                ValueLines = section.ValueLines
            };
            _sources.Add(new OptionSource(option));
        }

        private static string? FirstNonEmpty(params string?[] values)
            => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

        private static IReadOnlyList<PluginOptionChoice> ParseChoices(string optionsText)
        {
            var text = optionsText.Trim();
            if (text.Length == 0)
                return Array.Empty<PluginOptionChoice>();

            if (text.StartsWith('[') || text.StartsWith('{')) {
                try {
                    var entries = JsonSerializer.Deserialize<List<ChoiceMetadata>>(text,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    var parsed = entries?
                        .Where(entry => entry?.Value != null && !entry.Value.Contains('\r') && !entry.Value.Contains('\n'))
                        .Select(entry => new PluginOptionChoice(entry!.Value!,
                            string.IsNullOrWhiteSpace(entry.Label) ? entry.Value! : entry.Label!))
                        .DistinctBy(entry => entry.Value, StringComparer.Ordinal)
                        .ToArray() ?? Array.Empty<PluginOptionChoice>();
                    if (parsed.Length > 0)
                        return parsed;
                }
                catch (JsonException) {
                    // fall through to plain-text choices
                }
            }

            var list = new List<PluginOptionChoice>();
            foreach (var raw in text.Split(new[] { ',', '|', ';', '，', '；' }, StringSplitOptions.RemoveEmptyEntries)) {
                var token = raw.Trim();
                if (token.Length == 0)
                    continue;
                var eq = token.IndexOf('=');
                if (eq > 0)
                    list.Add(new PluginOptionChoice(token[..eq].Trim(), token[(eq + 1)..].Trim()));
                else
                    list.Add(new PluginOptionChoice(token, token));
            }
            return list;
        }

        private static (Encoding Encoding, int Offset) DetectEncoding(byte[] bytes)
        {
            if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
                return (new UTF32Encoding(false, true), 4);
            if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
                return (new UTF32Encoding(true, true), 4);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return (new UTF8Encoding(true), 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return (new UnicodeEncoding(false, true), 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return (new UnicodeEncoding(true, true), 2);
            return (new UTF8Encoding(false), 0);
        }

        public static string FormatNumber(double value, bool integer)
            => integer
                ? Math.Truncate(value).ToString("0", CultureInfo.InvariantCulture)
                : value.ToString("G", CultureInfo.InvariantCulture);

        private sealed record ChoiceMetadata(string? Value, string? Label);

        private sealed record OptionSource(PluginConfigOption Option);

        private sealed class OptionSection(string name, int headerLine)
        {
            public string Name { get; } = name;
            public int HeaderLine { get; } = headerLine;
            public Dictionary<string, string> Items { get; } = new(StringComparer.OrdinalIgnoreCase);
            public List<int> ValueLines { get; } = new();
        }
    }
}
