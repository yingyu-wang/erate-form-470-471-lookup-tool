# E-rate Form 470 / 471 Lookup Tool

<img src="Assets/ERateLookup.png" width="96" alt="E-rate Lookup icon">

A portable C#/.NET 10 desktop tool with an Android development preview for finding published E-rate Form 470 and Form 471 applications, tracking district watchlists, and analyzing applicant and service-provider funding history. Windows uses Windows Forms; macOS and Linux use Avalonia. All platforms share the lookup, export, budget, and SQLite code.

**Source version 1.3.0 · MIT license · Windows x64/ARM64, macOS Arm64/x64, Linux x64/ARM64, and Android preview**

Release packages are unsigned by design.

## What's new in v1.3.0

| Feature | Windows / macOS / Linux desktop | CLI | Android preview |
| --- | --- | --- | --- |
| Daily watchlist change alerts | Copy a scheduled-check command | Run a digest, replay retained changes | Existing portfolio views |
| Provider intelligence (SPIN or name) | Interactive search, filters, five-year history and FRN details | Search and export with `--provider` / `--spin` | Not added in this release |
| Applicant ↔ provider drill-down | Open BEN or SPIN history from result rows | Direct lookup by identifier | Existing applicant views |
| Export and coverage | CSV/Excel filtered tables with source and coverage | Table, CSV, JSON, Excel (provider); text, CSV, JSON (watch) | Existing exports |

