using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using AetherPilot.Resources;

namespace AetherPilot.Service
{
    /// <summary>Latest GitHub release information used by the in-app updater.</summary>
    internal sealed record UpdateInfo(
        Version LatestVersion,
        string TagName,
        string ReleaseName,
        string ReleaseNotes,
        string ReleasePageUrl,
        string? DownloadUrl,
        string AssetName,
        long AssetSize)
    {
        public bool IsNewerThan(Version current) => LatestVersion > current;
    }

    /// <summary>Progress snapshot reported while downloading an update.</summary>
    internal sealed record DownloadProgress(double Percent, long ReceivedBytes, long TotalBytes, double BytesPerSecond);

    /// <summary>
    /// Checks GitHub Releases for a newer AetherPilot build, downloads AetherPilot.exe, and swaps it in after exit.
    /// No external dependencies: plain GitHub REST API over HTTPS.
    /// </summary>
    internal static class UpdateService
    {
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/Gliertudou/AetherPilot/releases/latest";
        public const string PreferredAssetName = "AetherPilot.exe";
        public const string UpdateFolderName = "AetherPilotUpdate";

        private static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            // Per-request timeouts are handled with linked CancellationTokens: a shared HttpClient timeout
            // would also abort long-running download bodies.
            var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"AetherPilot/{FormatVersion(CurrentVersion)}");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        /// <summary>Current app version encoded like Program.Version (31400 = 3.14.0).</summary>
        public static Version CurrentVersion => FromProgramVersion(Program.Version);

        public static Version FromProgramVersion(int versionNumber)
            => new(versionNumber / 10000, versionNumber / 100 % 100, versionNumber % 100, 0);

        public static string FormatVersion(Version version)
            => version.Build >= 0
                ? $"{version.Major}.{version.Minor}.{version.Build}"
                : $"{version.Major}.{version.Minor}";

        /// <summary>Formats a byte-per-second rate as B/s, KB/s, MB/s or GB/s using the current UI culture.</summary>
        public static string FormatSpeed(double bytesPerSecond)
        {
            if (double.IsNaN(bytesPerSecond) || double.IsInfinity(bytesPerSecond) || bytesPerSecond < 0)
                bytesPerSecond = 0;

            var culture = CultureInfo.CurrentUICulture;
            if (bytesPerSecond < 1024)
                return string.Format(culture, "{0:0} B/s", bytesPerSecond);
            if (bytesPerSecond < 1024 * 1024)
                return string.Format(culture, "{0:0.0} KB/s", bytesPerSecond / 1024);
            if (bytesPerSecond < 1024 * 1024 * 1024)
                return string.Format(culture, "{0:0.00} MB/s", bytesPerSecond / (1024 * 1024));
            return string.Format(culture, "{0:0.00} GB/s", bytesPerSecond / (1024 * 1024 * 1024));
        }

        /// <summary>Parses tags like v3.15.0, 3.15.0, v3.15.0-beta into a comparable four-part version.</summary>
        public static Version ParseTagVersion(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
                throw new FormatException("empty version tag");

            var text = tag.Trim();
            if (text[0] is 'v' or 'V')
                text = text[1..];
            var cut = text.IndexOfAny(['-', '+', ' ']);
            if (cut >= 0)
                text = text[..cut];

            var parts = text.Split('.');
            if (parts.Length is < 2 or > 4)
                throw new FormatException($"invalid version tag: {tag}");

            var numbers = new int[4];
            for (var i = 0; i < parts.Length; i++) {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                    throw new FormatException($"invalid version tag: {tag}");
                numbers[i] = value;
            }
            return new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
        }

