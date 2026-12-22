# Release preparation (Phase 5, M8)

Status as of 2026-12-22. Nothing has been signed, uploaded or published. The project stays
proprietary: no open-source licence is added.

## Decisions so far

MSIX installer, x64, self-contained, proprietary licence.

## What exists

| Item | State |
|---|---|
| Version | `1.0.0-rc.1` in `src/Island.App/Island.App.csproj` (with product and copyright); the identity manifest says `1.0.0.0` |
| Install notes | `docs/INSTALL.md`, also placed inside the zip |
| Self-contained build | `dotnet publish -p:ReleasePackage=true` bundles .NET and the Windows App Runtime: 234 MB on disk, 90 MB zipped |
| Zip and checksum | `scripts/pack-release.ps1` writes the unsigned zip and `SHA256SUMS.txt` to `artifacts/` (ignored by Git) |
| App and tray icon | `src/Island.App/app.ico`, matching logo assets in `packaging/Assets`; tray icon confirmed on screen on the development PC; not yet re-checked after quit and restart |
| CI | `.github/workflows/ci.yml` (build and tests) and `smoke.yml` (launch test) pass; Node 20 deprecation notice for the two actions |
| Changelog | `CHANGELOG.md` |

## Blockers

1. **Not tried on a Windows 11 PC without the dev identity package.** The launch test passes on
   Windows Server only.
2. **Self-contained build fails fast on the development PC** (`0xC0000602` in the bundled
   `CoreMessagingXP.dll`) while the dev identity package is registered. The same publish built
   without the `<msix>` manifest element starts, so it is package identity plus the bundled runtime.
   A future MSIX with a self-contained runtime could be affected and needs testing.
3. **No signing certificate.** MSIX must be signed by a certificate Windows trusts, and notifications
   need the package identity. Self-signed certificates only work after the user trusts them
   machine-wide, which is not acceptable for public users.
4. **The packaged manifest is not release-ready.** `packaging/AppxManifest.xml` is an identity-only
   (sparse) package: it points at an external folder, depends on the framework package and uses the
   placeholder publisher `CN=WindowsDynamicIsland`. A real MSIX needs a full-package manifest with a
   publisher that matches the certificate. None is written yet.
5. **LRCLIB: licensing and terms review unresolved.** Not approved for public distribution. See below.
6. **Open-Meteo free tier is non-commercial.** See below.
7. **Hardware and install checks not done:** see `docs/VALIDATION.md` and the checklists below.

MSIX remains the intended release format. An unsigned **zip** (no notifications) is being prepared as
a temporary pre-release only; publishing it needs separate approval.

### Launch test

`.github/workflows/smoke.yml` builds the zip on `windows-latest`, unzips it, launches it for 30 s
and uploads the report and logs (run locally: `scripts/smoke-test.ps1 -Exe <path>`). The runner is
Windows Server, not Windows 11:
- A pass does not show it starts on Windows 11.
- A fail may come from the runner itself and needs its log read before blaming the build.
- It only checks start-up and the window being shown: not notifications, media, tray, display
  scaling or anything seen on screen.

## Signing options

I could not confirm prices or eligibility. Microsoft's Artifact Signing (formerly Trusted Signing)
pricing page showed no amounts when I fetched it, and I found nothing on individual-developer
eligibility. The usual options are a code-signing certificate from a commercial authority, or Artifact
Signing. Check current prices on the vendors' own pages before deciding. Nothing has been purchased.

## Third-party services

| Service | What the app does | Terms found | Action |
|---|---|---|---|
| Open-Meteo | Weather and city search, off by default | The free API is for non-commercial use only; commercial means apps with subscriptions or ads, products or promotion; attribution (CC BY 4.0) required; free limits 10,000 per day. Paid plans exist; prices not found. | The app already credits "Weather data by Open-Meteo.com (CC BY 4.0)". If you ever charge or run ads, buy a plan or drop the widget. |
| LRCLIB | Lyrics, sent only artist, title and length | No terms of use or commercial-use statement; asks clients to identify themselves with a User-Agent (name, version, homepage or email); no attribution rule found; lyrics may be copyrighted by others; not stated what licence the data has | User-Agent now sends name, version and the project homepage. **Unresolved:** review whether showing lyrics in a public release is permitted. |
| Pinned-site icons | Fetches the site's own icon, no cookies | Each site's own terms | None expected |

Other dependencies: Windows App SDK and Microsoft.Extensions (Microsoft, redistributable; self-contained
shipping needs their notices). Segoe fonts and icons are system fonts and are not bundled.

## Checklists

**Before building a release**
- [ ] Decide version and bump `Version` and the manifest.
- [x] Replace the placeholder logo and the tray icon.
- [x] Confirm the tray icon on screen.
- [ ] Confirm the tray icon returns after quit and restart.
- [ ] Start the zip on a clean Windows 11 PC.
- [ ] Complete the LRCLIB licensing and terms review.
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
