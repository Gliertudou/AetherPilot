using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AetherPilot.Resources;

namespace AetherPilot.Service
{
    internal enum PluginTrustState
    {
        Trusted,
        Untrusted,
        Changed,
        Invalid
    }

    internal sealed record PluginTrustInfo(string FilePath, string Folder, string Fingerprint, PluginTrustState State)
    {
        public bool Allowed => State == PluginTrustState.Trusted;
    }

    internal sealed record PluginDllCandidate(string FilePath, DateTime LastWriteTime);

    internal sealed record PluginDllConflict(string DllName, IReadOnlyList<PluginDllCandidate> Candidates);

    /// <summary>
    /// Local trust records and duplicate-DLL conflict detection for third-party plugins
    /// (ported from FocalorsLauncher's PluginTrustService / PluginInjectionGuard).
    /// Trust is bound to the folder's code-file fingerprint (relative path + SHA-256 of every
    /// code file), so a modified or replaced plugin must be confirmed again and can be revoked at any time.
    /// </summary>
    internal sealed class PluginTrustService
    {
        public const string StoreFileName = "plugin-trust.json";

        private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

        private static readonly HashSet<string> CodeExtensions = new(Names)
        {
            ".dll", ".exe", ".asi", ".lua", ".ps1", ".cmd", ".bat", ".js", ".py", ".pyd", ".node"
        };

        private readonly string _storePath;
        private readonly object _gate = new();

        public PluginTrustService()
            : this(Path.Combine(AppContext.BaseDirectory, StoreFileName))
        {
        }

        internal PluginTrustService(string storePath)
        {
            _storePath = Path.GetFullPath(storePath);
        }

        public string StorePath => _storePath;

        public PluginTrustInfo Inspect(string dllPath)
        {
            try {
                if (string.IsNullOrWhiteSpace(dllPath))
                    return Invalid(dllPath ?? string.Empty);
                var full = Path.GetFullPath(dllPath);
                if (!File.Exists(full))
                    return Invalid(full);
                var folder = Path.GetDirectoryName(full);
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                    return Invalid(full);

                var files = CodeFiles(folder);
                if (files.Count == 0 || !files.Contains(full, Names))
                    return Invalid(full);

                var fingerprint = ComputeFingerprint(folder, files);
                if (fingerprint.Length == 0)
                    return Invalid(full);

                var known = LookupTrust(folder);
                var state = known == null
                    ? PluginTrustState.Untrusted
                    : Names.Equals(known, fingerprint) ? PluginTrustState.Trusted : PluginTrustState.Changed;
                return new PluginTrustInfo(full, NormalizeFolder(folder), fingerprint, state);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                return Invalid(dllPath ?? string.Empty);
            }
        }

        /// <summary>Records the current fingerprint of the DLL's folder as trusted on this machine.</summary>
        public bool Approve(string dllPath)
        {
            lock (_gate) {
                var info = Inspect(dllPath);
                if (info.State == PluginTrustState.Invalid || info.Fingerprint.Length == 0)
                    return false;
                try {
                    var records = ReadStore();
                    SetTrust(records, info.Folder, info.Fingerprint);
                    WriteStore(records);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                    return false;
                }
            }
        }

        public bool Revoke(string dllPath)
        {
            lock (_gate) {
                try {
                    var folder = Path.GetDirectoryName(Path.GetFullPath(dllPath));
                    if (string.IsNullOrEmpty(folder))
                        return false;
                    var key = NormalizeFolder(folder);
                    var records = ReadStore();
                    var removed = false;
                    foreach (var existing in records.Keys.Where(k => Names.Equals(k, key)).ToList()) {
                        records.Remove(existing);
                        removed = true;
                    }
                    if (removed)
                        WriteStore(records);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) {
                    return false;
                }
            }
        }

        // ---------------------------------------------------------------- conflict detection

