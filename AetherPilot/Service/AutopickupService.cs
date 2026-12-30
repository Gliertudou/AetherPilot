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
