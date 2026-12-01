using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using EmoTracker.Services;
using EmoTracker.Services.Dialogs;
using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Android <see cref="IDialogService"/>: message boxes render as an in-view
    /// overlay (<see cref="MobileDialogHost"/>) and file pickers go through the
    /// Android document picker. Picked documents are content:// URIs, so they
    /// are copied to the cache directory and that local path is returned,
    /// because callers expect a readable file path.
    /// </summary>
    public class AndroidDialogService : IDialogService
    {
        // Sync variants are no-ops, matching the desktop AvaloniaDialogService.
        public bool? ShowYesNoCancel(string title, string message) => true;
        public bool ShowYesNo(string title, string message, bool defaultYes = true) => defaultYes;
        public void ShowOK(string title, string message) { }
        public string OpenFile(string filter, string initialDirectory) => null;
        public string SaveFile(string filter, string initialDirectory) => null;

        static Task<MessageDialogResult> Show(string title, string message, MessageDialogButtons buttons)
        {
            var host = MobileDialogHost.Current;
            if (host == null)
            {
                Log.Warning("Dialog requested before the mobile shell exists: {Title}", title);
                return Task.FromResult(MessageDialogResult.Cancel);
            }
            return host.ShowAsync(title, message, buttons);
        }

        public async Task<bool?> ShowYesNoCancelAsync(string title, string message)
        {
            return await Show(title, message, MessageDialogButtons.YesNoCancel) switch
            {
                MessageDialogResult.Yes => (bool?)true,
                MessageDialogResult.No => false,
                _ => null,
            };
        }

        public async Task<bool> ShowYesNoAsync(string title, string message, bool defaultYes = true)
        {
            return await Show(title, message, MessageDialogButtons.YesNo) == MessageDialogResult.Yes;
        }

        public Task ShowOKAsync(string title, string message)
        {
            return Show(title, message, MessageDialogButtons.Ok);
        }

        public async Task<string> OpenFileAsync(string filter, string initialDirectory)
        {
            var topLevel = GetTopLevel();
            if (topLevel == null)
                return null;

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open File",
                AllowMultiple = false,
                FileTypeFilter = ParseFilter(filter),
            });
            if (files.Count == 0)
                return null;

            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "picked");
                Directory.CreateDirectory(dir);
                string local = Path.Combine(dir, Path.GetFileName(files[0].Name));

                await using (var src = await files[0].OpenReadAsync())
                await using (var dst = File.Create(local))
                    await src.CopyToAsync(dst);

                return local;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to copy picked file");
                return null;
            }
        }

        /// <summary>
        /// Interim behaviour until the mobile Menu provides save naming: saves
        /// go to a timestamped file in the requested (default: saves) folder.
        /// </summary>
        public Task<string> SaveFileAsync(string filter, string initialDirectory)
        {
            string dir = string.IsNullOrEmpty(initialDirectory) ? MobileSession.SavesPath : initialDirectory;
            return Task.FromResult(Path.Combine(dir, $"save_{DateTime.Now:yyyyMMdd_HHmmss}.json"));
        }

        static TopLevel GetTopLevel()
        {
            var view = (Avalonia.Application.Current?.ApplicationLifetime as ISingleViewApplicationLifetime)?.MainView;
            return view != null ? TopLevel.GetTopLevel(view) : null;
        }

        // Android's picker filters by MIME type, so patterns alone don't filter.
        // Common EmoTracker extensions are mapped; anything else allows all files.
        static IReadOnlyList<FilePickerFileType> ParseFilter(string wpfFilter)
        {
            var types = new List<FilePickerFileType>();
            if (string.IsNullOrEmpty(wpfFilter))
                return types;

            var parts = wpfFilter.Split('|');
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                var patterns = parts[i + 1].Split(';').Select(p => p.Trim()).ToList();
                var mimes = new List<string>();
                foreach (var p in patterns)
                {
                    if (p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) mimes.Add("application/json");
                    else if (p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) mimes.Add("application/zip");
                }
                // Some file managers report .json as octet-stream or text/plain.
                mimes.Add("application/octet-stream");
                mimes.Add("text/plain");

                types.Add(new FilePickerFileType(parts[i]) { Patterns = patterns, MimeTypes = mimes });
            }
            return types;
        }
    }
}
