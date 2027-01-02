# Taking pdf.js updates

The viewer pins one pdf.js release. pdf.js ships about once a month, with small API changes and, now and then, a
security fix. The render goldens show how a release changes each page, an advisory check flags a release with a known
flaw, and a run tries the latest pdf.js release once a month. This page is for the library's maintainers:

- [Updating the goldens](#updating-the-goldens) after a change that alters how pages look.
- [Advisories](#advisories), and what to do when one is published.
- [Taking the update](#taking-the-update) that the monthly run proposes.

## Render goldens

`src/pdf-viewer-core/test/browser/render-goldens.spec.ts` takes a screenshot of every page of the fixtures in
`tests/PdfViewerFixtures` and compares it with that page's golden in `render-goldens.spec.ts-snapshots`, one per
browser, named `<fixture>-<page>-<browser>-linux.png`. Only the first page of `range-large` and of `thousand-pages`
has one, since their pages are alike. `encrypted-user` has none, since it needs a password, nor do `tagged-pages`, which
is only for structure tests, `details`, `long-outline` and `right-to-left`, whose pages look like `letter`'s, and
`layers`, whose colors its own specs check.

**Where they run.** In Playwright Test, and only where both `CI` and `PDF_GOLDENS` are set: the goldens come from CI's
Ubuntu 24.04 runner, and other machines draw text with other fonts and rasterizers, so a local run skips them.

| Run | Browsers |
|---|---|
| CI's `pdf-viewer-script` job, on each push to main and pull request to main | Chromium |
| CI's weekly run, and runs started by hand | All three |
| The goldens workflow and the monthly update | All three |

CI's `pdf-viewer-script` job sets `PDF_GOLDENS` in its `env`. The goldens workflow and the monthly update set it
themselves.

**What keeps them stable.** The suite runs with no retries, so the goldens can't rely on one:

- The viewport and the device scale factor are pinned, at 1000 by 1100 CSS pixels and 1, so every page fits at 100%.
- Animations are off and the caret is hidden.
- Only the page is in the screenshot, and the test moves the viewer by a fraction of a pixel when centering leaves the
  page between pixels.
- Nothing is masked, since nothing on a fixture page changes from run to run: the text layer is transparent and no
  regions are drawn. A fixture that gains something that does change, such as a date filled in when the page opens,
  masks it with `toHaveScreenshot`'s `mask` option.

**Tolerance.** The spec's `tolerance` applies to every browser:

| Setting | Value | Meaning |
|---|---|---|
| `threshold` | 0.01 | How far a pixel's color may differ from the golden's, on Playwright's scale from 0 to 1, before it counts as changed. 0.01 is about two levels out of 255 for a gray pixel. |
| `maxDiffPixels` | 0 | How many changed pixels a page may have before it fails. |

Pixels Playwright judges to be anti-aliasing never count as changed.

They're strict because in Playwright's Ubuntu 24.04 image each browser drew every page to the same bytes, run after
run, and CI's runner is expected to do the same. The threshold leaves room for rounding on another CPU, while a page
drawn 1% darker fails, since its white turns from 255 to 252.

If a browser turns out to differ between CI's machines, give it its own tolerance, with `maxDiffPixels` just above the
count its failures report. Leave the threshold alone: raising it would hide color changes on every page.

**What fails every page at once.** Most fixtures' sample text is in Helvetica, which they don't embed, so the runner's
fonts draw it. A runner image that changes its fonts, or a new Playwright release that installs other ones, changes
every golden; make them again as below and check that only the text changed.

### Updating the goldens

A change that alters how pages look, a new fixture or a changed one needs new goldens, and they have to come from CI's
runner:

1. Open a pull request to main, or run CI on the branch by hand (`gh workflow run ci.yml --ref <branch>`). That run
   fails on each changed page; the `pdf-viewer-playwright` artifact holds the Playwright report, with the golden, the
   new page and their difference for each.
2. Run the **PDF viewer goldens** workflow on that branch, from the Actions tab or with
   `gh workflow run pdf-viewer-goldens.yml --ref <branch>`. It makes every golden again in all three browsers and
   checks that they hold over three more runs. If the repeat runs fail, a page isn't stable and the run uploads no
   goldens.
3. Replace the goldens with the run's `pdf-viewer-goldens` artifact. From the repository root, with the run id from
   `gh run list --workflow pdf-viewer-goldens.yml --branch <branch> --limit 1`:

   ```shell
   goldens=src/pdf-viewer-core/test/browser/render-goldens.spec.ts-snapshots
   rm -rf "$goldens"
   gh run download <run-id> --name pdf-viewer-goldens --dir "$goldens"
   ```

4. Look through each changed golden's image diff, then commit them with the change.

## Advisories

The check for advisories is CI's weekly run, and any run started by hand: it runs
`npm audit --omit=dev --omit=optional` in `src/pdf-viewer-core`, which fails the `pdf-viewer-script` job when an
advisory is published for pdf.js, the one dependency the package ships.

pdf.js has fixed each of its advisories in a release. When that release is out, don't wait for the monthly run: start
the update run below by hand with its version.

## The monthly update

The **pdf.js update** workflow, `.github/workflows/pdfjs-update.yml`, runs on the 3rd of each month at 07:00 UTC. Start
it by hand from the Actions tab or with `gh workflow run pdfjs-update.yml`, adding `-f version=<version>` to try a
release other than the latest. It has three jobs:

1. **check** reads the pinned version from `package.json` and the latest release from npm. When they match, the run
   ends there.
2. **try** installs the new release with `npm install --save-exact`, writes its version into `scripts/build.mjs`, and
   runs these checks:
   - the build, with its notices guard;
   - the type check and Vitest;
   - Playwright Test in all three browsers, with the render goldens;
   - the viewer's .NET suites, in Chromium.

   Then it makes new goldens for the pages that changed, and publishes a `pdfjs-update` artifact with a patch of
   everything it changed, the Playwright report and the results. The run's summary has the same results, with the
   commands to apply the patch. A golden that was missing stays out of the patch, since the release on trial made it;
   make it with the goldens workflow on the pinned release first. The patch can be downloaded for 30 days; after that,
   run the workflow again with `-f version=<version>`.
3. **report** always fails, even when every check passed, so GitHub emails the owner that there is an update to take.

**Permissions.** The workflow uses only the default `GITHUB_TOKEN`, with `contents: read`. **try** runs the new
release's code, so it gets no more than that, and its checkout doesn't keep the token. The workflow never pushes,
publishes or opens a pull request: a person takes the update. The release's code still writes the summary and the
patch, so take nothing in the summary on trust, and read the patch's file list before applying it.

### Taking the update

1. Read the release notes for API changes and fixed advisories.
2. From the repository root, download the patch, with the run id from the run's URL or
   `gh run list --workflow pdfjs-update.yml --limit 1`, and see what it touches:

   ```shell
   gh run download <run-id> --name pdfjs-update --dir pdfjs-update
   git apply --stat pdfjs-update/pdfjs-update.patch
   ```

   It comes from a job that ran a release nobody has reviewed, so apply it only if it touches nothing but:
   - `package.json`, `package-lock.json` and `scripts/build.mjs` in `src/pdf-viewer-core`;
   - files under `src/Trailblazor.PdfViewer/`;
   - the render goldens in `src/pdf-viewer-core/test/browser/render-goldens.spec.ts-snapshots/`.

   ```shell
   git apply --binary pdfjs-update/pdfjs-update.patch
   ```

   Then run `npm ci` and `npm run build` in `src/pdf-viewer-core`; if the run's build passed, nothing should change
   beyond the patch.
3. If the build's notices guard failed, the release ships a file the notices don't cover. Add it to `parts` in
   `scripts/build.mjs` with its license, or leave it out of what ships. A copyleft license means the release can't ship
   as it is, which is the owner's call. If the build says the worker names a different number of Liberation Sans files,
   look at `substitutionMap` in the new `pdf.worker.mjs` and update `withoutLiberationSans` in `scripts/build.mjs`.
   If it says pdf.js bundles something whose license the notices don't have, add the license to `licenses/`, list it
   under pdf.js in `parts`, and add the name to `covered` in `checkBundled`. Check too that the copyright years in
   `licenses/LICENSE_CORE_JS` still match those in the new `legacy/build/pdf.mjs`. A run whose build failed skipped the
   checks after it, so push the fix to a branch and run the workflow there, with `-f version=<version>`.
4. Fix what the type check and the suites found. `src/engine.ts` is the only file that uses pdf.js's API.
5. Look through each changed golden in the run's Playwright report. An improvement or a harmless change stays in the
   patch. A regression holds the update back until pdf.js fixes it; report it upstream.
6. Run the viewer's .NET suites, `tests/Trailblazor.PdfViewer.Tests` and `tests/Trailblazor.PdfViewer.BrowserTests`,
   which the run checked in Chromium only.
7. If you changed anything beyond the patch, make the goldens again ([Updating the goldens](#updating-the-goldens)).
8. Add a CHANGELOG entry under "Markup and behavior" naming the new pdf.js version and any change users can see, and
   commit.

The viewer's spike (#205) estimates 2 to 8 hours a month.
