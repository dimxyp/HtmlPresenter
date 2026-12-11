// Injected into every deck by HTML Presenter. It reports the slide count, titles and current slide,
// lets the notes window move the deck and passes the app shortcuts (N, F11, Esc) to the app. Supported
// decks: .slide sections (the visible one has the class active/current/present or matches #1, #2... in
// the address) and reveal.js. Any other page counts as a single slide.
(() => {
  if (window.top !== window || window.__presenter) return;
  const post = (message) => window.chrome.webview.postMessage(message);
  const text = (element) => {
    if (!element) return '';
    const copy = element.cloneNode(true);
    copy.querySelectorAll('br').forEach((br) => br.replaceWith(' '));
    return copy.textContent.replace(/\s+/g, ' ').trim();
  };
  const reveal = () => window.Reveal && typeof window.Reveal.getSlides === 'function' && window.Reveal.isReady && window.Reveal.isReady();

  function slides() {
    if (reveal()) return window.Reveal.getSlides();
    return Array.from(document.querySelectorAll('.slide'));
  }

  function current(list) {
    if (reveal()) return Math.max(0, list.indexOf(window.Reveal.getCurrentSlide()));
    const active = list.findIndex((slide) => slide.matches('.active, .current, .present'));
    if (active >= 0) return active;
    const hash = /^#(\d+)$/.exec(location.hash);
    return hash ? Math.max(0, Math.min(list.length - 1, Number(hash[1]) - 1)) : 0;
  }

  let lastIndex = -1;
  let lastCount = -1;
  function report(force) {
    const list = slides();
    if (force || list.length !== lastCount) {
      lastCount = list.length;
      lastIndex = -1;
      post({
        type: 'deck',
        count: list.length,
        titles: list.map((slide) => text(slide.querySelector('h1, h2, h3'))),
        notes: list.map((slide) => text(slide.querySelector('aside.notes, .notes'))),
      });
    }
    const index = current(list);
    if (index !== lastIndex) {
      lastIndex = index;
      post({ type: 'slide', index });
    }
  }

  let queued = 0;
  const schedule = () => { if (!queued) queued = setTimeout(() => { queued = 0; report(false); }, 30); };

  const codes = { ArrowRight: 39, ArrowLeft: 37, PageDown: 34, PageUp: 33, Home: 36, End: 35 };
  function key(name) {
    const keyCode = codes[name] || name.toUpperCase().charCodeAt(0);
    const code = codes[name] ? name : `Key${name.toUpperCase()}`;
    for (const type of ['keydown', 'keyup']) {
      document.body.dispatchEvent(new KeyboardEvent(type, { key: name, code, keyCode, which: keyCode, bubbles: true, cancelable: true }));
    }
  }

  function go(target) {
    const list = slides();
    const index = Math.max(0, Math.min(list.length - 1, target));
    if (reveal()) {
      const position = window.Reveal.getIndices(list[index]);
      window.Reveal.slide(position.h, position.v);
    } else if (/^#\d+$/.test(location.hash)) {
      location.hash = `#${index + 1}`;
    } else {
      const steps = index - current(list);
      for (let i = 0; i < Math.abs(steps); i++) key(steps > 0 ? 'ArrowRight' : 'ArrowLeft');
    }
  }

  window.__presenter = { next: () => key('ArrowRight'), previous: () => key('ArrowLeft'), go, key };

  // App shortcuts work in the slides window too: N shows or hides the notes, F11 toggles full screen.
  addEventListener('keydown', (event) => {
    if (!event.isTrusted || event.ctrlKey || event.altKey || event.metaKey) return;
    if (event.target instanceof Element && event.target.closest('input, textarea, select, [contenteditable]')) return;
    if (event.key === 'Escape') { post({ type: 'command', name: 'exit-fullscreen' }); return; }
    const name = event.key === 'F11' ? 'toggle-fullscreen' : event.key === 'n' || event.key === 'N' ? 'toggle-notes' : null;
    if (!name) return;
    event.preventDefault();
    event.stopImmediatePropagation();
    post({ type: 'command', name });
  }, true);

  function start() {
    new MutationObserver(schedule).observe(document.documentElement, {
      subtree: true, childList: true, attributes: true, attributeFilter: ['class'],
    });
    addEventListener('hashchange', schedule);
    report(true);
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
  else start();
  addEventListener('load', () => report(true));
})();
