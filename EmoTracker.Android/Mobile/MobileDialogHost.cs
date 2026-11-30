using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using EmoTracker.Services.Dialogs;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// In-view overlay that replaces desktop modal windows (Android has no
    /// top-level windows). The shell places one instance above its content;
    /// <see cref="Current"/> points at it. Requests queue and show one at a time.
    /// </summary>
    public class MobileDialogHost : Panel
    {
        public static MobileDialogHost Current { get; private set; }

        readonly Queue<(string title, string message, MessageDialogButtons buttons, TaskCompletionSource<MessageDialogResult> tcs)> mPending = new();
        bool mShowing;

        public MobileDialogHost()
        {
            Current = this;
            IsVisible = false;
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0));
        }

        public Task<MessageDialogResult> ShowAsync(string title, string message, MessageDialogButtons buttons)
        {
            var tcs = new TaskCompletionSource<MessageDialogResult>();
            mPending.Enqueue((title, message, buttons, tcs));
            ShowNext();
            return tcs.Task;
        }

        void ShowNext()
        {
            if (mShowing || mPending.Count == 0)
            {
                if (!mShowing)
                    IsVisible = false;
                return;
            }

            mShowing = true;
            var (title, message, buttons, tcs) = mPending.Dequeue();

            var buttonRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 8,
                Margin = new Thickness(0, 16, 0, 0),
            };

            void AddButton(string text, MessageDialogResult result)
            {
                var b = new Button { Content = text, MinWidth = 88, MinHeight = 44, HorizontalContentAlignment = HorizontalAlignment.Center };
                b.Click += (_, _) => Close(tcs, result);
                buttonRow.Children.Add(b);
            }

            switch (buttons)
            {
                case MessageDialogButtons.YesNoCancel:
                    AddButton("Cancel", MessageDialogResult.Cancel);
                    AddButton("No", MessageDialogResult.No);
                    AddButton("Yes", MessageDialogResult.Yes);
                    break;
                case MessageDialogButtons.YesNo:
                    AddButton("No", MessageDialogResult.No);
                    AddButton("Yes", MessageDialogResult.Yes);
                    break;
                default:
                    AddButton("OK", MessageDialogResult.Ok);
                    break;
            }

            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x2B)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(20),
                Margin = new Thickness(16),
                MaxWidth = 520,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new DockPanel
                {
                    Children =
                    {
                        new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 12), [DockPanel.DockProperty] = Dock.Top },
                        buttonRow,
                        new ScrollViewer
                        {
                            MaxHeight = 360,
                            Content = new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                        },
                    },
                },
            };
            DockPanel.SetDock(buttonRow, Dock.Bottom);

            Children.Clear();
            Children.Add(card);
            IsVisible = true;
        }

        void Close(TaskCompletionSource<MessageDialogResult> tcs, MessageDialogResult result)
        {
            mShowing = false;
            Children.Clear();
            tcs.TrySetResult(result);
            ShowNext();
        }
    }
}
