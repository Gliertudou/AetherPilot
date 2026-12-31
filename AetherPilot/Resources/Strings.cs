using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace AetherPilot.Resources
{
    /// <summary>
    /// Message strings for <see cref="CultureInfo.CurrentUICulture"/>, from Strings.resx and its translations (Strings.zh-Hans.resx, ...).
    /// The property name is the resource key.
    /// </summary>
    internal static class Strings
    {
        private static readonly ResourceManager ResourceManager = new(typeof(Strings).FullName!, typeof(Strings).Assembly);

        private static string Get([CallerMemberName] string key = "")
            => ResourceManager.GetString(key, CultureInfo.CurrentUICulture) ?? key;

        public static string AppName => Get();
        public static string Error => Get();
        public static string Success => Get();

        /// <summary>{0}: fps</summary>
        public static string TrayTextFormat => Get();

        /// <summary>{0}: current version, {1}: latest version</summary>
        public static string NewVersionFormat => Get();

        /// <summary>{0}: dll path</summary>
        public static string InvalidDllFormat => Get();

        /// <summary>{0}: game path</summary>
        public static string CurrentPathFormat => Get();
        public static string Searching => Get();

        /// <summary>{0}: count</summary>
        public static string FoundInstallationsFormat => Get();

        /// <summary>{0}: game path</summary>
        public static string GameFoundFormat => Get();

        /// <summary>{0}: game exe names</summary>
        public static string SelectGameExeFormat => Get();
        public static string WrongFolder => Get();

        public static string UnlockerInGameFolder => Get();
        public static string GamePathInvalid => Get();
        public static string GameAlreadyRunning => Get();

        /// <summary>{0}: win32 error</summary>
        public static string CreateProcessFailedFormat => Get();

        /// <summary>{0}: dll name, {1}: error</summary>
        public static string DllInjectionFailedFormat => Get();

        /// <summary>{0}: win32 error</summary>
        public static string StubLoadFailedFormat => Get();
        public static string StubHookResolveFailed => Get();

        /// <summary>{0}: win32 error</summary>
        public static string WindowHookFailedFormat => Get();

        /// <summary>{0}: win32 error</summary>
        public static string PostMessageFailedFormat => Get();
        public static string StubNoResponse => Get();

        /// <summary>{0}: error</summary>
        public static string AutoPickupInjectionFailedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string AutoPickupConfigOpenFailedFormat => Get();

        // bottom navigation
        public static string NavHome => Get();
        public static string NavSwitches => Get();
        public static string NavPickup => Get();
        public static string NavOptions => Get();
        public static string NavMore => Get();

        // home page status summary
        public static string StatusFpsUnlock => Get();
        public static string StatusAutoPickup => Get();
        public static string StatusHdr => Get();
        public static string StatusOn => Get();
        public static string StatusOff => Get();
        public static string PathNotSet => Get();

        // auto pickup blacklist / whitelist editor
        public static string PickupListsHint => Get();
        public static string PickupListsUnsaved => Get();
        public static string PickupListsSaved => Get();

        /// <summary>Status shown after switching the active blacklist preset. {0}: 1..3</summary>
        public static string PickupListsPresetSwitchedFormat => Get();
        public static string PickupListsWhitelistOnHint => Get();
        public static string PickupListsWhitelistOffHint => Get();
        public static string PickupListsErrorNoPermission => Get();
        public static string PickupListsErrorFileInUse => Get();

        /// <summary>{0}: raw system message</summary>
        public static string PickupListsErrorIoFormat => Get();

        /// <summary>{0}: error</summary>
        public static string PickupListsSaveFailedFormat => Get();

        /// <summary>{0}: active config file name (Autopickup.ini or config.ini)</summary>
        public static string PickupOpenConfigFormat => Get();

        /// <summary>{0}: active config file name</summary>
        public static string PickupNoteFormat => Get();

        /// <summary>{0}: active config file name</summary>
        public static string PickupListsHintFormat => Get();
        public static string PickupListsUnsavedPromptTitle => Get();
        public static string PickupListsUnsavedPrompt => Get();

        /// <summary>{0}: item count</summary>
        public static string PickupTempBlacklistCountFormat => Get();

        /// <summary>{0}: item count</summary>
        public static string PickupTempBlacklistClearedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string PickupTempBlacklistClearFailedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string PickupTempBlacklistReadFailedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string BetterGiLaunchFailedFormat => Get();
    }
}
