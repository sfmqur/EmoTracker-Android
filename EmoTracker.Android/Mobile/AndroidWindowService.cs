using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using EmoTracker.Services;
using System;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Android <see cref="IWindowService"/>. There is no resizable main window
    /// or cursor; URLs open through the system launcher.
    /// </summary>
    public class AndroidWindowService : IWindowService
    {
        public double MainWindowWidth { get => 0; set { } }
        public double MainWindowHeight { get => 0; set { } }

        public void FocusMainWindow() { }

        public void SetCursor(Cursor cursor) { }

        // No general file manager intent for app-private folders.
        public void OpenFolder(string path) { }

        public void OpenUrl(string url)
        {
            var view = (Avalonia.Application.Current?.ApplicationLifetime as ISingleViewApplicationLifetime)?.MainView;
            var topLevel = view != null ? TopLevel.GetTopLevel(view) : null;
            if (topLevel != null && Uri.TryCreate(url, UriKind.Absolute, out var uri))
                _ = topLevel.Launcher.LaunchUriAsync(uri);
        }
    }
}
