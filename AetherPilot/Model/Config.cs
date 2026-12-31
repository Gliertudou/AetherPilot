namespace AetherPilot.Model
{
    public class Config
    {
        public string GamePath { get; set; } = "";

        public bool AutoStart { get; set; }
        public bool AutoClose { get; set; } = true;
        public bool PopupWindow { get; set; }
        public bool Fullscreen { get; set; } = true;
        public bool UseCustomRes { get; set; }
        public bool IsExclusiveFullscreen { get; set; }
        public bool StartMinimized { get; set; }
        public bool UsePowerSave { get; set; }
        public bool SuspendLoad { get; set; }
        public bool UseMobileUI { get; set; }
        public bool UseHDR { get; set; }

        /// <summary>FPS unlock (UnlockerStub injection + framerate write). Default on; when off the stub is not loaded at all.</summary>
        public bool FpsUnlock { get; set; } = true;

        /// <summary>Built-in Auto Pickup plugin: inject plugins\Autopickup\Autopickup.dll together with the fps stub. Default on.</summary>
        public bool AutoPickup { get; set; } = true;

        /// <summary>Start BetterGI 3 seconds after the game starts and kill it when the game exits. Default off.</summary>
        public bool LinkBetterGi { get; set; }

        public int FPSTarget { get; set; } = 120;
        public int CustomResX { get; set; } = 1920;
        public int CustomResY { get; set; } = 1080;
        public int MonitorNum { get; set; } = 1;
        public int Priority { get; set; } = 3;
        public string AdditionalCommandLine { get; set; } = "";

        public long LastVersionNotify { get; set; }

        public List<string> DllList { get; set; } = new();
    }
}
