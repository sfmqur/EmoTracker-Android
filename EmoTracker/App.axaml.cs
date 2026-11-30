using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using EmoTracker.Core;
using EmoTracker.Services;
#if !ANDROID
using EmoTracker.Services.Updates;
#endif
using Serilog;
using Serilog.Events;
using System;
using System.IO;

namespace EmoTracker
{
    public partial class App : Avalonia.Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            Core.Services.Backends.LogService.SetServiceBackend(new Services.LogService());
            Core.Services.Backends.DispatchService.SetServiceBackend(new Services.DispatchService());

            try
            {
                string logDirectory = UserDirectory.LogPath;
                Log.Logger = new LoggerConfiguration()
                    .MinimumLevel.Verbose()
                    .Enrich.FromLogContext()
                    .WriteTo.File(Path.Combine(logDirectory, "emotracker_log.txt"),
                        rollingInterval: RollingInterval.Day,
                        buffered: true,
                        flushToDiskInterval: TimeSpan.FromSeconds(5),
                        restrictedToMinimumLevel: LogEventLevel.Information)
                    .WriteTo.Console(restrictedToMinimumLevel: LogEventLevel.Information)
                    .WriteTo.DeveloperTerminal()
                    .CreateLogger();
            }
            catch (Exception)
            {
            }

            //  Load application settings
            Data.ApplicationSettings.CreateInstance();

#if ANDROID
            // Android / single-view platforms: no windows. The mobile shell
            // (EmoTracker.Android/Mobile) is the root view.
            if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
            {
                Services.DialogService.SetBackend(new Mobile.AndroidDialogService());
                Services.WindowService.SetBackend(new Mobile.AndroidWindowService());
                singleView.MainView = new Mobile.MobileShellView();
            }
#else
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose;
                desktop.MainWindow = new MainWindow();
                UpdateService.Instance.StartBackgroundCheck();

                desktop.Exit += (s, e) =>
                {
                    try
                    {
                        UI.Media.ImageReferenceService.Instance.Stop();
                        UpdateService.Instance.Dispose();

                        if (e.ApplicationExitCode == 0)
                            Extensions.ExtensionManager.Instance.OnApplicationClosing();
                    }
                    catch { }
                    finally
                    {
                        Log.CloseAndFlush();
                    }
                };
            }
#endif

            base.OnFrameworkInitializationCompleted();
        }

    }
}
