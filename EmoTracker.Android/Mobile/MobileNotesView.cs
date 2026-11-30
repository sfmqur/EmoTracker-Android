using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Sessions;
using EmoTracker.Services;
using EmoTracker.UI.Controls;
using System.Linq;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// The tracker's notes (the desktop status-bar notebook, owned by the
    /// Note Taking extension and saved with the tracker). Each note shows its
    /// Markdown; Edit swaps in a text box. The desktop editor reveals its Edit
    /// button on mouse hover, which touch has no equivalent for.
    /// </summary>
    public class MobileNotesView : ContentControl
    {
        static readonly IBrush CardBackground = new SolidColorBrush(Color.Parse("#FF262626"));

        readonly NoteTakingSite mSite;
        Note mEditing;

        public MobileNotesView(TrackerState state)
        {
            mSite = MobileMenuView.NotesSite(state);
            Rebuild();
        }

        void Rebuild()
        {
            if (mSite == null)
            {
                Content = MobileMenuView.List(MobileMenuView.Message("No pack loaded."));
                return;
            }

            var add = MobileMenuView.Row("", "Add note", null, () =>
            {
                var note = new MarkdownTextWithItemsNote();
                mSite.AddNote(note);
                mEditing = note;
                Rebuild();
            }, chevron: false);

            var rows = mSite.Notes.Select(Card).Prepend(add).ToList();
            if (!mSite.Notes.Any())
                rows.Add(MobileMenuView.Message("No notes yet. Notes are saved with the tracker.", small: true));
            Content = MobileMenuView.List(rows.ToArray());
        }

        Control Card(Note note)
        {
            var text = note as MarkdownTextNote;
            var body = new StackPanel { Spacing = 8 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };

            if (ReferenceEquals(note, mEditing) && text != null)
            {
                var editor = new TextBox
                {
                    Text = text.MarkdownSource,
                    AcceptsReturn = true,
                    TextWrapping = TextWrapping.Wrap,
                    MinHeight = 120,
                    Watermark = "Markdown text",
                };
                // Keep the text if the page is left without tapping Done.
                editor.LostFocus += (_, _) => text.MarkdownSource = editor.Text;
                body.Children.Add(editor);
                buttons.Children.Add(Button("Done", () =>
                {
                    text.MarkdownSource = editor.Text;
                    mEditing = null;
                    Rebuild();
                }));
                Avalonia.Threading.Dispatcher.UIThread.Post(() => editor.Focus(), Avalonia.Threading.DispatcherPriority.Loaded);
            }
            else
            {
                if (text == null || text.MarkdownSourceEmpty)
                {
                    body.Children.Add(new TextBlock { Text = "Empty note", Opacity = 0.5, FontStyle = FontStyle.Italic });
                }
                else
                {
                    body.Children.Add(new MarkdownViewer
                    {
                        [!MarkdownViewer.MarkdownProperty] = new Binding(nameof(MarkdownTextNote.MarkdownSource)) { Source = text },
                    });
                }

                if (text != null)
                {
                    buttons.Children.Add(Button("Edit", () =>
                    {
                        mEditing = note;
                        Rebuild();
                    }));
                }
            }

            buttons.Children.Add(Button("Delete", async () =>
            {
                bool empty = text == null || text.MarkdownSourceEmpty;
                if (empty || await DialogService.Instance.ShowYesNoAsync("Delete note", "Delete this note?", defaultYes: false))
                {
                    mSite.RemoveNote(note);
                    if (ReferenceEquals(mEditing, note))
                        mEditing = null;
                    Rebuild();
                }
            }));
            body.Children.Add(buttons);

            return new Border
            {
                Background = CardBackground,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 10),
                Child = body,
            };
        }

        static Button Button(string label, System.Action onClick)
        {
            var button = new Button { Content = label, MinHeight = 44, MinWidth = 88, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            button.Click += (_, _) => onClick();
            return button;
        }
    }
}
