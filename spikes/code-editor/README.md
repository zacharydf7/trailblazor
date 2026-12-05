# Spike F: a code editor on a textarea over a highlighted mirror

**Question.** Can a native `<textarea>` with transparent text, laid over an `aria-hidden` copy of its text with the
tokens colored, carry `TbCodeEditor` (#810) in Chromium, Firefox and WebKit? The textarea keeps what browsers already do
best for a text box: screen readers, input methods, undo, mobile keyboards and form posts. The risks are keeping the
copy exactly under the textarea's text, and keeping it fast on long documents. This is stage 0 of #810, in #857.

If the mirror can't be kept in sync reliably, the editor moves to `contenteditable` with Trailblazor's own model
(surface (b) in #810). If the targets fail in ways targeted fixes can't solve, the fallback is CodeMirror 6 in a side
package behind the same API, which is a new dependency and needs the owner's approval.

## What gets built

- `code-editor.js`, a throwaway surface:
  - A `<textarea>` with transparent text and a visible caret over an `aria-hidden` mirror `<div>` with the same font,
    padding, `tab-size`, `white-space` and wrapping, one element per line, and an `aria-hidden` gutter of line
    numbers. The list of styles copied is the one the mention input copies for its caret mirror.
  - A tokenizer that works a line at a time and keeps each line's end state, so an edit re-tokenizes from the changed
    line until a line's end state matches what it was. Visible lines are tokenized first, the rest when idle. Lines
    longer than 10,000 characters stay untokenized. A small grammar for JSON and one for SQL with block comments show
    state carried across lines.
  - With wrap off, the mirror and gutter draw only the visible lines plus a margin. With wrap on, the mirror is drawn
    whole.
  - Tab and Shift+Tab indent and outdent through `execCommand('insertText')`, so the browser's own undo takes them
    back, as the markdown editor's edits do. Escape, then Tab, leaves the editor.
  - The value goes to .NET in parts under Blazor Server's 32 KB message limit, as the rich text editor sends it.
- A spike component that binds the value, a page that shows its length and a checksum and can set a value from .NET,
  and measurement hooks in `code-editor.js`.
- The page is `/code-editor` (`?lines=`, `?wrap=on`, `?language=json|sql`).

## Pass criteria

1. **Typing.** Text typed at the start, middle and end of a line, and new lines, show in the mirror exactly under
   the textarea's text, with the tokens colored, and a block comment opened on one line colors the lines after it until
   it closes.
2. **Input methods.** In Chromium, a composition driven through the DevTools Protocol commits the right text, and the
   mirror follows it. Firefox and WebKit offer no way to drive a real input method from Playwright, so they get a manual
   check with the Windows Japanese input method, recorded with the results.
3. **Alignment.** The mirror's line boxes sit within 1 px of the textarea's text in all three engines:
   - at 100%, 150% and 200% zoom;
   - when the web font arrives after the first paint;
   - when a vertical scrollbar appears and when the textarea scrolls, with wrap off and on.
4. **Tab and Escape.** Tab indents the caret's line, or the selected lines, and Shift+Tab outdents them. Escape, then
   Tab, moves focus out.
5. **Undo.** Ctrl+Z takes back an indent as one step, and Ctrl+Y or Ctrl+Shift+Z redoes it, in all three engines.
6. **Forced colors.** In forced colors, the mirror is hidden and the textarea shows its own text.
7. **Speed.** From a key press to the next animation frame, in all three engines, on 4× CPU throttling in Chromium:
   - p95 under 16 ms per keystroke at 5,000 lines with wrap off;
   - p95 under 50 ms per keystroke at 20,000 lines with wrap off;
   - a 1 MB value set from .NET renders in under 500 ms.
   With wrap on, the line count at which typing goes over 16 ms at p95 is recorded: past it, the editor would refuse
   wrap.
8. **Transport.** A 1 MB value reaches .NET intact in Interactive Server with the default message limit.
9. **Size.** The surface and tokenizer are under 15 KB minified and gzipped, and each grammar 1 to 3 KB.
10. **No errors.** No test logs a script error or a server error.

## How it is measured

- Criteria 1, 3 to 6, 8 and 10 run on Chromium, Firefox and WebKit through Playwright on Interactive Server.
  Criterion 2's automated half runs on Chromium.
- Criterion 7 runs on all three engines; Chromium also runs at 4× CPU throttling (DevTools Protocol
  `Emulation.setCPUThrottlingRate`), to stand in for a mid-range laptop. The page times itself from `keydown` to the
  next animation frame, so Playwright's own round trips don't count.
- Criterion 9 is measured by minifying with `esbuild` through npx and compressing with `gzip -9`.
- Run the timing tests with `dotnet test --project spikes/Trailblazor.Spikes.Tests --filter-class "*CodeEditorTests"
  --explicit only`. They write their numbers to `measurements.log` beside the test assembly.

## Results

Run on 2026-12-05 on one Windows 11 desktop, with Playwright's Chromium, Firefox and WebKit, on Interactive Server.
Each keystroke time is the p95 of one run of 55 keystrokes, except the plain textarea's, which are the median of three
such runs (in Chromium at 4× with wrap on, it varied too much for a median, so both values are given); the 1 MB and
input method times are single measurements.

**Verdict.** The mirror works: it stays aligned in every engine and case tested, and typing, Tab, undo, forced colors
and the 1 MB transport pass. Speed fails in two separate ways:

- **Long documents with wrap off: the browser's limit.** A plain `<textarea>` holding the same text, with no mirror
  and no script, already misses the targets in Chromium at 4× and in WebKit: 40 and 29 ms at 5,000 lines, 142 and
  114 ms at 20,000. No change to the script can bring the editor under them. In Chromium at full speed, though, the
  plain textarea meets 16 ms at 5,000 lines (15 ms) and the editor doesn't (21 ms), so there the script is the cause.
- **Wrap on: the spike's limit.** A plain textarea that wraps stays under 16 ms at 1,000 lines in every engine at full
  speed, but the spike draws the whole mirror on each key, which takes 66 to 177 ms there and 539 ms in Chromium at
  4×. There the plain textarea itself took 15 or 16 ms in two runs and about 1,470 ms in two others; this spike didn't
  find why.
  Drawing only the visible lines, as wrap off does, would need each line's wrapped height, which this spike didn't
  build.

Committing input method text in Chromium also hits the browser's limit: it goes in more slowly the longer the textarea
is, 6.7 s at 20,000 lines in a plain textarea.

| # | Criterion | Result |
|---|---|---|
| 1 | Typing | Pass in all three engines, including a block comment carried over the lines after it, and an edit made before tokenizing reached the end. |
| 2 | Input methods | Chromium's composition through the DevTools Protocol passes. The manual check in Firefox and WebKit with a real input method wasn't run. |
| 3 | Alignment | Pass in all three engines: 100%, 125%, 150% and 200% CSS zoom, standing in for the browser's zoom; a device pixel ratio of 1.25; a web font that arrives after the editor has measured; a scrollbar appearing and scrolling; with wrap off and on. Every case lines up exactly, except Firefox at 125% CSS zoom, where the mirror's text is up to 1 px to the side: the left two thirds of a line line up best shifted by 1 px and the rest unshifted, and even then 56% of the text's pixels differ, as the glyphs are drawn at slightly different sub-pixel positions. Each sixth of the text, across and down, is checked separately, so drift along a line past 1 px fails the test. |
| 4 | Tab and Escape | Pass in all three engines. |
| 5 | Undo | Pass. Ctrl+Z takes an indent back as one step in all three engines. WebKit's textarea redoes only with Ctrl+Shift+Z, as on macOS, not Ctrl+Y. |
| 6 | Forced colors | Pass in all three engines. |
| 7 | Speed | Fail, see below. |
| 8 | Transport | Pass in all three engines: 1 MB and the typed text after it reach .NET intact, with the default limit. |
| 9 | Size | Pass: 2.5 KB minified and gzipped, of which the two demo grammars are 0.4 KB. Real grammars, with more token kinds, weren't measured. |
| 10 | No errors | Pass. |

**Speed.** Times in ms: per keystroke, from the key press to the next animation frame; for the 1 MB row, from the
click to the paint. "Plain" is the same keys in the editor's own textarea, with its listeners, mirror and script
gone (`Baseline_ShouldPaintEachKeystroke_...`).

| Case | Target | Chromium | Chromium 4× | Firefox | WebKit |
|---|---|---|---|---|---|
| 5,000 lines, wrap off | 16 | 21 (plain 15) | 112 (plain 40) | 15 | 55 (plain 29) |
| 20,000 lines, wrap off | 50 | 41 (plain 29) | 262 (plain 142) | 21 (plain 12) | 125 (plain 114) |
| 1,000 lines, wrap on | 16 | 89 (plain 15) | 539 (plain 16 or 1,470) | 66 (plain 4) | 177 (plain 7) |
| 5,000 lines, wrap on | 16 | 446 | 2,470 | 324 | 678 |
| 1 MB set from .NET, to paint | 500 | 205 | 1,436 | 237 | 260 |

- With wrap off, the script adds 6 to 72 ms over the plain textarea at 5,000 lines, most in Chromium at 4×. Finding
  changed lines from the caret, not by comparing every line, would win back part of that, but not enough where the
  plain textarea already misses.
- With wrap on, typing goes over 16 ms at 200 lines in Chromium (16.1 ms, 15.6 at 100), Firefox (19 ms) and WebKit
  (33 ms), and already at 50 lines in Chromium at 4× (33 ms). Firefox and WebKit weren't measured below 200 lines,
  or Chromium at 4× below 50. So wrap as built would need a ceiling of about 100 lines on a fast machine, and under 50
  on a slow one.
- Setting 1 MB from .NET misses 500 ms only in Chromium at 4× (1,436 ms). No plain baseline was measured for it.
- Text an input method commits (`Speed_ShouldCommitAnInputMethodsText_...`, timed in the page from `beforeinput` to
  the next frame): in Chromium 14 ms at 1,000 lines, 42 at 2,000, 183 at 4,000 and 5.5 s at 20,000, against 8, 35,
  177 and 6.7 s for the plain textarea. Firefox and WebKit stay under 25 ms at every size. Playwright types characters
  that no key produces through the same path, so the transport test inserts them with `execCommand('insertText')`
  instead.

**What it means for #810.** Three ways on:

- **(a) Textarea, with limits.** Ship this surface with documented ceilings and find changed lines from the caret.
  It's the smallest build and keeps the browser's own text box. The ceilings would be well under 5,000 lines with wrap
  off for WebKit and slow machines (5,000, the smallest size measured, is already over), and with wrap on about 100
  lines on a fast machine and under 50 on a slow one, unless wrapped lines get a viewport too. Committing input
  method text in Chromium slows down past a few thousand lines whatever the editor does.
- **(b) Our own `contenteditable` with a viewport.** Only the visible lines are in the document, over Trailblazor's own
  model, as the rich text editor's engine does. That is how code editors stay fast on long files. It's the largest
  build: selection, input methods, undo and screen reader support all become ours.
- **(c) CodeMirror 6** in a side package behind the same API (not #810's surface (c), the Chromium-only EditContext
  API). It's MIT licensed and already handles the viewport, selection, input methods, undo and screen reader support
  that (b) would have to build, but it's a new dependency, which needs the owner's approval.

**Decisions for the owner.**

- Which way #810 goes from here: (a), (b) or (c).
- With (a), whether ceilings that low are acceptable for a first version.
- With (c), approval of CodeMirror 6 as a new dependency, in its own side package.
