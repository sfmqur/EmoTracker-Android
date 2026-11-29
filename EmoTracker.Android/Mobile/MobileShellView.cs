using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Root view of the Android app (replaces the desktop MainWindow).
    /// Placeholder until the bottom-toolbar shell (Map | Items | Pins | Menu)
    /// is built.
    /// </summary>
    public class MobileShellView : UserControl
    {
        public MobileShellView()
        {
            Background = Brushes.Black;
            Content = new TextBlock
            {
                Text = "EmoTracker for Android",
                FontSize = 24,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }
    }
}
