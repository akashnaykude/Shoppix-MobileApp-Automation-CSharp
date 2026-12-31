# Figma designs (read-only)

The UI/UX team keeps the Shoppix designs in Figma, one page per app area:
`https://www.figma.com/design/lBMYnTflvzJxBPfv7cNsan/Shoppix`. A UI ticket is tested against the page of its
area (e.g. a Tutorials ticket against "-Tutorials hub").

**Read only (user, 29/12/2026):** view, read and export only. Never edit, move, comment, request edit access or change
anything in Figma.

## Pages (areas)

Components, Ready for dev - shoppix, then "Individual flows": -Other screens, -Login flow, -Notifications, -Settings,
-Nulink & Online nav bar, -Demographics, -Weekly challenge, -Passive flow, -Receipt list, -Rewards flow, -Survey UI,
-Help centre (WIP), -Home UI (WIP), -Newsletter hub, -Tutorials hub; then Prototype, Backup designs, Logo PPT,
Future reference designs. `python Tools\Figma\figma_read.py pages` lists them with ids.

## Tool: `Tools\Figma\figma_read.py`

Figma REST API, GET only, with a personal access token that has only `file_content:read` + `file_metadata:read`
(it cannot change anything). `.env`: `FIGMA_TOKEN`, `FIGMA_FILE_KEY=lBMYnTflvzJxBPfv7cNsan` (gitignored, never
print the token). `--page` takes any part of a page name (`--page tutorial`), `--node` a node id or a Figma URL.

| Need | Command |
|---|---|
| Pages | `python Tools\Figma\figma_read.py pages` |
| Screens of an area | `python Tools\Figma\figma_read.py screens --page tutorial` |
| All screens as PNG + texts + `index.md` | `python Tools\Figma\figma_read.py export --page tutorial [--screen camera]` -> `artifacts\figma\<page>\` |
| Texts of one screen | `python Tools\Figma\figma_read.py texts --node 7652:49` |
| Design vs app texts | `python Tools\Figma\figma_read.py compare --node <screen id> --xml <page source .xml>` |
| PNG of any node | `python Tools\Figma\figma_read.py png --node <id>[,<id>]` |
| Layers by name | `python Tools\Figma\figma_read.py find --page <p> --name <regex>` |
| Raw details (colours, fonts) | `python Tools\Figma\figma_read.py json --node <id>` |

UI test of a ticket: `export` the area's page, open `index.md` (every screen image with its texts), take the app's
page source of the same screen and run `compare`; check the visual part (icons, colours, layout) against the PNG.

### API limit (view-only seat) and the snapshot

Our Figma seat is view-only: the file-read endpoints (`GET /files`, `/nodes`) allow only a few calls (seen 29/12/2026:
429 with `Retry-After` of ~4.6 days, `x-figma-rate-limit-type: low`). `/images` (PNG render) and `/meta` still answer.
So the tool keeps every page it read in a snapshot (`artifacts\figma\_cache`, shared by all chats on this machine) and
reuses it; `/meta` tells when the design changed after the snapshot (the tool then prints a hint). `--refresh` reads
again (spend it only when the design changed for the area under test). When the limit is hit and the page is not in the
snapshot, the tool says until when; use the browser method meanwhile. A higher limit needs a Dev / Full Figma seat
(ask the admin).

Snapshot on 29/12/2026: "-Other screens". Read a whole area page once (`screens --page <area>`), then everything else
about it comes from the snapshot.

### Browser method (no API limit)

The user logs in to Figma in the VS Code browser (the account uses "Continue with Google"; password login is refused).
Then: open the page, click a layer in the Layers panel (the URL then shows its node-id), `Shift+2` zooms to it,
`Ctrl+Shift+C` = Copy as PNG (allowed for a viewer), save the clipboard image with PowerShell
`[System.Windows.Forms.Clipboard]::GetImage()`. Animated icons (Figma Motion): select the layer > Export > Animated >
Lottie > Export (a download to `Downloads`; it changes nothing in the file).

### Token

Made 29/12/2026 in Figma > Settings > Security > Personal access tokens: name "Shoppix automation read-only",
90 days (expires 29/03/2027), scopes only `file_content:read` + `file_metadata:read`. A new one is made the same way
and written to `.env` straight from the clipboard (never shown in chat).
