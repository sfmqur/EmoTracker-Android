using Android.Content;
using Android.Content.PM;
using EmoTracker.Core;
using System;

namespace EmoTracker.Droid
{
    /// <summary>
    /// Process-wide Android setup that must happen before the shared App
    /// starts (it reads the user directory and version during startup).
    /// </summary>
    public static class AndroidPlatform
    {
        static bool sInitialized;

        /// <summary>Android app version (ApplicationDisplayVersion in the csproj), e.g. "0.1.0".</summary>
        public static string AppVersionName { get; private set; } = "?";

        /// <summary>Android version code (ApplicationVersion in the csproj).</summary>
        public static long AppVersionCode { get; private set; }

        /// <summary>
        /// Human-readable version: the independent Android app version plus
        /// the shared tracker core version that packs are checked against.
        /// </summary>
        public static string DisplayVersion =>
            string.Format("{0} (tracker core {1})", AppVersionName, ApplicationVersion.Current);

        public static void Initialize(Context context)
        {
            if (sInitialized)
                return;
            sInitialized = true;

            // App-specific external storage (Android/data/<id>/files): private to
            // the app and permission-free, but reachable over USB / adb so packs
            // and saves can be copied in and out. Falls back to internal storage
            // when external storage is unavailable.
            string root = context.GetExternalFilesDir(null)?.AbsolutePath ?? context.FilesDir.AbsolutePath;
            UserDirectory.RootOverride = root;

            // Pack compatibility (required_app_version) is checked against the
            // shared tracker core version from EmoTracker/Properties/AssemblyInfo.cs,
            // NOT the Android app version, so packs behave as on desktop.
            ApplicationVersion.SetCurrent(typeof(App).Assembly.GetName().Version);

            try
            {
                PackageInfo info = OperatingSystem.IsAndroidVersionAtLeast(33)
                    ? context.PackageManager.GetPackageInfo(context.PackageName, PackageManager.PackageInfoFlags.Of(0L))
                    : context.PackageManager.GetPackageInfo(context.PackageName, (PackageInfoFlags)0);

                AppVersionName = info.VersionName;
                AppVersionCode = OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
            }
            catch (Exception)
            {
            }
        }
    }
}
