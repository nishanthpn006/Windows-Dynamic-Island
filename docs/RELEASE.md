# Release preparation (Phase 5, M8)

Status as of 2026-12-22. Nothing has been signed, uploaded or published. The project stays
proprietary: no open-source licence is added.

## Decisions so far

MSIX installer, x64, self-contained, proprietary licence.

## What exists

| Item | State |
|---|---|
| Version | `1.0.0-rc.1` in `src/Island.App/Island.App.csproj` (with product and copyright); the identity manifest says `1.0.0.0` |
| Self-contained build | `dotnet publish -p:ReleasePackage=true` bundles .NET and the Windows App Runtime: 234 MB on disk, 90 MB zipped |
| Zip and checksum | `scripts/pack-release.ps1` writes the zip and `SHA256SUMS.txt` to `artifacts/` (ignored by Git); run once, SHA-256 `de01d9ec...01b3` |
| Logo assets | `packaging/Assets/Logo.png` (150x150) and `Square44x44Logo.png` are **placeholders** I drew; replace with real branding |
| CI | `.github/workflows/ci.yml` builds and tests on Windows. Passed on `main` (`57770a1`): 0 warnings, 395 tests; Node 20 deprecation notice for the two actions |
| Changelog | `CHANGELOG.md` |

## Blockers

1. **The self-contained build crashed at startup on this PC.** `Island.App.exe` from the publish folder
   exited within seconds with exception `0xC0000602` in `CoreMessagingXP.dll`. The crash report names the
   package `WindowsDynamicIsland_1.0.0.0`, so the identity package registered here for development was
   applied to it. The most likely cause is a bundled Windows App Runtime clashing with the sparse
   package's framework dependency, but this is **not confirmed**. It has not been tried on a machine
   without the dev identity package. Needed: a test on a clean Windows 11 PC or VM.
   Reproduced on 2026-12-22 with `scripts/smoke-test.ps1` on a build of `be43489`: same code
   (`0xC0000602`, a fail-fast) and module, and no `island.log`, so it dies before the app's first
   log line. The normal framework-dependent Release build passes the same test with the package
   registered, so identity alone does not crash the app.

### Launch test

`.github/workflows/smoke.yml` builds the zip on `windows-latest`, unzips it, launches it for 30 s
and uploads the report and logs (run locally: `scripts/smoke-test.ps1 -Exe <path>`). **Not yet run
on GitHub.** The runner is Windows Server, not Windows 11, so read it with these limits:
- A pass shows the zip starts without the dev package. It does not show it starts on Windows 11,
  whose system components and installed runtimes differ.
- A fail may come from the runner itself (no real desktop session or GPU) and needs its log read
  before blaming the build.
- It only checks start-up and the window being shown: not notifications, media, tray, display
  scaling or anything seen on screen.
2. **No signing certificate.** MSIX must be signed by a certificate Windows trusts, and notifications
   need the package identity. Self-signed certificates only work after the user trusts them
   machine-wide, which is not acceptable for public users.
3. **The packaged manifest is not release-ready.** `packaging/AppxManifest.xml` is an identity-only
   (sparse) package: it points at an external folder, depends on the framework package and uses the
   placeholder publisher `CN=WindowsDynamicIsland`. A real MSIX needs a full-package manifest holding
   the files, with a publisher that matches the signing certificate. I did not write one: it cannot be
   verified without a certificate and a clean machine.
4. **Tray icon is Windows' generic application icon** (`IDI_APPLICATION`). Real branding is needed.
5. **Open-Meteo free tier is non-commercial.** See below.

If signing or blocker 1 cannot be resolved, the fallback is a **zip** build without notifications
(the island works without package identity). That would be a change of distribution strategy, so it
needs your approval.

## Signing options

I could not confirm prices or eligibility. Microsoft's Artifact Signing (formerly Trusted Signing)
pricing page showed no amounts when I fetched it, and I found nothing on individual-developer
eligibility. The usual options are a code-signing certificate from a commercial authority, or Artifact
Signing. Check current prices on the vendors' own pages before deciding. Nothing has been purchased.

## Third-party services

| Service | What the app does | Terms found | Action |
|---|---|---|---|
| Open-Meteo | Weather and city search, off by default | The free API is for non-commercial use only; commercial means apps with subscriptions or ads, products or promotion; attribution (CC BY 4.0) required; free limits 10,000 per day. Paid plans exist; prices not found. | The app already credits "Weather data by Open-Meteo.com (CC BY 4.0)". If you ever charge or run ads, buy a plan or drop the widget. |
| LRCLIB | Lyrics, sent only artist, title and length | No terms of use or commercial-use statement; asks clients to identify themselves with a User-Agent (name, version, homepage or email); no attribution rule found; lyrics may be copyrighted by others; not stated what licence the data has | User-Agent now sends name, version and the project homepage (not yet committed). Decide whether showing lyrics is acceptable for a public release. |
| Pinned-site icons | Fetches the site's own icon, no cookies | Each site's own terms | None expected |

Other dependencies: Windows App SDK and Microsoft.Extensions (Microsoft, redistributable; self-contained
shipping needs their notices). Segoe fonts and icons are system fonts and are not bundled. The logo is a
placeholder.

## Checklists

**Before building a release**
- [ ] Decide version and bump `Version` and the manifest.
- [ ] Replace the placeholder logo and the tray icon.
- [ ] Resolve the self-contained startup crash on a clean machine.
- [ ] Obtain a signing certificate and set the manifest publisher to match.
- [ ] Complete the hardware checklist in `docs/VALIDATION.md`.

**Install, upgrade, uninstall (clean Windows 11 PC or VM; none run yet)**
- [ ] Fresh install: app starts, island opens, no taskbar or Start change.
- [ ] Notifications arrive after install without manual steps.
- [ ] Start with Windows on and off.
- [ ] Upgrade over a previous version: settings, clipboard and shelf data kept.
- [ ] Uninstall: files, startup entry and package removed; the user's data folder handled as promised.
- [ ] No leftover certificate in the machine's trusted stores.

**Release (nothing done)**
- [ ] Final notes in `CHANGELOG.md`, README install and uninstall text, screenshots.
- [ ] Zip and `SHA256SUMS.txt` from `scripts/pack-release.ps1`.
- [ ] Signed MSIX built and verified.
- [ ] Draft GitHub Release reviewed by you before anything is published.
- [ ] Update path: App Installer for MSIX, or manual download for the zip.
