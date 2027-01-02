using System.Diagnostics;
using System.Security.Principal;
using AetherPilot.Model;
using AetherPilot.Resources;
using AetherPilot.Service;

namespace AetherPilot
{
    internal static class Program
    {
        private const string MutexName = "286B345F-A2EB-4FF3-83E9-2DD83B87694A";
        private const string EventName = "B2ABB8F2-E6B2-4E31-8A11-15F969ADF755";

        /// <summary>Shown as major.minor.build in the about box.</summary>
        public const int Version = 31504;

        [STAThread]
        private static int Main(string[] args)
        {
            // Maintenance / integration hook: extract the built-in plugins (Autopickup.dll + default config.ini) and exit.
            if (args.Contains("--extract-plugins", StringComparer.OrdinalIgnoreCase))
                return AutopickupService.EnsureExtracted(out _) ? 0 : 1;

            if (GameInfo.ExeNames.Any(name => File.Exists(name) || File.Exists(Path.Combine(AppContext.BaseDirectory, name)))) {
                MessageBox.Show(Strings.UnlockerInGameFolder, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 0;
            }

            using var mutex = new Mutex(true, MutexName, out var isFirst);
            if (!isFirst) {
                // second instance: ask the running one to come back from the tray
                try {
                    using var evt = EventWaitHandle.OpenExisting(EventName);
                    evt.Set();
                }
                catch {
                    // ignored
                }
                return 0;
            }

            if (!IsAdministrator()) {
                // release the mutex first so the elevated instance becomes the first instance
                mutex.ReleaseMutex();
                mutex.Dispose();
                try {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Application.ExecutablePath,
                        UseShellExecute = true,
                        Verb = "runas"
                    });
                }
                catch {
                    // ignored (UAC prompt cancelled)
                }
                return 0;
            }

            using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            _ = Task.Run(() => {
                while (showEvent.WaitOne()) {
                    var form = Application.OpenForms.OfType<MainForm>().FirstOrDefault();
                    if (form is { IsHandleCreated: true })
                        form.RestoreFromTray();
                }
            });

            ApplicationConfiguration.Initialize();

            var configService = new ConfigService();
            if (!configService.Config.AgreementAccepted) {
                using var agreement = new AgreementForm();
                if (agreement.ShowDialog() != DialogResult.OK)
                    return 0;
                configService.Config.AgreementAccepted = true;
                try { configService.Save(); } catch { /* best effort: keep running for this session */ }
            }

            using var ipcService = new IpcService(configService);
            using var hdrService = new HdrService(configService);
            using var processService = new ProcessService(configService, ipcService, hdrService);
            Application.Run(new MainForm(configService, processService, hdrService));
            return 0;
        }

        private static bool IsAdministrator()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
