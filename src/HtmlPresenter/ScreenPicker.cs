namespace HtmlPresenter;

/// <summary>
/// Shows a full-screen prompt on every screen: click the screen for the slides, then, with three or
/// more screens, the one for the notes. With two screens the notes simply go to the other one.
/// </summary>
internal static class ScreenPicker
{
    public static Task<Layout?> ChooseAsync(IReadOnlyList<Display> displays)
    {
        var result = new TaskCompletionSource<Layout?>();
        var forms = new List<PickerForm>();
        Display? slides = null;

        void Finish(Layout? layout)
        {
            if (!result.TrySetResult(layout)) return;
            foreach (var form in forms) form.Close();
        }

        void Picked(Display display)
        {
            if (slides is null)
            {
                slides = display;
                if (displays.Count == 2)
                {
                    Finish(new Layout(display, displays.First(other => other.Id != display.Id)));
                    return;
                }
            }
            else if (display.Id != slides.Id)
            {
                Finish(new Layout(slides, display));
                return;
            }
            foreach (var form in forms) form.ShowStep(slides);
        }

        foreach (var display in displays) forms.Add(new PickerForm(display, Picked, () => Finish(null)));
        foreach (var form in forms)
        {
            form.ShowStep(null);
            form.Show();
        }
        forms[0].Activate();
        return result.Task;
    }

    sealed class PickerForm : Form
    {
        readonly Display display;
        readonly Label label = new()
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 24f),
        };

        public PickerForm(Display display, Action<Display> picked, Action cancel)
        {
            this.display = display;
            Text = "Choose screens - HTML Presenter";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = display.Bounds;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Cursor = Cursors.Hand;
            BackColor = Theme.Background;
            Controls.Add(label);
            label.Click += (_, _) => picked(display);
            Click += (_, _) => picked(display);
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) cancel(); };
            FormClosed += (_, _) => cancel();
        }

        public void ShowStep(Display? slides)
        {
            if (slides?.Id == display.Id)
            {
                BackColor = Color.FromArgb(0, 102, 204);
                Cursor = Cursors.Default;
                label.Text = $"SLIDES\n\n{display.Label}";
            }
            else if (slides is null)
            {
                label.Text = $"Click this screen to show the SLIDES here\n(the screen you share or project)\n\n{display.Label}\n\nEsc cancels";
            }
            else
            {
                label.Text = $"Click this screen to show the SPEAKER NOTES here\n\n{display.Label}\n\nEsc cancels";
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = display.Bounds;
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            Bounds = display.Bounds;
        }
    }
}
