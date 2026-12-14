# HTML Presenter

A small Windows app for presenting HTML slide decks on two screens. It uses WebView2, the Edge engine.

* **Slides** open full screen on the screen you share or project.
* **Speaker notes** open on the other screen. You can edit them, and **A+ / A-** changes their size.
* Edits are saved **automatically inside the HTML file**, in a block that browsers never display.
  There are no file dialogs and no browser permission prompts.
* Decks need no presenter code. The same HTML still opens normally in any browser.

## Install

```powershell
.\install.ps1              # per user, no administrator rights
```

The script publishes the app to `%LOCALAPPDATA%\Programs\HtmlPresenter`. It adds **HTML Presenter** to the Start menu and to **Open with** for `.html` files. It does not change your default app for HTML files.

It requires the .NET 9 Desktop Runtime and the WebView2 Runtime, which comes with Microsoft Edge.

## Uninstall

Close HTML Presenter, then run:

```powershell
.\uninstall.ps1                    # keeps your settings
.\uninstall.ps1 -RemoveSettings    # also removes settings and the WebView2 cache
```

It removes the app, the Start menu shortcut and the **Open with** entries. Your presentations and the notes saved inside them are not changed. `.\install.ps1 -Uninstall` does the same as `.\uninstall.ps1`.

## Present

* Right-click a deck and choose **Open with > HTML Presenter**. You can also drop a deck on the app, or start it and choose a file.
* The first time a screen setup appears, each screen shows a prompt. Click the screen for the **slides**. With three or more screens, then click the screen for the **notes**.
  * The choice is remembered for that set of screens, such as the office dock, a projector or a TV.
  * To choose again, hold **Shift** while starting, or click **Screens...** in the notes window.
* With a single screen, slides and notes open side by side, which is useful for rehearsing.
  * Drag the edge between them to make the slides larger or smaller. The split is remembered.
  * **N** hides the notes, and the slides take the whole width.
* The slides window never has a title bar, so sharing it shows only the slides.
* Docking, undocking or plugging in a projector during a presentation applies the remembered layout again.

| Where | Keys |
|---|---|
| Both windows | **N** shows or hides the notes (not while you edit them). **F11** turns full-screen slides on or off. The deck's own full-screen key, such as **F**, does the same, and **Esc** leaves full screen. |
| Notes window | **PageDown / PageUp** always change slide, even while editing. Most presentation clickers send these keys. |
| Notes window, not editing | **→ / Space / Enter** next, **←** previous, **Home / End**, **R** replays the animation |
| Notes window | Click the notes to edit them. **Esc** stops editing. **Ctrl+S** saves now. **Ctrl + / Ctrl -** change the font size. |
| Slides window | The deck's own keys |

Closing either window ends the presentation, after the last edits are saved. When the notes are hidden, press **Alt+F4** in the slides window.

## Deck format

The app follows the current slide of:

* decks whose slides are `.slide` elements, where the visible slide has the class `active`, `current` or `present`, or matches `#1`, `#2`, ... at the end of the address;
* reveal.js decks.

Any other HTML file also opens, and it can get notes, but the whole page counts as a single slide.

Slide titles come from each slide's first `h1`, `h2` or `h3`.

Notes are stored by slide number in an inert JSON block, which is added just before `</body>`:

```html
<script type="application/json" id="speaker-notes">
{
  "1": "Notes for slide 1",
  "2": "Notes for slide 2"
}
</script>
```

If a deck has no block yet, the app starts from any `<aside class="notes">` in the slides. The block is written on the first edit.

> [!NOTE]
> The notes are hidden from the audience but not secret. Anyone with the HTML file can read them in its source.

## Build and test

```powershell
dotnet test
```

On machines where nuget.org is unavailable, restore with `--source <your feed>` first.
