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
        public static string AutoStartNoticeTitle => Get();
        public static string AutoStartNoticeBody => Get();
        public static string ExistingGameNoticeTitle => Get();
        public static string ExistingGameNoticeBody => Get();
        public static string MultipleGamesTitle => Get();

        /// <summary>{0}: running game process count</summary>
        public static string MultipleGamesBodyFormat => Get();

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
        public static string PickupFuzzyTitle => Get();
        public static string PickupFuzzyInvalidFormat => Get();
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

        // plugin config editor (auto-generated from config.ini Name / Type / Value / help)
        public static string PluginEditorOpen => Get();

        /// <summary>{0}: config file name</summary>
        public static string PluginEditorTitleFormat => Get();
        public static string PluginEditorSearchLabel => Get();
        public static string PluginEditorOnlyEnabled => Get();
        public static string PluginEditorSave => Get();
        public static string PluginEditorReload => Get();
        public static string PluginEditorClose => Get();

        /// <summary>{0}: option count, {1}: config file name</summary>
        public static string PluginEditorStatusLoadedFormat => Get();
        public static string PluginEditorStatusDirty => Get();

        /// <summary>{0}: config file name</summary>
        public static string PluginEditorStatusSavedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string PluginEditorSaveFailedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string PluginEditorOpenFailedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string PluginEditorLoadFailedFormat => Get();
        public static string PluginEditorDiscardPrompt => Get();
        public static string PluginEditorEmpty => Get();

        /// <summary>{0}: config file name</summary>
        public static string PluginEditorHintFormat => Get();
        public static string PluginEditorKeyEmpty => Get();
        public static string PluginEditorKeyPrompt => Get();

        // plugin game version guard
        /// <summary>{0}: plugin name, {1}: game version, {2}: declared rule</summary>
        public static string VersionBlockedUnsupportedFormat => Get();

        /// <summary>{0}: plugin name, {1}: invalid rule segment</summary>
        public static string VersionBlockedMalformedFormat => Get();
        public static string PluginSkippedTitle => Get();

        /// <summary>{0}: skipped plugin messages (one per line)</summary>
        public static string PluginSkippedBodyFormat => Get();

        // third-party dll trust & conflict detection
        public static string PluginTrustPromptTitle => Get();

        /// <summary>{0}: dll name, {1}: folder, {2}: fingerprint prefix</summary>
        public static string PluginTrustPromptFormat => Get();
        public static string DllTrustSelectHint => Get();

        /// <summary>{0}: fingerprint prefix</summary>
        public static string DllTrustTrustedFormat => Get();
        public static string DllTrustUntrusted => Get();
        public static string DllTrustChanged => Get();
        public static string DllTrustInvalid => Get();
        public static string DllTrustApproved => Get();
        public static string DllTrustApprovalFailed => Get();
        public static string DllTrustRevoked => Get();
        public static string DllTrustButton => Get();
        public static string DllRevokeButton => Get();

        /// <summary>{0}: comma separated conflicting dll names</summary>
        public static string DllConflictStatusFormat => Get();
        public static string DllConflictReportHeader => Get();

        /// <summary>{0}: dll name, {1}: candidate path</summary>
        public static string DllConflictLineFormat => Get();

        /// <summary>{0}: dll file name</summary>
        public static string DllConflictSkippedFormat => Get();

        /// <summary>{0}: dll file name</summary>
        public static string DllSkippedUntrustedFormat => Get();

        // in-app update check / download
        public static string UpdateSectionTitle => Get();
        public static string UpdateCheckButton => Get();
        public static string UpdateDownloadButton => Get();

        /// <summary>{0}: latest version</summary>
        public static string UpdateDownloadVersionFormat => Get();
        public static string UpdateInstallButton => Get();
        public static string UpdateAutoInstalling => Get();

        /// <summary>{0}: current version</summary>
        public static string UpdateCurrentVersionFormat => Get();
        public static string UpdateChecking => Get();

        /// <summary>{0}: current version</summary>
        public static string UpdateUpToDateFormat => Get();

        /// <summary>{0}: latest version, {1}: current version</summary>
        public static string UpdateAvailableFormat => Get();

        /// <summary>{0}: download progress percent</summary>
        public static string UpdateDownloadingFormat => Get();

        /// <summary>{0}: download progress percent, {1}: download speed</summary>
        public static string UpdateDownloadingSpeedFormat => Get();

        /// <summary>{0}: downloaded file name</summary>
        public static string UpdateDownloadedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string UpdateCheckFailedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string UpdateDownloadFailedFormat => Get();

        /// <summary>{0}: error</summary>
        public static string UpdateInstallFailedFormat => Get();
        public static string UpdateInstallConfirm => Get();
        public static string UpdateErrorNoAsset => Get();
        public static string UpdateErrorInvalidFile => Get();
        public static string UpdateErrorSizeMismatch => Get();

        /// <summary>{0}: HTTP status code</summary>
        public static string UpdateErrorHttpFormat => Get();

        // first-run user agreement
        public static string AgreementTitle => Get();
        public static string AgreementSubtitle => Get();
        public static string AgreementBody => Get();
        public static string AgreementAgree => Get();
        public static string AgreementExit => Get();
    }
}