        public static string ExecutablePath
            => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "AetherPilot.exe");

        /// <summary>
        /// Temporary download location outside the program folder, using the original executable name so the
        /// downloaded file can replace the running program with the same file name.
        /// </summary>
        public static string UpdateFilePath
        {
            get {
                var exeName = Path.GetFileName(ExecutablePath);
                if (string.IsNullOrWhiteSpace(exeName))
                    exeName = PreferredAssetName;
                return Path.Combine(Path.GetTempPath(), UpdateFolderName, exeName);
            }
        }

        /// <summary>Queries the latest release and returns its parsed metadata (may be the current version).</summary>
        public static async Task<UpdateInfo> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(20));
            using var response = await Http.GetAsync(LatestReleaseApiUrl, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) {
                var code = (int)response.StatusCode;
                throw new HttpRequestException(string.Format(Strings.UpdateErrorHttpFormat, code));
            }

            var json = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            return ParseRelease(json);
        }

        public static UpdateInfo ParseRelease(string json)
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() ?? string.Empty : string.Empty;
            var version = ParseTagVersion(tag);

            var name = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
            var notes = root.TryGetProperty("body", out var bodyElement) ? bodyElement.GetString() : null;
            var pageUrl = root.TryGetProperty("html_url", out var urlElement) ? urlElement.GetString() : null;

            string? downloadUrl = null;
            var assetName = string.Empty;
            long assetSize = 0;
            string? fallbackExeUrl = null;
            var fallbackExeName = string.Empty;
            long fallbackExeSize = 0;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array) {
                foreach (var asset in assets.EnumerateArray()) {
                    var candidateName = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                    var candidateUrl = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                    var candidateSize = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var size) ? size : 0;
                    if (string.IsNullOrEmpty(candidateUrl))
                        continue;
                    if (string.Equals(candidateName, PreferredAssetName, StringComparison.OrdinalIgnoreCase)) {
                        downloadUrl = candidateUrl;
                        assetName = candidateName;
                        assetSize = candidateSize;
                        break;
                    }
                    if (fallbackExeUrl == null && candidateName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) {
                        fallbackExeUrl = candidateUrl;
                        fallbackExeName = candidateName;
                        fallbackExeSize = candidateSize;
                    }
                }
            }

            if (downloadUrl == null && fallbackExeUrl != null) {
                downloadUrl = fallbackExeUrl;
                assetName = fallbackExeName;
                assetSize = fallbackExeSize;
            }

            return new UpdateInfo(
                version,
                tag,
                string.IsNullOrWhiteSpace(name) ? tag : name!,
                notes ?? string.Empty,
                pageUrl ?? string.Empty,
                downloadUrl,
                assetName,
                assetSize);
        }

        /// <summary>
        /// Downloads the release asset into <paramref name="destinationPath"/> (atomically, via a .part file),
        /// reporting 0-100 progress, and verifies that the result is a Windows executable.
        /// </summary>
        public static async Task DownloadUpdateAsync(UpdateInfo info, string destinationPath, IProgress<DownloadProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(info.DownloadUrl))
                throw new InvalidOperationException(Strings.UpdateErrorNoAsset);

            var directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var partPath = destinationPath + ".part";
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromMinutes(10));
            var token = timeoutCts.Token;
            try {
                using var response = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, token)
                    .ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) {
                    var code = (int)response.StatusCode;
                    throw new HttpRequestException(string.Format(Strings.UpdateErrorHttpFormat, code));
                }

                var total = response.Content.Headers.ContentLength ?? (info.AssetSize > 0 ? info.AssetSize : -1);
                long received = 0;
                var stopwatch = Stopwatch.StartNew();
                await using (var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
                await using (var output = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true)) {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await input.ReadAsync(buffer, token).ConfigureAwait(false)) > 0) {
                        await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                        received += read;
                        var seconds = stopwatch.Elapsed.TotalSeconds;
                        var bytesPerSecond = seconds > 0.001 ? received / seconds : 0;
                        var percent = total > 0 ? Math.Min(100.0, received * 100.0 / total) : 0;
                        progress?.Report(new DownloadProgress(percent, received, total, bytesPerSecond));
                    }
                    await output.FlushAsync(token).ConfigureAwait(false);
                }
                stopwatch.Stop();

                if (received == 0)
                    throw new InvalidDataException(Strings.UpdateErrorInvalidFile);
                if (total > 0 && received != total)
                    throw new InvalidDataException(Strings.UpdateErrorSizeMismatch);
                VerifyExecutable(partPath);

                File.Move(partPath, destinationPath, overwrite: true);
                var finalSeconds = stopwatch.Elapsed.TotalSeconds;
                progress?.Report(new DownloadProgress(100.0, received, total, finalSeconds > 0.001 ? received / finalSeconds : 0));
            }
            catch {
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { /* best effort */ }
                throw;
            }
        }

        private static void VerifyExecutable(string path)
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[2];
            if (stream.Read(header) != 2 || header[0] != (byte)'M' || header[1] != (byte)'Z')
                throw new InvalidDataException(Strings.UpdateErrorInvalidFile);
        }

        /// <summary>PowerShell helper that waits for this process to exit, replaces the exe and relaunches it.</summary>
        public static string BuildInstallScript(string updatePath, string targetPath, int processId)
        {
            static string Quote(string value) => "'" + value.Replace("'", "''") + "'";
            return $$"""
$ErrorActionPreference = 'SilentlyContinue'
while (Get-Process -Id {{processId}} -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 250 }
Start-Sleep -Milliseconds 400
$ok = $false
for ($i = 0; $i -lt 40; $i++) {
    try {
        Copy-Item -LiteralPath {{Quote(updatePath)}} -Destination {{Quote(targetPath)}} -Force -ErrorAction Stop
        $ok = $true
        break
    } catch {
        Start-Sleep -Milliseconds 500
    }
}
if ($ok) {
    Start-Process -FilePath {{Quote(targetPath)}}
} else {
    # Keep the app usable: relaunch the existing copy if replacing it failed.
    try { Start-Process -FilePath {{Quote(targetPath)}} } catch { }
}
Remove-Item -LiteralPath {{Quote(updatePath)}} -Force
$updateDir = Split-Path -Parent {{Quote(updatePath)}}
if ((Test-Path -LiteralPath $updateDir) -and -not (Get-ChildItem -LiteralPath $updateDir -Force)) {
    Remove-Item -LiteralPath $updateDir -Force
}
Remove-Item -LiteralPath $PSCommandPath -Force
""";
        }

        /// <summary>Starts the detached swap script; the caller should exit immediately afterwards.</summary>
        public static void LaunchInstaller(string updatePath, string targetPath, int processId)
        {
            if (!File.Exists(updatePath))
                throw new FileNotFoundException(Strings.UpdateErrorInvalidFile, updatePath);

            var scriptPath = Path.Combine(Path.GetTempPath(), $"aetherpilot_update_{Guid.NewGuid():N}.ps1");
            File.WriteAllText(scriptPath, BuildInstallScript(updatePath, targetPath, processId), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            try {
                var startInfo = new ProcessStartInfo {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(startInfo);
            }
            catch {
                try { File.Delete(scriptPath); } catch { /* best effort */ }
                throw;
            }
        }
    }
}