The [watchlist alerts and provider intelligence](#watchlist-alerts-and-provider-intelligence-in-v130) section below explains how to get started. See [release notes](RELEASE_NOTES.md), [daily alert scheduling](docs/ALERTS.md), and the [portfolio user guide](docs/PORTFOLIO_GUIDE.md).

## Download and run

Open the [latest release](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/releases/latest) and choose the package for your operating system and architecture. In these filenames, replace `<VERSION>` with the version on that release page (without the leading `v`). Verify your download against `SHA256SUMS.txt` on the release page. GitHub's automatic source ZIP contains source code; download a platform package to run the app.

| Release asset | Computer | Install first |
| --- | --- | --- |
| `ERateLookup-v<VERSION>-win-x64.zip` | Windows x64 | .NET 10 Desktop Runtime, Windows x64 |
| `ERateLookup-v<VERSION>-win-arm64.zip` | Windows on ARM | .NET 10 Desktop Runtime, Windows ARM64 |
| `ERateLookup-v<VERSION>-macos-arm64.zip` | Apple Silicon Mac | .NET 10 Runtime, macOS Arm64 |
| `ERateLookup-v<VERSION>-macos-x64.zip` | Intel Mac | .NET 10 Runtime, macOS x64 |
| `ERateLookup-v<VERSION>-linux-x64.tar.gz` | Linux x64 desktop | .NET bundled; native Linux libraries required |
| `ERateLookup-v<VERSION>-linux-arm64.tar.gz` | Linux ARM64 desktop | .NET bundled; native Linux libraries required |
| `ERateLookup-v<VERSION>-android-preview.zip` | Android APK plus installation guide and notices | Extract the APK first |

Get the matching runtime from [Microsoft's .NET 10 download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). The Windows desktop app requires the **Desktop Runtime**. macOS requires the standard **.NET Runtime**. The SDK is needed only for development and builds. Desktop runtime files are not bundled in the Windows/macOS downloads. The Android APK and all Linux archives include their runtime.

Extract the ZIP, then run `ERateLookup.exe` on Windows or `ERateLookup.app` on macOS. Keep the Mac .app bundle intact. Mac builds target macOS 14 or later and are unsigned, non-notarized previews. For a blocked app you trust, use the per-app **Open Anyway** option in macOS Privacy & Security.

## Install on Linux

Download the matching **linux-x64** or **linux-arm64** `.tar.gz` from the release,
extract it, and run `ERateLookup` from the extracted directory. Keep all files
in that directory together. No .NET installation is required. Ubuntu 24.04 is
the native build/launch-check baseline; an X11 desktop or XWayland and native
system libraries are needed. Use **Ctrl-click** for individual row selection.

See [Linux installation and build instructions](docs/LINUX_INSTALL.md) for
architecture detection, dependencies, commands, checksums, and the optional
application-menu shortcut with the app icon.

## Install on Android

1. On your phone/tablet, open [the latest release](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/releases/latest) and download `ERateLookup-v<VERSION>-android-preview.zip`. Extract it in Files/your file manager to find `ERateLookup-v<VERSION>-android-preview.apk`, the installation guide, and notices. `SHA256SUMS.txt` covers all platform packages.
2. Open the APK from Downloads/Files. If prompted, allow installation from the browser/file manager through **Settings → Apps → Special app access → Install unknown apps → Allow from this source**. The wording varies by device.
3. Return to the APK, tap **Install**, then **Open**. Wait for **Ready** in **E-rate Lookup**. You do not need .NET, Android Studio, or a computer to install the APK.
4. Turn off **Allow from this source** afterward if no longer needed. Keep Play Protect enabled. Device policies or developer-verification prompts may require additional steps; see the detailed guide.
5. Try **CENIC**, BEN **225495**, FY **2027**, **Form 470**. Select filings and use **Save selected (CSV / Excel / JSON)** to choose an export destination.

Requires **Android 8.0+** and an **ARM64** phone/tablet; x64 emulators are also included. 32-bit-only devices are unsupported. Android is a **development preview**; physical-device UI testing remains outstanding. Builds use a generated debug signing key. If a newer preview reports a signature conflict, export needed files, uninstall the previous preview, then install the new APK. Uninstalling clears the app’s local cache/settings.

See the [complete Android installation, update, troubleshooting, and USB guide](docs/ANDROID_INSTALL.md) and [Android developer guide](Android/README.md).

## Features

- Choose Form 470 or Form 471, funding year, and an exact BEN or California customer-name suggestion.
- Search California district names locally after two characters, with up to 15 suggestions. Confirm the BEN before selecting a match when districts share initials.
- View all distinct certified applications in the published dataset, one row per application.
- View C2 budget snapshot information with forecast labeling where applicable.
- Select all, unselect all, or choose individual/range selections; export only selected filings to CSV, Excel, or JSON.
- Choose Mint Glass, Midnight, or Classic themes. The app remembers your choice.
- Use bundled seed data to create the local SQLite database without an initial download.

Successful filing queries are cached for two hours by **BEN + funding year + form type**. Each successful query replaces only its own cache entry. Directory and budget snapshots refresh separately when at least 24 hours old, retaining existing records if refresh fails. USAC query failures are shown as errors rather than reported as no filings.

## Watchlist alerts and provider intelligence in v1.3.0

- **Daily change alerts:** save BENs in a named watchlist, select one funding year and choose **Copy scheduled-check command** in the desktop app. Run the CLI on the same machine as the same user, then configure your operating system's scheduler for one daily check. The digest includes newly observed filings/revisions, FRN status changes, upcoming allowable contract dates and newly confirmed California C2 balances. Text, CSV and JSON are supported; a separate delivery checkpoint does not acknowledge GUI unread changes. Interrupted output retries the original batch with stable delivery IDs, even after membership edits; `--since` replays retained changes without consuming the scheduled cursor. See [daily alerts and scheduling instructions](docs/ALERTS.md).
- **Provider (SPIN) lookup:** open the new view from **Saved BENs / Watchlists**. Search a nine-digit SPIN or a provider-name substring, choose the matching SPIN, and inspect annual requested funding, distinct BENs, service categories, contracts expiring within 12 months and FRN details. California and five funding years are the default; choose an inclusive range of up to 10 funding years, another state, or **ALL** for explicit nationwide coverage. Apply filters, export the current filtered table to CSV/Excel, or navigate between BEN competitive history and SPIN history using the row links. See [provider lookup and desktop navigation](docs/PORTFOLIO_GUIDE.md#provider-spin-lookup).
- The CLI also supports `--spin` and `--provider`; see [CLI options](docs/CLI.md). No account, background service, hosted notifications or app-sent email is introduced. The Android preview retains the existing views; new provider and scheduling UI is desktop-only for v1.3.0.

Provider history uses published applicant-reported FRN Status data, not a bid tabulation or independently confirmed award. Missing amounts stay unknown; the funded-request proxy is not an FCDL commitment. Every exported provider row includes the USAC source, coverage timestamp and interpretation.

## Competitive intelligence in v1.2.0

In **Saved BENs / Watchlists**, choose one saved BEN, enter a single ending funding year, and open **Competitive intelligence**. The tool reads five inclusive funding years from the public USAC FRN Status and FRN Line Items datasets, shows a requested-funding trend, and provides separate annual, provider/service, equipment manufacturer/model, FRN and line-detail views. Filter a view by provider, year, model or FRN, and export all filtered rows to CSV or Excel. Source links and coverage timestamps are provided. Missing amounts are unknown; applicant-reported Form 471 data is not a bid tabulation, confirmed contract award, or actual purchase price. Equipment costs are pre-discount eligible, not allocated commitments. See [source and validation details](docs/COMPETITIVE_INTELLIGENCE.md).

## Opportunity dashboard in v1.1.0

Open **Saved BENs / Watchlists**, select a list and enter one funding year.
Choose **Form 470** and **Refresh watchlist** to collect data, then open
**Opportunity dashboard**. Select a metric to review recent certifications,
RFP changes, upcoming allowable contract dates, newly funded requests or
confirmed available C2 balances. Search for a service such as `wireless` or
set a minimum confirmed balance to narrow the list.

The [dashboard guide](docs/PORTFOLIO_GUIDE.md#opportunity-dashboard) explains
the date ranges, data coverage and offline behavior.
[Preview the dashboard with sample data](docs/opportunity-dashboard.png).

## v1.0.2 saved BEN portfolios

The new **Saved BENs / Watchlists** button opens named district lists, CSV imports,
selected-BEN or whole-list refresh, offline snapshots, persistent unread changes,
filters, multi-year summaries, requested-funding comparison, source-backed dates,
selected exports, and Android sharing. The October 12 v1.0.2 rebuild also lets you
select one or more partial-name search matches and choose **Add selected BENs to
watchlist**, without requiring a filing lookup or a published 2027 Form 470.
See the [portfolio user guide](docs/PORTFOLIO_GUIDE.md).

These features were merged in [implementation PR #8](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/pull/8).
For historical builds, see [the v1.0.2 release page](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/releases/tag/v1.0.2).
The v1.0.2 release included seven packages and `SHA256SUMS.txt`.
CI passed for the merged implementation across Windows/macOS x64 and ARM64, Linux x64 and ARM64, and Android.
Hands-on desktop and physical-device testing remains outstanding.

The [implementation plan](docs/V1_0_2_PLAN.md), [technical design](docs/V1_0_2_DESIGN.md),
[source contracts](docs/V1_0_2_SOURCE_CONTRACTS.md), and
[validation checklist](docs/V1_0_2_VALIDATION.md) document scope and release gates.

## First test

Try CENIC, **BEN 225495**, **Form 470**, **FY2027**. A previous live verification returned four applications. Select two and check that CSV, Excel, and JSON contain only those selected filings. Live counts may change as USAC publishes data.

## California district search

The San Diego Unified School District RFP calls the applicant “San Diego Unified.” In the local California directory, USAC lists it as **San Diego City Unif Sch Dist** (BEN **143662**). Try any of these searches in the app.

| Search by | Example |
| --- | --- |
| Initials | `SDUSD` |
| Abbreviated name | `San Diego USD` |
| Full name | `San Diego Unified School District` |
| Reordered keywords | `Diego San Unified` |

**Check the BEN before selecting a result.** For example, `SUHSD` can match Sweetwater or Salinas. Type `Sweetwater UHSD` to narrow the list of up to 15 suggestions.

These shortcuts apply only to local California directory names. They don’t search RFP text or change numeric BEN lookups, nationwide live searches, or CLI name filters.

## Command line

`ERateLookup.Cli` checks published Form 470 and Form 471 rows from a terminal on Windows, macOS, and Linux. It calls the same read-only USAC lookup as the desktop apps. It does not create, change, certify, or submit a filing. Flags, samples, output formats, exit codes, and build steps are in the [command-line guide](docs/CLI.md). The [latest release](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/releases/latest) provides separate `ERateLookup-Cli` downloads for Windows, macOS, and Linux.

### v1.3.0 quick start

Run the CLI from its extracted folder on the same computer and user profile as the desktop watchlist. On Windows, use the corresponding `ERateLookup.Cli.exe` executable.

```sh
ERateLookup.Cli --watch --list "Favorites" --fy 2027 --format json --output alerts.json
ERateLookup.Cli --provider "AT&T" --fy 2022-2026 --state CA
ERateLookup.Cli --spin 143004812 --nationwide --service "Internal Connections" --csv --output requests.csv
```

A scheduled watch returns exit **10** when it produces a digest and **0** when there are no changes. The lookup does not send notifications itself. See [scheduler examples and recovery](docs/ALERTS.md) and [provider options](docs/CLI.md#watchlist-alerts-and-provider-lookup-in-v130).

### Existing filing queries

For downloaded packages, follow [Install and run](docs/CLI.md#install-and-run). The examples below run from a source checkout with the .NET 10 SDK.

```sh
dotnet run --project Cli/ERateLookup.Cli.csproj -- --form 470 --ben 143662 --fy 2027
dotnet run --project Cli/ERateLookup.Cli.csproj -- --form 470 --name "San Diego City" --fy 2027 --csv --output sdusd.csv
dotnet run --project Cli/ERateLookup.Cli.csproj -- --form both --ben 143662 --fy 2027 --json
dotnet run --project Cli/ERateLookup.Cli.csproj -- --form 470 --ben 143662 --fy 2027 --xlsx --output sdusd.xlsx
dotnet run --project Cli/ERateLookup.Cli.csproj -- --form 470 --ben 129370 --fy 2027 --app 270002521 --diff
```

`--diff` compares published Form 470 Original and Current rows from USAC Open Data dataset `jt8s-3q52`. Checked on 2026-11-11, application 270000266 publishes only Current rows, so that older example reports a VersionGap. Application 270002521 (BEN 129370, FY2027) still publishes both versions, and they differ in the RFP fields. The command does not store a local history of intermediate revisions, and it does not determine whether a change was substantial. The apps store later observed copies separately. `--diff` writes a table, CSV, JSON, or Excel. The Excel sheet is named `Form 470 diff` and uses the same columns as the CSV. Search by BEN, by the published applicant name, or by both. `--form both` lists Form 470 and Form 471 for that applicant and funding year. A name-only link is printed only when every row shares one published BEN. A published Form 470 does not establish a Form 471. Every table, CSV, and JSON row includes a USAC Open Data source link. The published 1.0.4 CLI already writes JSON (`--json`) and CSV (`--csv`). Version 1.0.5 keeps both. CSV rows also include `Linked`, `Form470Count`, and `Form471Count`. Version 1.0.6 adds `FrnStatus`, `CommittedAmount`, `FcdlDate`, `RevisedFcdlDate`, and `DisbursedAmount` from the public FRN Status dataset (`qdmp-ygft`) on table, CSV, and JSON rows. Application rows leave those five columns blank. `CommittedAmount` is an inference: `funding_commitment_request` when the published status is Funded. Q8, confirming that field against an FCDL, is pending. There is no EPC sign-in. `--xlsx` (alias `--excel`) requires `--output`. Without `--frn` it writes the 17 base columns. With `--frn` it also writes `FrnStatus`, `CommittedAmount`, `FcdlDate`, `RevisedFcdlDate`, and `DisbursedAmount` in the same order as CSV. `--csv`, `--json`, and `--xlsx` cannot be combined. Excel cells are text, including amounts. `--output` writes the body to a file. `--help` prints the full usage text.

Version 1.0.7 records published FRN status, reported committed amount, FCDL date, revised FCDL date, and disbursement changes on a saved BEN portfolio, and stores Form 470 revision history in the Windows, macOS, Linux, and Android apps. The difference between stored Form 470 copies is computed in the app. It is not a USAC revision log. `CommittedAmount` is `funding_commitment_request` when the published status is Funded, and blank otherwise. That reported value is not a confirmed commitment letter. Q8 is pending.

| Exit code | Meaning |
| --- | --- |
| 0 | At least one published row matched |
| 1 | Invalid arguments |
| 2 | The lookup succeeded and nothing matched |
| 3 | USAC could not be reached |
| 4 | The lookup failed for another reason |

An empty result is not proof that no filing exists. A published FY2027 Form 470 for BEN 143618 was not in USAC open data when this command was added; FY2026 for that BEN did return certified rows.

## Build from source

Install the .NET 10 SDK. Open this folder in VS Code or open `ERateLookup.sln` in Visual Studio.

```sh
dotnet test tests/ERateLookup.Tests/ERateLookup.Tests.csproj -c Release --filter Category!=Live
```

On Windows, use `Run-Windows.bat` to launch from source or `Publish-Windows.bat` to create the self-contained EXE, including the .NET runtime, under `publish/win-x64-self-contained`. For Windows on ARM, use `Publish-Windows-ARM64.bat`; its native ARM64 executable is written to `publish/win-arm64-framework`. See [Windows ARM64 instructions](docs/WINDOWS_ARM64.md).

On macOS, install Python 3 as well, then run:

```sh
bash Publish-Mac.sh osx-arm64
# Intel:
bash Publish-Mac.sh osx-x64
```

### Compile Linux packages

Install .NET SDK 10 and Python 3, then run:

```bash
bash Publish-Linux.sh linux-x64
bash Publish-Linux.sh linux-arm64
```

Self-contained archives appear under `artifacts/`. GitHub Actions builds and
launch-checks each package on its matching Ubuntu 24.04 x64/ARM64 runner.
See [Linux instructions](docs/LINUX_INSTALL.md).

### Compile the Android APK

Install **.NET SDK 10.0.401**, **JDK 21**, and the **Android SDK platform 36 / Build Tools 36.0.0** (Android Studio’s SDK Manager can install the SDK components). Run these commands from the repository root. Replace both absolute paths with your SDK/JDK locations; on Windows, use paths such as `C:/Android/Sdk` and your JDK 21 installation folder.

```sh
dotnet workload install android --version 10.0.401
dotnet build Android/ERateLookup.Android.csproj -t:InstallAndroidDependencies -p:AndroidSdkDirectory="/absolute/path/android-sdk" -p:JavaSdkDirectory="/absolute/path/jdk-21" -p:AcceptAndroidSDKLicenses=True
dotnet test tests/ERateLookup.Tests/ERateLookup.Tests.csproj -c Release --filter Category!=Live
python -m unittest discover -s scripts -p test_verify_android_apk.py -v
dotnet publish Android/ERateLookup.Android.csproj -c Release -p:AndroidSdkDirectory="/absolute/path/android-sdk" -p:JavaSdkDirectory="/absolute/path/jdk-21" -o publish/android
```

The dependency command accepts Android SDK licenses; read the terms before using it. Python 3 is required for the verifier regression tests. Install the **`*-Signed.apk`** from `publish/android/`; it bundles .NET and SQLite for ARM64/x64. The default local build uses a debug signing key. For stable updates, follow the [private release-key instructions](Android/README.md#signing-stable-updates). Keep keystores/passwords out of git.

For cloud builds, run the **Android preview APK** workflow in GitHub Actions and download its **ERateLookup-Android-preview** artifact. Tagged releases also build and attach the Android preview package ZIP.

## GitHub Actions and releases

Tag only after the latest nightly USAC check says `passed` or `passed after retry`.

The workflow builds on pushes and pull requests to `main`. Pushing a `v*` tag runs the release checks and publishes 13 archives plus `SHA256SUMS.txt`. Windows, macOS, and Linux each have x64 and ARM64 builds for both the desktop app and CLI. The Android preview ZIP contains the APK.

Tagged release runs use one repository-wide build slot, so a second release waits
until the active release run finishes. The platform jobs within one release still
run in parallel. Every publisher (tagged release, existing-CI recovery, and the
historical Linux updater) also shares a publishing lock for its target tag.
Active runs are never canceled by these locks. GitHub retains one pending run
per group; a newer request can replace an older pending request. These safeguards apply to workflow definitions containing the fix;
rerunning an older tag uses that tag's older workflow. Use the current recovery
publisher when updating an older release.

```sh
# Set NEXT_TAG to an unused v-prefixed version matching the release commit.
# Run from the reviewed release commit after the release checks pass.
git tag "${NEXT_TAG:?Set NEXT_TAG first}" && git push origin "refs/tags/$NEXT_TAG"
```

To rebuild an existing version from updated source, run **Windows build and
release** on `main`, supply `release_tag` (for example `v1.0.2`), and supply the
current lightweight tag's commit SHA as `expected_tag_sha`. Package metadata must
match that version. After all platform builds and checks succeed, the
`align-release-tag` job waits for approval in the `release-tag-move` environment
and then moves the lightweight tag onto the build commit. The publisher checks
that the tag already points at that commit, replaces the packages for that version (13 archives for v1.3.0), and
regenerates `SHA256SUMS.txt`. The release notes record both commit SHAs. Create
the environment and required reviewers before the first rebuild; see
[GITHUB_SETUP.md](GITHUB_SETUP.md). Leave `release_tag` blank to generate build
artifacts without changing a release. Nightly live USAC checks run separately
and do not publish.

The historical **Publish Linux to v1.0.1** workflow added Linux packages to v1.0.1. The v1.0.2 workflow built all seven packages from the same tag.

Keep executables, package archives, caches, and user settings out of the source repository; `.gitignore` excludes them. Compiled files belong in Releases. See the platform guides below for installation instructions.

## Project layout

| Path | Purpose |
| --- | --- |
| `Core/` | USAC queries, cache, seed data, budget display logic, and exports |
| `Cli/` | Windows, macOS, and Linux command-line lookup |
| `Cli.Tests/` | Offline CLI argument and output tests |
| `Desktop/` | Windows Forms interface |
| `MacDesktop/` | Avalonia interface shared by macOS and Linux |
| `LinuxDesktop/` | Linux entry point, icon, launch check, and shortcut helper |
| `Android/` | Native Android development preview |
| `Assets/` | PNG, ICO, and ICNS app icon |
| `tests/` | xUnit projects. Live USAC cases run only when `ERATE_LIVE_USAC=1`, including the nightly workflow |
| `scripts/package_mac.py` | Creates Mac app bundles and ZIP files |
| `Publish-Linux.sh` / `scripts/package_linux.py` | Creates self-contained Linux tar.gz archives |
| `.github/workflows/linux.yml` | Native Linux x64/ARM64 builds and window launch checks |
| `.github/workflows/linux-release.yml` | Adds Linux packages to the existing v1.0.1 release |
| `docs/LINUX_INSTALL.md` | Linux installation, dependencies, shortcuts, and compilation |
| `.github/workflows/windows.yml` | All-platform tagged release automation |
| `.github/workflows/android.yml` | Android APK build and package verification |
| `.github/workflows/cli.yml` | CLI tests and publish on Windows, macOS, and Linux |
| `docs/CLI.md` | Command-line install, flags, output formats, and exit codes |
| `docs/ANDROID_INSTALL.md` | Android installation, updates, exports, and troubleshooting |

## Current limitations

GUI launch and appearance still require hands-on Windows and Mac testing. Linux CI validates native window launch on x64 and ARM64; interactive lookup, selection, export, and browser opening still require hands-on desktop testing. Packages are unsigned. The funding-year selector currently covers 2016–2027; local name suggestions cover California. USAC data publishing delays can affect filing results. Budget figures are snapshot information, not a substitute for USAC's authoritative records. This project is independent of USAC.

See [Windows user guide](docs/USER_GUIDE.md), [command-line guide](docs/CLI.md), [Mac instructions](MACOS_README.md), [validation record](VALIDATION.md), and [release notes](RELEASE_NOTES.md).

## License

Original project code and documentation are available under the [MIT License](LICENSE). Third-party components and USAC data retain their own terms; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Contributors

See [all contributors](CONTRIBUTORS.md), including OpenAI’s coding assistant [@codex](https://github.com/codex).