        /// <summary>
        /// Finds active plugin DLLs sharing the same file name: entries from the unlocker's DLL list plus
        /// plugin DLLs declared by a sibling config.ini [General] File under the plugins folder.
        /// </summary>
        public static IReadOnlyList<PluginDllConflict> FindConflicts(IEnumerable<string>? dllPaths, string? pluginsRoot)
        {
            var candidates = new Dictionary<string, PluginDllCandidate>(Names);

            void AddCandidate(string? path) {
                if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    return;
                try {
                    var full = Path.GetFullPath(path);
                    if (!File.Exists(full) || candidates.ContainsKey(full))
                        return;
                    candidates[full] = new PluginDllCandidate(full, File.GetLastWriteTime(full));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) {
                    // ignore unreadable entries
                }
            }

            if (dllPaths != null) {
                foreach (var path in dllPaths)
                    AddCandidate(path);
            }

            if (!string.IsNullOrEmpty(pluginsRoot) && Directory.Exists(pluginsRoot)) {
                var pending = new Stack<string>();
                pending.Push(pluginsRoot);
                while (pending.Count > 0) {
                    var current = pending.Pop();
                    string[] children;
                    try {
                        children = Directory.GetDirectories(current, "*", SearchOption.TopDirectoryOnly);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                        continue;
                    }
                    foreach (var child in children)
                        pending.Push(child);

                    var configPath = PluginVersionGuard.ResolveConfigPath(current);
                    if (string.IsNullOrEmpty(configPath))
                        continue;
                    var general = IniFile.ReadSection(configPath, "General");
                    var declared = IniFile.GetValue(general, "File");
                    if (string.IsNullOrWhiteSpace(declared))
                        continue;
                    var fileName = Path.GetFileName(declared.Trim());
                    if (fileName.Length == 0)
                        continue;
                    AddCandidate(Path.Combine(current, fileName));
                }
            }

            return candidates.Values
                .GroupBy(candidate => Path.GetFileName(candidate.FilePath), Names)
                .Where(group => group.Count() > 1)
                .Select(group => new PluginDllConflict(group.Key!,
                    group.OrderByDescending(candidate => candidate.LastWriteTime).ToList()))
                .OrderByDescending(conflict => conflict.Candidates[0].LastWriteTime)
                .ToList();
        }

        public static string BuildConflictReport(IReadOnlyList<PluginDllConflict> conflicts)
        {
            var report = new StringBuilder();
            report.AppendLine(Strings.DllConflictReportHeader);
            foreach (var conflict in conflicts) {
                foreach (var candidate in conflict.Candidates) {
                    var detail = candidate.FilePath + "    " + candidate.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss");
                    report.AppendLine(string.Format(Strings.DllConflictLineFormat, conflict.DllName, detail));
                }
            }
            return report.ToString().TrimEnd();
        }

        // ---------------------------------------------------------------- fingerprint & store

        private static PluginTrustInfo Invalid(string path) => new(path, string.Empty, string.Empty, PluginTrustState.Invalid);

        private static string NormalizeFolder(string folder)
            => Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        private static List<string> CodeFiles(string directory)
        {
            var result = new List<string>();
            var pending = new Stack<string>();
            pending.Push(directory);
            while (pending.Count > 0) {
                var current = pending.Pop();
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked plugin path");
                foreach (var entry in new DirectoryInfo(current).EnumerateFileSystemInfos()) {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0
                        || entry.Name.EndsWith(' ') || entry.Name.EndsWith('.'))
                        throw new IOException("Unsafe plugin entry");
                    if (entry is DirectoryInfo)
                        pending.Push(entry.FullName);
                    else if (CodeExtensions.Contains(entry.Extension)
                             || Names.Equals(entry.Extension, ".disabled")
                             || entry.Name.EndsWith(".dll.disabled", StringComparison.OrdinalIgnoreCase))
                        result.Add(entry.FullName);
                }
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        private static string ComputeFingerprint(string folder, IReadOnlyList<string> files)
        {
            using var aggregate = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var file in files) {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length == 0)
                    return string.Empty;
                var relative = Path.GetRelativePath(folder, file).Replace('\\', '/').ToUpperInvariant();
                aggregate.AppendData(Encoding.UTF8.GetBytes(relative + "\0"));
                aggregate.AppendData(SHA256.HashData(stream));
            }
            return Convert.ToHexString(aggregate.GetHashAndReset());
        }

        private string? LookupTrust(string folder)
        {
            var key = NormalizeFolder(folder);
            var records = ReadStore();
            foreach (var pair in records) {
                if (Names.Equals(pair.Key, key))
                    return pair.Value;
            }
            return null;
        }

        private static void SetTrust(Dictionary<string, string> records, string folder, string fingerprint)
        {
            foreach (var existing in records.Keys.Where(key => Names.Equals(key, folder)).ToList())
                records.Remove(existing);
            records[folder] = fingerprint;
        }

        private Dictionary<string, string> ReadStore()
        {
            try {
                if (!File.Exists(_storePath))
                    return new Dictionary<string, string>(Names);
                var records = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_storePath));
                return records == null
                    ? new Dictionary<string, string>(Names)
                    : new Dictionary<string, string>(records, Names);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) {
                return new Dictionary<string, string>(Names);
            }
        }

        private void WriteStore(Dictionary<string, string> records)
        {
            var json = JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
            var temp = _storePath + ".tmp";
            try {
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                File.Move(temp, _storePath, overwrite: true);
            }
            finally {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* best effort */ }
            }
        }
    }
}
