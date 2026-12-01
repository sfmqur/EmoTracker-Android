using EmoTracker.Core;
using EmoTracker.Data.Sessions;
using EmoTracker.Extensions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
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

                if (WriteSave(AutosavePath))
                {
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
                return LoadSave(AutosavePath);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to resume from autosave");
                return false;
            }
        }

        // Desktop single-pack saves carry only app-wide extension data, so
        // per-tracker extensions (the tracker's notes) would be lost on every
        // resume. Android saves add them under this key; the desktop app
        // ignores it when opening the file.
        const string TrackerExtensionsKey = "android_tracker_extensions";

        /// <summary>
        /// Writes the current tracker to <paramref name="path"/>, including
        /// its tracker extensions (notes). Goes through a temp file so a
        /// kill mid-write can't corrupt an existing save.
        /// </summary>
        public static bool WriteSave(string path)
        {
            var model = ApplicationModel.Instance;
            string temp = path + ".tmp";
            if (!model.SaveProgressSnapshot(temp))
                return false;

            try
            {
                var state = model.PrimaryState;
                EnsureTrackerExtensions(state);
                var data = new JObject();
                foreach (var ext in ExtensionManager.Instance.GetTrackerExtensions(state))
                {
                    var token = ext.SerializeToJson();
                    if (token != null)
                        data[ext.UID] = token;
                }
                if (data.Count > 0)
                {
                    JObject root;
                    using (var reader = new StreamReader(temp))
                        root = (JObject)JToken.ReadFrom(new JsonTextReader(reader));
                    root[TrackerExtensionsKey] = data;
                    File.WriteAllText(temp, root.ToString(Formatting.Indented));
                }
            }
            catch (Exception ex)
            {
                // The progress itself is saved; only the notes are missing.
                Log.Warning(ex, "Failed to add tracker extension data to {Path}", path);
            }

            File.Move(temp, path, overwrite: true);
            return true;
        }

        /// <summary>
        /// Loads a save into the current tracker, restoring the tracker
        /// extension data written by <see cref="WriteSave"/>.
        /// </summary>
        public static bool LoadSave(string path)
        {
            var model = ApplicationModel.Instance;
            if (!model.LoadProgress(path))
                return false;

            var state = model.PrimaryState;
            EnsureTrackerExtensions(state);
            try
            {
                JObject root;
                using (var reader = new StreamReader(path))
                    root = (JObject)JToken.ReadFrom(new JsonTextReader(reader));
                if (root[TrackerExtensionsKey] is JObject data)
                {
                    foreach (var ext in ExtensionManager.Instance.GetTrackerExtensions(state))
                    {
                        if (data[ext.UID] is JToken token)
                            ext.DeserializeFromJson(token);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to restore tracker extension data from {Path}", path);
            }
            return true;
        }

        /// <summary>
        /// Attaches per-tracker extensions (notes, variant switcher) to
        /// <paramref name="state"/> if it has none. A save loaded into an
        /// empty tab, which is how Android resumes, swaps the tab's pack
        /// without registering the tab with the extension manager.
        /// Idempotent.
        /// </summary>
        public static void EnsureTrackerExtensions(TrackerState state)
        {
            if (state?.PackageInstance != null)
                ExtensionManager.Instance.OnStateRegistered(state);
        }
    }
}
