using Microsoft.Win32;

namespace HtmlPresenter;

/// <summary>Runs one presentation: places the two windows, keeps them in sync and saves the notes into the deck.</summary>
internal sealed class PresenterContext : ApplicationContext
{
    readonly Settings settings;
    readonly DeckFile deck;
    readonly SlidesForm slides = new();
    readonly NotesForm notes;
    readonly System.Windows.Forms.Timer saveTimer = new() { Interval = 700 };
    readonly System.Windows.Forms.Timer displayTimer = new() { Interval = 1500 };
    readonly Dictionary<int, string> slideNotes;
    readonly bool notesInFile;
    DeckInfo? info;
    int current;
    bool imported;
    bool dirty;
    bool arranging;
    bool closing;
    bool exited;

    public PresenterContext(string path, Settings settings, bool chooseScreens)
    {
        this.settings = settings;
        deck = new DeckFile(path);
        var stored = deck.ReadNotes();
        notesInFile = stored is not null;
        slideNotes = stored ?? [];
        notes = new NotesForm(settings.FontSize) { Text = $"Speaker notes - {Path.GetFileName(path)}" };

        slides.DeckLoaded += OnDeckLoaded;
        slides.SlideChanged += index =>
        {
            current = index;
            ShowCurrent();
        };
        notes.NextRequested += slides.Next;
        notes.PreviousRequested += slides.Previous;
        notes.FirstRequested += () => slides.GoTo(0);
        notes.LastRequested += () => slides.GoTo(int.MaxValue);
        notes.KeyRequested += slides.Key;
        notes.NoteEdited += OnNoteEdited;
        notes.SaveRequested += () => Save();
        notes.ScreensRequested += () => _ = ArrangeAsync(chooseScreens: true);
        notes.FontSizeChanged += size =>
        {
            settings.FontSize = size;
            settings.Save();
        };
        saveTimer.Tick += (_, _) => Save();
        displayTimer.Tick += (_, _) =>
        {
            displayTimer.Stop();
            _ = ArrangeAsync(chooseScreens: false);
        };
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        slides.FormClosing += OnClosing;
        notes.FormClosing += OnClosing;
        slides.FormClosed += (_, _) => ExitThread();
        notes.FormClosed += (_, _) => ExitThread();

        // Creating the forms installed the WinForms synchronization context; start once the message loop runs.
        SynchronizationContext.Current!.Post(_ => _ = StartAsync(path, chooseScreens), null);
    }

    async Task StartAsync(string path, bool chooseScreens)
    {
        try
        {
            if (!await ArrangeAsync(chooseScreens))
            {
                ExitThread();
                return;
            }
            slides.Show();
            notes.Show();
            notes.Activate();
            notes.SetStatus(notesInFile
                ? $"Notes are saved inside {Path.GetFileName(path)} as you type."
                : $"Edits are saved inside {Path.GetFileName(path)} as you type.");
            await slides.OpenAsync(path);
        }
        catch (Exception e)
        {
            Program.ShowError(e);
            ExitThread();
        }
    }

    async Task<bool> ArrangeAsync(bool chooseScreens)
    {
        if (arranging) return false;
        arranging = true;
        try
        {
            var layout = await ChooseLayoutAsync(chooseScreens);
            if (layout is null) return false;

            if (layout.SingleScreen)
            {
                var area = layout.Slides.WorkingArea;
                var width = area.Width * 62 / 100;
                slides.Place(new Rectangle(area.X, area.Y, width, area.Height));
                notes.ShowWindowed(new Rectangle(area.X + width, area.Y, area.Width - width, area.Height));
            }
            else
            {
                slides.Place(layout.Slides.Bounds);
                notes.ShowMaximized(layout.Notes);
            }
            return true;
        }
        finally
        {
            arranging = false;
        }
    }

    async Task<Layout?> ChooseLayoutAsync(bool chooseScreens)
    {
        var displays = Display.All();
        if (displays.Count == 1) return new Layout(displays[0], displays[0]);

        var key = Display.SetupKey(displays);
        if (!chooseScreens && settings.Setups.TryGetValue(key, out var saved))
        {
            var slidesDisplay = displays.FirstOrDefault(display => display.Id == saved.Slides);
            var notesDisplay = displays.FirstOrDefault(display => display.Id == saved.Notes);
            if (slidesDisplay is not null && notesDisplay is not null && slidesDisplay != notesDisplay)
                return new Layout(slidesDisplay, notesDisplay);
        }

        var layout = await ScreenPicker.ChooseAsync(displays);
        if (layout is not null)
        {
            settings.Setups[key] = new ScreenChoice(layout.Slides.Id, layout.Notes.Id);
            settings.Save();
        }
        return layout;
    }

    // Docking, undocking or plugging in a projector: re-apply the remembered (or newly chosen) screens.
    void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (exited || !notes.IsHandleCreated) return;
        notes.BeginInvoke(() =>
        {
            displayTimer.Stop();
            displayTimer.Start();
        });
    }

    void OnDeckLoaded(DeckInfo deckInfo)
    {
        info = deckInfo;
        // A deck without a notes block yet starts from notes written in its slides (e.g. <aside class="notes">).
        if (!notesInFile && !imported)
        {
            imported = true;
            for (var i = 0; i < deckInfo.Notes.Length; i++)
            {
                if (deckInfo.Notes[i].Length > 0) slideNotes.TryAdd(i + 1, deckInfo.Notes[i]);
            }
        }
        ShowCurrent();
    }

    void ShowCurrent()
    {
        if (info is null) return;
        var count = Math.Max(info.Count, 1);
        current = Math.Clamp(current, 0, count - 1);
        notes.ShowSlide(current, count, Title(current), current + 1 < count ? Title(current + 1) : null,
            slideNotes.GetValueOrDefault(current + 1, ""));
    }

    string Title(int index) =>
        info is not null && index < info.Titles.Length && info.Titles[index].Length > 0 ? info.Titles[index] : $"Slide {index + 1}";

    void OnNoteEdited(string text)
    {
        slideNotes[current + 1] = text;
        dirty = true;
        notes.SetStatus("Editing...");
        saveTimer.Stop();
        saveTimer.Start();
    }

    bool Save()
    {
        saveTimer.Stop();
        if (!dirty) return true;
        try
        {
            deck.SaveNotes(slideNotes);
            dirty = false;
            notes.SetStatus($"Saved in {Path.GetFileName(deck.Path)} at {DateTime.Now:HH:mm:ss}");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notes.SetStatus($"Not saved yet: {e.Message}", error: true);
            saveTimer.Start();
            return false;
        }
    }

    void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (closing) return;
        if (!Save() && MessageBox.Show(
                "The speaker notes could not be saved into the presentation. Close anyway and lose the latest edits?",
                "HTML Presenter", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.No)
        {
            e.Cancel = true;
            return;
        }
        closing = true;
    }

    protected override void ExitThreadCore()
    {
        if (exited) return;
        exited = true;
        closing = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        saveTimer.Stop();
        displayTimer.Stop();
        slides.Close();
        notes.Close();
        base.ExitThreadCore();
    }
}
