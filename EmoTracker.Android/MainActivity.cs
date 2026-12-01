using Android.App;
using Android.Content.PM;
using Avalonia;
using Avalonia.Android;
using System;

namespace EmoTracker.Droid
{
    /// <summary>
    /// Android entry point. Plays the role of the desktop Program.cs: performs
    /// process-wide setup, then hands off to the shared <see cref="App"/>, which
    /// detects the single-view lifetime and builds the mobile shell.
    /// </summary>
    [Activity(
        Label = "EmoTracker",
        Theme = "@style/EmoTheme.NoActionBar",
        Icon = "@mipmap/appicon",
        MainLauncher = true,
        LaunchMode = LaunchMode.SingleTop,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
                               ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize |
                               ConfigChanges.UiMode | ConfigChanges.Density)]
    public class MainActivity : AvaloniaMainActivity<App>
    {
        protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
        {
            AndroidPlatform.Initialize(this);
            Mobile.MobileFeedback.Activity = this;

            // Same as desktop Program.Main: shared Data code builds pack:// URIs,
            // which .NET does not register by default.
            if (!UriParser.IsKnownScheme("pack"))
                UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);

            return base.CustomizeAppBuilder(builder)
                .LogToTrace();
        }

        protected override void OnPause()
        {
            // Android may kill a backgrounded app without warning; snapshot
            // tracker progress every time we leave the foreground.
            Mobile.MobileSession.Autosave();
            base.OnPause();
        }
    }
}
