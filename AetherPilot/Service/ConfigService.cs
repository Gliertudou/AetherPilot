using System.Text;
using System.Text.Json;
using AetherPilot.Model;

namespace AetherPilot.Service
{
    public class ConfigService
    {
        public const int MinFps = 1;
        public const int MaxFps = 1000;

        private const string ConfigName = "aetherpilot.json";
        /// <summary>Config file name used before the project was renamed to AetherPilot; read once when the new file does not exist yet.</summary>
        private const string LegacyConfigName = "fps_config.json";
        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };
        private readonly object _lock = new();

        public Config Config { get; private set; } = new();

        public ConfigService()
        {
            Load();
            Sanitize();
        }

        private static string FullPath => Path.Combine(AppContext.BaseDirectory, ConfigName);

        private void Load()
        {
            var configPath = FullPath;
            if (!File.Exists(configPath)) {
                var legacyPath = Path.Combine(AppContext.BaseDirectory, LegacyConfigName);
                if (File.Exists(legacyPath))
                    configPath = legacyPath;
            }

            if (!File.Exists(configPath))
                return;

            try {
                var config = JsonSerializer.Deserialize<Config>(File.ReadAllText(configPath));
                if (config != null)
                    Config = config;
            }
            catch (JsonException) {
                // corrupted config, fall back to defaults
            }
        }

        private void Sanitize()
        {
            Config.FPSTarget = Math.Clamp(Config.FPSTarget, MinFps, MaxFps);
            Config.Priority = Math.Clamp(Config.Priority, 0, 5);
            Config.CustomResX = Math.Clamp(Config.CustomResX, 200, 7680);
            Config.CustomResY = Math.Clamp(Config.CustomResY, 200, 4320);
            Config.MonitorNum = Math.Clamp(Config.MonitorNum, 1, 100);
            Config.RenderScalePercent = Math.Clamp(Config.RenderScalePercent, 10, 300);
            Config.FovValue = Math.Clamp(Config.FovValue, 20, 120);
            Config.CustomTitle ??= "AetherPilot";
            Config.CustomTitle = Config.CustomTitle.Trim();
            if (Config.CustomTitle.Length > 96)
                Config.CustomTitle = Config.CustomTitle[..96];
            Config.GamePath ??= "";
            Config.AdditionalCommandLine ??= "";
            Config.DllList ??= new();
        }

        public void Save()
        {
            lock (_lock) {
                var configPath = FullPath;
                var json = JsonSerializer.Serialize(Config, SerializerOptions);

                var wasHidden = false;
                if (File.Exists(configPath)) {
                    var attributes = File.GetAttributes(configPath);
                    if ((attributes & FileAttributes.Hidden) != 0) {
                        wasHidden = true;
                        File.SetAttributes(configPath, attributes & ~FileAttributes.Hidden);
                    }
                }

                try {
                    using var fs = new FileStream(configPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
                    using var sw = new StreamWriter(fs, Encoding.UTF8);
                    sw.Write(json);
                }
                finally {
                    if (wasHidden && File.Exists(configPath))
                        File.SetAttributes(configPath, File.GetAttributes(configPath) | FileAttributes.Hidden);
                }
            }
        }
    }
}
