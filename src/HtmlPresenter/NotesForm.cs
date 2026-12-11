namespace HtmlPresenter;

/// <summary>The presenter's own window: editable notes for the current slide, adjustable text size.</summary>
internal sealed class NotesForm : Form
{
    readonly Label slideLabel = NewLabel(16f, FontStyle.Bold, Theme.Accent);
    readonly Label titleLabel = NewLabel(22f, FontStyle.Bold, Theme.Text);
    readonly Label nextLabel = NewLabel(12f, FontStyle.Regular, Theme.Muted);
    readonly Label statusLabel = NewLabel(11f, FontStyle.Regular, Theme.Muted);
    readonly Label fontLabel = NewLabel(11f, FontStyle.Regular, Theme.Muted);
    readonly Panel editorBorder = new() { Dock = DockStyle.Fill, Padding = new Padding(2), BackColor = Theme.Border, Margin = new Padding(0, 8, 0, 12) };
    readonly TextBox editor = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        WordWrap = true,
        AcceptsReturn = true,
        ScrollBars = ScrollBars.Vertical,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        TabStop = false,
        PlaceholderText = "No notes for this slide. Click here to write some.",
    };
    readonly FlatButton previous = new("Previous");
    readonly FlatButton next = new("Next");
    int fontSize;
    bool showing;

    public event Action? NextRequested;
    public event Action? PreviousRequested;
    public event Action? FirstRequested;
    public event Action? LastRequested;
    public event Action? ScreensRequested;
    public event Action? SaveRequested;
    public event Action? NotesToggleRequested;
    public event Action? FullScreenRequested;
    public event Action<string>? KeyRequested;
    public event Action<string>? NoteEdited;
    public event Action<int>? FontSizeChanged;

    public NotesForm(int fontSize)
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Text = "Speaker notes - HTML Presenter";
        Icon = Theme.Icon;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = new Font("Segoe UI", 11f);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(420, 320);
        KeyPreview = true;

        var smaller = new FlatButton("A-");
        var larger = new FlatButton("A+");
        var screens = new FlatButton("Screens...");
        smaller.Click += (_, _) => ChangeFont(-2);
        larger.Click += (_, _) => ChangeFont(+2);
        screens.Click += (_, _) => ScreensRequested?.Invoke();
        previous.Click += (_, _) => PreviousRequested?.Invoke();
        next.Click += (_, _) => NextRequested?.Invoke();

        var tools = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        fontLabel.Margin = new Padding(8, 6, 2, 0);
        tools.Controls.AddRange([smaller, fontLabel, larger, screens]);

        var header = Grid(2);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        slideLabel.Anchor = AnchorStyles.Left;
        header.Controls.Add(slideLabel, 0, 0);
        header.Controls.Add(tools, 1, 0);

        titleLabel.AutoSize = false;
        titleLabel.AutoEllipsis = true;
        titleLabel.Dock = DockStyle.Fill;
        titleLabel.Height = 48;

        var surface = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 14), BackColor = Theme.Surface };
        surface.Controls.Add(editor);
        editorBorder.Controls.Add(surface);
        surface.Click += (_, _) => editor.Focus();

        var footer = Grid(4);
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        nextLabel.AutoSize = false;
        nextLabel.Dock = DockStyle.Fill;
        nextLabel.TextAlign = ContentAlignment.MiddleLeft;
        nextLabel.AutoEllipsis = true;
        nextLabel.Margin = new Padding(16, 0, 8, 0);
        statusLabel.AutoSize = false;
        statusLabel.Dock = DockStyle.Fill;
        statusLabel.TextAlign = ContentAlignment.MiddleRight;
        statusLabel.AutoEllipsis = true;
        previous.Margin = Padding.Empty;
        footer.Controls.Add(previous, 0, 0);
        footer.Controls.Add(next, 1, 0);
        footer.Controls.Add(nextLabel, 2, 0);
        footer.Controls.Add(statusLabel, 3, 0);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(24, 18, 24, 18) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(titleLabel, 0, 1);
        root.Controls.Add(editorBorder, 0, 2);
        root.Controls.Add(footer, 0, 3);
        Controls.Add(root);

        editor.TextChanged += (_, _) => { if (!showing) NoteEdited?.Invoke(editor.Text.Replace("\r\n", "\n")); };
        editor.Enter += (_, _) => editorBorder.BackColor = Theme.Accent;
        editor.Leave += (_, _) => editorBorder.BackColor = Theme.Border;
        editor.HandleCreated += (_, _) => Theme.UseDarkScrollBars(editor);

        SetFontSize(fontSize);
        ShowLoading();
    }

    public void ShowLoading()
    {
        slideLabel.Text = "Loading the presentation...";
        titleLabel.Text = "";
        nextLabel.Text = "";
        previous.Enabled = next.Enabled = false;
    }

    public void ShowSlide(int index, int count, string title, string? nextTitle, string note)
    {
        slideLabel.Text = $"Slide {index + 1} / {count}";
        titleLabel.Text = title;
        nextLabel.Text = nextTitle is null ? "Last slide" : $"Next: {nextTitle}";
        previous.Enabled = index > 0;
        next.Enabled = index < count - 1;

        showing = true;
        editor.Text = note.Replace("\r\n", "\n").Replace("\n", "\r\n");
        editor.SelectionStart = 0;
        editor.ScrollToCaret();
        showing = false;
    }

    public void SetStatus(string text, bool error = false)
    {
        statusLabel.Text = text;
        statusLabel.ForeColor = error ? Theme.Error : Theme.Muted;
    }

    public void ShowMaximized(Display display)
    {
        var area = display.WorkingArea;
        WindowState = FormWindowState.Normal;
        Bounds = new Rectangle(area.X + area.Width / 8, area.Y + area.Height / 8, area.Width * 3 / 4, area.Height * 3 / 4);
        WindowState = FormWindowState.Maximized;
    }

    public void ShowWindowed(Rectangle bounds)
    {
        WindowState = FormWindowState.Normal;
        Bounds = bounds;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitleBar(this);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            // Presentation clickers send PageDown/PageUp: they always change the slide, even while editing.
            case Keys.PageDown: NextRequested?.Invoke(); return true;
            case Keys.PageUp: PreviousRequested?.Invoke(); return true;
            case Keys.Control | Keys.S: SaveRequested?.Invoke(); return true;
            case Keys.F11: FullScreenRequested?.Invoke(); return true;
            case Keys.Control | Keys.Oemplus:
            case Keys.Control | Keys.Add:
                ChangeFont(+2);
                return true;
            case Keys.Control | Keys.OemMinus:
            case Keys.Control | Keys.Subtract:
                ChangeFont(-2);
                return true;
            case Keys.Escape when editor.Focused: ActiveControl = null; return true;
        }

        if (!editor.Focused)
        {
            switch (keyData)
            {
                case Keys.Right or Keys.Space or Keys.Enter: NextRequested?.Invoke(); return true;
                case Keys.Left or Keys.Back: PreviousRequested?.Invoke(); return true;
                case Keys.Home: FirstRequested?.Invoke(); return true;
                case Keys.End: LastRequested?.Invoke(); return true;
                case Keys.R: KeyRequested?.Invoke("r"); return true;
                case Keys.N: NotesToggleRequested?.Invoke(); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void ChangeFont(int delta)
    {
        SetFontSize(fontSize + delta);
        FontSizeChanged?.Invoke(fontSize);
    }

    void SetFontSize(int size)
    {
        fontSize = Math.Clamp(size, Settings.MinFontSize, Settings.MaxFontSize);
        editor.Font = new Font("Segoe UI", fontSize);
        fontLabel.Text = $"{fontSize} pt";
    }

    static Label NewLabel(float size, FontStyle style, Color color) =>
        new() { AutoSize = true, Font = new Font("Segoe UI", size, style), ForeColor = color, Margin = Padding.Empty };

    static TableLayoutPanel Grid(int columns) =>
        new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = columns, RowCount = 1, Margin = Padding.Empty };

    /// <summary>A button that never takes the keyboard focus, so arrow keys and the clicker keep driving the slides.</summary>
    sealed class FlatButton : Button
    {
        public FlatButton(string text)
        {
            Text = text;
            AutoSize = true;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.ButtonFill;
            ForeColor = Theme.Text;
            Padding = new Padding(10, 4, 10, 4);
            Margin = new Padding(8, 0, 0, 0);
            Cursor = Cursors.Hand;
            TabStop = false;
            FlatAppearance.BorderColor = Theme.Border;
            FlatAppearance.MouseOverBackColor = Theme.ButtonHover;
            FlatAppearance.MouseDownBackColor = Theme.Border;
            SetStyle(ControlStyles.Selectable, false);
        }
    }
}
