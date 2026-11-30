using EmoTracker.Core;
using Serilog;
using System;
using System.IO;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Session persistence for Android: autosave when the app is backgrounded
    /// and resume from that autosave on the next launch.
    /// </summary>
    public static class MobileSession
    {
        public static string SavesPath => Path.Combine(UserDirectory.Path, "saves");

        public static string AutosavePath => Path.Combine(SavesPath, "autosave.json");

        /// <summary>
        /// Writes the current tracker progress to <see cref="AutosavePath"/>.
        /// No-op when no pack is loaded. Never throws. Returns whether a
        /// save was written.
        /// </summary>
        public static bool Autosave()
        {
            try
            {
                var model = ApplicationModel.Instance;
                if (model?.PrimaryState?.PackageInstance?.GamePackage == null)
                    return false;

                Directory.CreateDirectory(SavesPath);

                // Write to a temp file first so a kill mid-write can't corrupt
                // the previous autosave.
                string temp = AutosavePath + ".tmp";
                if (model.SaveProgressSnapshot(temp))
                {
                    File.Move(temp, AutosavePath, overwrite: true);
                    Log.Debug("Autosaved {Package}", model.PrimaryState.PackageInstance.GamePackage.UniqueID);
                    return true;
                }
                else
                {
                    Log.Warning("Autosave failed for {Package}", model.PrimaryState.PackageInstance.GamePackage.UniqueID);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Autosave failed");
            }
            return false;
        }

        /// <summary>
        /// Initializes the application model. When an autosave exists, the
        /// model's usual "load the last active pack" step is skipped, because
        /// <see cref="Resume"/> loads the autosave's own pack and variant and
        /// loading a pack only to replace it doubles cold-start time.
        /// Returns whether there is an autosave to resume.
        /// </summary>
        public static bool InitializeModel()
        {
            var settings = Data.ApplicationSettings.Instance;
            bool haveAutosave = File.Exists(AutosavePath);

            // LoadDefaultPackage prefers CommandLinePackage (never set on
            // Android, and not persisted) and loads nothing when that names
            // no installed pack.
            if (haveAutosave)
                settings.CommandLinePackage = "\0resume-from-autosave";
            try
            {
                ApplicationModel.Instance.Initialize();
            }
            finally
            {
                if (haveAutosave)
                    settings.CommandLinePackage = null;
            }
            return haveAutosave;
        }

        /// <summary>
        /// Restores the autosave (after the window context is registered),
        /// falling back to the last active pack if it can't be restored.
        /// </summary>
        public static void Resume(bool haveAutosave)
        {
            if (!haveAutosave)
                return;

            // LoadProgress loads into the primary state, which only exists
            // once a pack is open. InitializeModel skipped that, so give the
            // save an empty tab to load into (as opening a save into a new
            // tab does on desktop); the save then brings its own pack.
            var model = ApplicationModel.Instance;
            if (model.PrimaryState == null)
                model.NewEmptyTab();

            if (!TryResume())
            {
                Log.Warning("Could not restore {Path}; opening the last pack instead", AutosavePath);
                // Replaces the empty tab.
                model.LoadDefaultPackage();
            }
        }

        static bool TryResume()
        {
            try
            {
                return ApplicationModel.Instance.LoadProgress(AutosavePath);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to resume from autosave");
                return false;
            }
        }
    }
}
