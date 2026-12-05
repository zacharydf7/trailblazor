# Spikes

Each spike answers one design question before the design is frozen. Its pass/fail criteria are written here before
any spike code exists, and its results are recorded next to them afterward. The phase 0 gate was the first three
spikes meeting their criteria, or a failed criterion being written up with the fallback design it forces. Later
spikes come before a large component and end in a recommendation.

| Spike | Question |
| --- | --- |
| [Overlays](overlays/README.md) | Can native `<dialog>`, the Popover API and anchored positioning carry every overlay without a portal or z-index stack? |
| [Dock keep-alive host](dock-keep-alive/README.md) | Can docked panels move between groups without losing component state or re-rendering? |
| [Grid virtualization](grid-virtualization/README.md) | Can a Blazor data grid scroll 100,000 rows at 60 fps? |
| [Rich text editor](rich-text-editor/README.md) | Can Trailblazor's own engine on `contenteditable` edit rich text as reliably as a mature editor engine? |
| [Charts](charts/README.md) | Can a chart be complete as static markup, with no measuring and no script needed to show it? |
| [Scheduler](scheduler/README.md) | Can events sit as buttons inside the cells where they start, and stay fast with hundreds of events in a week and thousands of resources in a month? |
| [Code editor](code-editor/README.md) | Can a native `<textarea>` over a highlighted mirror carry a code editor in Chromium, Firefox and WebKit? |

## Where spikes run

Spike code lives in `spikes/Trailblazor.Spikes`, a Blazor Web App that serves each spike page in Interactive Server
and in WebAssembly. Measurement scripts are Playwright tests in `spikes/Trailblazor.Spikes.Tests`. Spike code is
throwaway: it is not packed, and whatever survives the gate moves into `src/` with real tests.

Spike measurements run locally, not in CI, because timing on shared CI runners is too noisy to gate on. The spikes
build in Debug only, because they use internals of `Trailblazor` that only its Debug build opens to them.
The Release build is the one that gets packed.

## Measurement environment

- **Correctness criteria** run on Chromium, Firefox and WebKit through Playwright.
- **Performance criteria** run on Chromium with CPU throttling at 4× (Chrome DevTools Protocol
  `Emulation.setCPUThrottlingRate`), to stand in for a mid-range laptop. Each result records the machine, browser
  version and render mode it was measured on.
- **Server latency**, where a criterion names it, is simulated with a TCP proxy in the tests that delays everything
  in both directions. The DevTools Protocol's network emulation was the plan, but it isn't documented to cover
  WebSocket frames, which carry Blazor Server's traffic.
