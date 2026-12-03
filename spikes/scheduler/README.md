# Scheduler spike: a week in cells, and a month of resources

**Question.** Can a scheduler lay events out as buttons inside the cells where they start, stretched by CSS over their
length, and stay fast enough with hundreds of events in a week and thousands of resources in a month? This is stage 1
of the scheduler (#201), in #828.

Putting each event inside its start cell keeps it in the grid's structure, so a screen reader meets it in the row for
its time and the column for its day, and the reading order follows time. The alternative, an overlay of absolutely
placed events above the grid, puts the events outside any cell.

## What gets built

- **A week** (`SpikeWeek`): a `role="grid"` of half-hour rows from 7:00 to 22:00 and seven day columns. Each event is a
  button in the cell where it starts. CSS custom properties place it: its offset into the cell and its length in cell
  heights, and its lane among the events it overlaps. Rows are `display: contents`, so the cells sit in one CSS grid.
- **Dragging**: a pointer drag moves the event from cell to cell with a transform, and .NET hears only the drop, which
  moves the event to the start of the cell it landed on.
- **A timeline** (`SpikeTimeline`): resources as rows and the days of a month as columns, with rows rendered by
  Blazor's `Virtualize`. Each event is a button in the day cell where it starts, stretched over the days it runs.
- **Data**: seeded, so every run measures the same events. The week has 500 events starting between 7:00 and 18:45
  on 15-minute steps, 30 minutes to 3 hours long. The month has 20,000 events of 2 to 30 hours over 1,000 resources.
- The page is `/scheduler` (`?events=`, `?view=timeline`, `?resources=`), with measurement hooks in `scheduler.js`.

## Pass criteria

1. **Rendering a week.** A week with 500 events renders in under 300 ms, from the click that shows it to the paint.
2. **Dragging.** Dragging an event across the week gives no long task over 50 ms.
3. **Scrolling a timeline.** A timeline with 1,000 resources and 20,000 events in a month scrolls without long tasks
   over 50 ms.
4. **Structure.** Every event sits inside the cell where it starts, and a drop puts it in the cell it landed on.
5. **Screen readers.** With NVDA and VoiceOver, moving through the week reads each event in its time's row and its
   day's column.

## How it is measured

- Criteria 1 to 3 run on Chromium with 4× CPU throttling, on Interactive Server with 100 ms of added round-trip
  latency (the latency proxy, 50 ms each way) and on WebAssembly. The page times itself, so Playwright's own round
  trips don't count: from the click to the paint for criterion 1, and long tasks from a `PerformanceObserver` for
  criteria 2 and 3. The drop's time to paint is recorded too.
- Criterion 4 runs on Chromium, Firefox and WebKit in both modes.
- Criterion 5 needs real screen readers and is tried by hand.
- Run the timing tests with `dotnet test --project spikes/Trailblazor.Spikes.Tests --filter-class "*SchedulerTests"
  --explicit only`. They write their numbers to `measurements.log` beside the test assembly.

## Results

**Verdict: the cell model holds for structure in every browser and for dragging on Server, nearly meets the week's
render target on Server, and misses it on WebAssembly. Scrolling a timeline on Blazor's `Virtualize` misses its target
in both modes, as the grid spike's scrolling did.** Measured on 2026-12-03 on a Windows 11 desktop with Playwright's
Chromium, 4× CPU throttling, in a Release build: four runs each, medians given. `Trailblazor` opens its internals to the
spikes only in Debug builds, so for this Release run they were opened by hand, for this run alone. Without throttling,
times are about a quarter of these.

| Criterion | Server, 100 ms round trip | WebAssembly | Met |
| --- | --- | --- | --- |
| 1. A week of 500 events renders under 300 ms | 341 ms (302 to 381), with the round trip | 717 ms (620 to 1,152) | No |
| 2. No long task over 50 ms while dragging | None; the drop paints in 129 ms | One at the drop, 133 ms; the drop paints in 142 ms | Server only |
| 3. A timeline scrolls without long tasks over 50 ms | 70 long tasks, the longest about 245 ms | 205 long tasks, the longest about 257 ms | No |
| 4. Events in their start cells, a drop in its cell | Passes in Chromium, Firefox and WebKit | Passes in all three | Yes |
| 5. NVDA and VoiceOver | Not tried yet | Not tried yet | Open |

- **DOM size.** The week is 783 nodes with 500 events. The timeline keeps about 1,566 nodes whatever its size.
- **First render of the timeline.** 0.8 s on Server and 1.8 s on WebAssembly, mostly working out lanes for 20,000
  events at once.
- **What changed between runs.** The first build rendered the week and the timeline inline. Giving each half-hour row
  and each timeline row its own component, which renders again only when its events change, cut WebAssembly's drop from
  a 320 ms long task to about 130 ms and its longest scroll task from 568 ms to about 260 ms. On Server the scroll's
  long tasks didn't move. Containing each timeline row's layout (`contain: layout style paint`) helped only a little.

## Recommendations for the scheduler

- **Keep the cell model.** Events as buttons inside their start cells pass the structure checks in every browser, and a
  drag that moves a transform until the drop keeps .NET out of the pointer's path.
- **Render by row, and re-render only changed rows.** The week's slot rows and the timeline's resource rows are
  components gated on their own events, as in this prototype.
- **Give the timeline the row-pool virtualizer.** `Virtualize` repeats the grid spike's result: each scroll step
  renders new rows through .NET and makes long tasks in both modes. The grid spike's fallback, a fixed pool of row
  elements recycled from scroll positions in JS, is the planned answer for both the grid and the timeline, so build it
  once, before the timeline view (#833), and measure again.
- **Lay out lanes per visible range.** Working out lanes for a month's events at once takes most of the timeline's
  first render; the timeline should lay out the resources in view and those near them.
- **Treat 500 events in a week as the stress case.** A typical week holds far fewer, and the WebAssembly figure is at 4×
  throttling. TbScheduler (#829) should render the week's empty cells once and never again, and measure again with this
  test.
- **Try NVDA and VoiceOver** on the week before #829 settles its markup.
