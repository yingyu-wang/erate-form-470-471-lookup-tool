# E-rate Form 470 / 471 Lookup Tool — release notes

## v1.3.0 — Daily change alerts and SPIN reverse lookup

- **Daily watchlist alerts:** schedule the headless CLI using a saved watchlist and funding year. Report newly certified Form 470s, revisions, new Form 471s, FRN status changes, allowable contract dates within the chosen window, and newly confirmed California C2 balances. Output text, JSON or CSV; the CLI uses documented distinct exit codes and does not publish incomplete refreshes.
- Scheduled delivery has independent per-list and per-year checkpoints. Pending digests survive interruptions and subsequent watchlist edits, re-using stable delivery IDs for deduplication. Explicit replay preserves the scheduled cursor. Desktop unread changes are not acknowledged by scheduled checks. The desktop **Copy scheduled-check command** button copies a shell command; it does not install a scheduler or send email.
- **Provider-first intelligence:** exact SPIN or provider-name search with disambiguation, scoped applicant state/funding years, and service/status filters. View by BEN, year and service, contracts ending within 12 months, and individual FRNs. Filtered history is paged and prepared in the background; CSV/Excel exports include all filtered records. Navigate to/from BEN competitive history. CLI provider lookup supports table, CSV, JSON and Excel.
- USAC Form 471 FRN Status data is applicant-reported, not a bid tabulation, verified contract award or confirmed contract price. Unknown amounts stay blank. Provider line-item equipment detail is deferred; BEN competitive intelligence still includes it.
- Windows, macOS and Linux have the new desktop interface. Android remains a development preview with its existing GUI and an updated package version code (130); no new Android background work or provider UI is included.
- Desktop and CLI packages are unsigned; macOS packages are not notarized. Android preview uses a generated debug signing key. Verify SHA-256 checksums and review the platform and manual-validation gates in the release checklist. A successful build does not establish physical-device testing.

See [daily alerts](docs/ALERTS.md), [CLI usage](docs/CLI.md), [portfolio guide](docs/PORTFOLIO_GUIDE.md), and [release checklist](docs/RELEASE_CHECKLIST.md).

## v1.2.0 — Competitive intelligence

- Select one saved BEN and ending funding year for five years of published Current FRN/line-item history.
- Compare annual requested funding, providers by SPIN/service, equipment by manufacturer/model and FRN status, and inspect individual FRNs/line items. Filter and export the active view with source and caveats.
- Unknown amounts remain blank; the funded-request proxy is not a verified commitment, and line-item costs are not added to FRN totals. USAC data does not identify competing bids or prove awards.
- Windows, macOS/Linux and Android preview use the same analytics and export logic. Platform CI and manual device validation are required before tagging this version.

## v1.1.0 — E-rate opportunity dashboard

- Open **Saved BENs / Watchlists**, select a list and enter one funding year. Choose **Form 470** and **Refresh watchlist** to collect fresh data, then open **Opportunity dashboard**. You can also review saved data offline.
- Review certified Form 470s, certifications from the last seven days, unread RFP changes, allowable contract dates in the next 30 days and newly funded requests. Check the RFP for the actual bid deadline.
- Filter applications by service, applicant, BEN, manufacturer or minimum confirmed Category Two balance. The California C2 total counts each BEN once and excludes forecasts, preliminary amounts and unknown balances.
- Check observation times and coverage, then open the USAC source for individual records. Viewing the dashboard preserves unread changes and watchlist selections.

The dashboard is available on Windows, macOS, Linux and the Android preview. Desktop packages are unsigned and the macOS app is not notarized. Android preview version code 119 uses a generated debug signing key. Export saved data before uninstalling a previous preview if the signatures differ.

## v1.0.9 — Smarter California district search

- Find districts by initials, common abbreviations or reordered keywords in the local directory. Try SDUSD, San Diego USD or Diego San Unified for BEN 143662.
- Check the official name and BEN before selecting a district. Shared initials can return multiple matches. Narrow SUHSD to Sweetwater UHSD, for example. Search ranks matches before showing up to 15 results.
- Search records with missing city or state information and use HSD for high school district. Nationwide searches and CLI filters are unchanged.

Windows, macOS and Linux packages are unsigned. The macOS app is not notarized. The Android preview uses a generated debug signing key. Export saved data before uninstalling a previous preview if the signatures differ.

## v1.0.8 — Category Two budget labels and live check reporting

- Keep the published USAC Category Two budget status separate from Form 470 search results in the Windows, macOS, Linux, and Android apps. A Preliminary budget is no longer labeled Forecast when no certified Form 470 is found. A missing Form 470 result does not establish the budget status; local name autocomplete is unchanged.
- Run offline regression checks before the nightly live USAC checks. If the feed is healthy but provides no comparable Original/Current Form 470 pair with a change beyond the modification timestamp, report incomplete live coverage rather than a failed lookup or a full pass. This outcome still does not meet the tagging gate.
- Repair the Android preview build workflow by installing .NET 10 into an isolated runner directory, avoiding conflicts with the runner's preinstalled .NET 11 workload manifests.
- Clarify how to find published packages and choose the appropriate desktop, Android, or CLI download.

Windows, macOS, and Linux packages are unsigned; macOS packages are not notarized. The Android preview APK uses a generated debug signing key, not a publisher release key, and is distributed inside the Android ZIP.

See [PR #32](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/pull/32). The CLI's reported FRN commitment amount remains an inference, not a verified funding commitment letter.

## v1.0.7 — October 27, 2026: Excel FRN columns, portfolio FRN tracking, and Form 470 revision history

### Form 470 diff and revision history in the apps

`--diff` output is unchanged.

- Windows, macOS, Linux, and Android can show what changed between locally observed copies of a Form 470. Linux uses the macOS window. The comparison reuses `Form470Diff` (the same field and service matching as `--diff`, including services, dates, status, and the RFP document list). It does not duplicate that logic and it does not call a different USAC dataset.
- A live Form 470 lookup, and a watchlist refresh that includes Form 470, stores the published Original and Current rows from dataset `jt8s-3q52`. The portfolio database upgrades to schema version 4 in the existing transactional migration. `form470_revisions` keeps each distinct observation. A newer unknown schema is still refused. Existing watchlists, filing snapshots, and FRN snapshots stay in place.
- The first stored copy is a baseline. The observation sequence is allocated before the network read. A later live copy writes portfolio `change_events` when a published field, service, date, status, or RFP document list differs. Added, removed, and changed rows use the same change kinds as `--diff`. An application omitted from a later non-empty result is one unread change. That label does not establish withdrawal or denial. An empty, failed, cached, or incomplete response is not stored and does not create that entry. Unchanged rows, including reordered services and omitted checkboxes that mean false, do not raise a change; the stored sequence still advances so an older request cannot replace them. A missing value stays blank. A sequence invalidated by **Clear saved history** cannot restore deleted revisions. An older request cannot replace a newer observation.
- **[Derived] The difference between observations is computed in the app.** It is not a USAC revision log. Open Data still publishes Original and Current, not every edit between them. The text says so. The latest stored copy also shows the published Original versus Current comparison, with the existing `--diff` disclaimer. Nothing derived is labeled as a USAC fact.
- **Form 470 revisions** is available on the lookup screen and on a saved Form 470 row. History is oldest first and survives a restart. **Changes only**, **Change history**, and **Mark changes read** include an unread revision. The shared 17-column export and the command-line diff columns are unchanged. Portfolio files stay the base columns plus `LookupOutcome`, `Change`, `SourceAndNotes`, and `AllowableContractDate`. **Clear saved history** deletes Form 470 revisions with filing and FRN snapshots. Watchlists are kept. A failed or canceled revision refresh keeps the previous revisions.

### FRN status in saved BEN portfolios

**Q8 is still pending.** Reported committed amount is not a funding commitment decision letter.

- A watchlist refresh stores an FRN snapshot for each tracked BEN and funding year. The snapshot uses the public FRN Status dataset (`qdmp-ygft`) and the same Core mapping as `--frn`: `FrnStatus`, `CommittedAmount`, `FcdlDate`, `RevisedFcdlDate`, and `DisbursedAmount`. Windows, macOS, and Linux share the portfolio window. Android uses the same portfolio session. There is no EPC sign-in.
- The local database upgrades to schema version 3 in the existing transactional migration. `frn_snapshots` is keyed by the Form 471 query and the funding request number. Columns are the published status, the reported committed amount, the FCDL date, the revised FCDL date, the disbursed amount, and the observation sequence. An empty result is still a baseline. A newer unknown schema is still refused.
- The first complete live snapshot is a baseline. A later refresh writes portfolio change events when the published FRN status, the reported committed amount, the FCDL date, the revised FCDL date, or the disbursed amount differs. A funding request that is new, or no longer returned, is flagged the same way filings are. Unchanged rows do not raise a change. A missing amount or date stays blank and is not compared as zero. A cached response does not advance the baseline.
- **[Inference] The reported committed amount is not a commitment decision.** It is the export `CommittedAmount` value: `funding_commitment_request` when the published status is Funded, and blank otherwise. **Q8 is pending for Ying:** this has not been confirmed against an FCDL, including when a revised FCDL date is present. Portfolio change text calls it "Reported committed amount". The portfolio does not derive a commitment decision from it. The export column name and meaning are unchanged.
- The shared 17-column export and app lookup files are unchanged. Portfolio files stay the base columns plus `LookupOutcome`, `Change`, `SourceAndNotes`, and `AllowableContractDate`. They do not add the five FRN columns. An FRN that does not match a displayed Form 471 application is an extra row with outcome `FrnReported`. **Clear saved history** deletes FRN snapshots with filing snapshots. Watchlists are kept. A failed or canceled FRN refresh does not erase the previous FRN snapshot or the filing result.

### FRN columns and Form 470 diff in Excel

The v1.0.6 notes below deferred two Excel items. This release completes them. Q8 is still pending: `CommittedAmount` is still `funding_commitment_request` only when the published FRN status is Funded. That inference is not a confirmed commitment letter.

- `--xlsx` (alias `--excel`) includes `FrnStatus`, `CommittedAmount`, `FcdlDate`, `RevisedFcdlDate`, and `DisbursedAmount` when `--frn` is used, in the same order and with the same headers as the command-line table, CSV, and JSON. Without `--frn`, Excel stays the 17 shared base columns. App and portfolio files still do not write those five columns. The shared base names and order are unchanged.
- `--diff` writes Excel with `--xlsx` or `--excel`. The workbook is one sheet named `Form 470 diff`. Its columns match the diff table and CSV: `ApplicationNumber`, `BEN`, `Name`, `Change`, `Scope`, `ServiceRequestId`, `Field`, `Original`, `Current`, `Source`. JSON-only fields (`diff`, `applicationCount`, `count`, `fetchedAt`) stay in JSON and are not extra sheets. The header row is frozen and an autofilter covers the written rows. An empty difference list still writes the header row.
- Workbook cells stay inline text, including amounts. A value that CSV prefixes with `'` is stored as the original text. A character XML 1.0 forbids is replaced with U+FFFD. The sheet has no formula elements.
- An Excel write goes to a temporary file in the same directory and replaces the destination only after the workbook is complete. A failed or canceled write leaves an existing file in place. Sheet names that start or end with an apostrophe, contain `: \ / ? * [ ]`, exceed 31 characters, or contain a character XML 1.0 forbids are refused before that file is replaced.

## v1.0.6 — October 20, 2026: shared export schema, Form 470 diff, and FRN commitment columns

Release files are unsigned by design. No signing step, certificate, or signed package is added.

### Paging guards from the PR 18 review

- Form 471 paging orders by `application_number`, `form_version`, `last_modified_timestamp`, and Socrata `:id`, so rows that share the other sort values cannot be skipped or repeated at a page boundary.
- Offset paging reads the dataset view's `rowsUpdatedAt` before the first page and after the last. If it changes, the lookup fails instead of returning a mix of pages. Pages from that attempt are dropped from the local cache.
- A name search with more than 50,000 published rows fails before paging and reports how many rows matched. The message tells the user to narrow the name or pass `--ben`.
- `CliOptions` and `CliRow` are internal to the command-line program. The test project is the only other assembly that can see them.
- The nightly USAC script checks that the quoted Form 470 source link for application 270000594 still returns rows.
- The Form 470 `--diff` version-row query uses the same `count(*)` pre-check, 50,000-row cap, and `rowsUpdatedAt` check. A complete result of exactly 50,000 rows is returned. A larger count fails before paging. The diff comparison, columns, and messages are unchanged.

### Shared export schema and CLI Excel

- Core has one export schema (`ExportSchema`) and a shared JSON writer (`DataExporter.WriteJson`). The command-line table, CSV, and JSON are built from that schema. Command-line JSON keeps the `CliRow` shape.
- The shared base stays 17 columns. The command line uses `ExportSchema.CliColumns`, which appends `FrnStatus`, `CommittedAmount`, `FcdlDate`, `RevisedFcdlDate`, and `DisbursedAmount` after those 17. Those five names stay out of the shared base list. Form 470 and Form 471 application rows leave them blank. App and portfolio files do not write the five FRN columns. Category 2 budget columns stay out of the shared base schema. They remain an optional group and are not written by the app files in this version.
- `--xlsx` (alias `--excel`) writes the 17 base columns only in 1.0.6. It does not include those five FRN columns in 1.0.6, and `--diff` supports the table, CSV, and JSON only in 1.0.6. Both limits are lifted in v1.0.7 above: Excel with `--frn` includes the five columns, and `--diff` can write Excel. The flag requires `--output`. `--csv`, `--json`, and `--xlsx` cannot be combined. Workbook cells are inline text, including amounts. A value that CSV prefixes with `'` is stored in the workbook as the original text. The sheet has no formula elements.
- Windows, macOS, Linux, and Android lookup screens export CSV, Excel, and JSON. CSV and Excel use the shared base columns, including `Source`, `Linked`, `Form470Count`, and `Form471Count`.
- App lookup and portfolio files rename these headers so the columns match: `Customer` is now `Name`, `FormType` is now `Form`, and `FilingStatus` is now `Status`. Portfolio `RequestedFundingUSD` is now `RequestedAmount`, and `PreDiscountEligibleUSD` is now `PreDiscountAmount`. A spreadsheet keyed on the old header names will not find those columns.
- App lookup files no longer include `ExportedUTC`, `LookupFetchedUTC`, `DirectoryUpdatedUTC`, `LookupResult`, or the Category 2 budget columns. The on-screen budget text is unchanged. A completed lookup with no filings still exports one row; that row has a blank application number, a blank source, and no `LookupResult` sentence.
- `Linked` is `false` in an app file. `Form470Count` and `Form471Count` are blank. The apps do not add a both-forms lookup.
- App JSON uses the command-line envelope and camelCase row fields through `source` (`form`, `applicationNumber`, `fundingRequestNumber`, `status`, `certifiedDate`, `nickname`, `ben`, `name`, `services`, `pdf`, `requestedAmount`, `preDiscountAmount`, `source`). It does not write `frnStatus`, `committedAmount`, `fcdlDate`, `revisedFcdlDate`, or `disbursedAmount`. Rows are not keyed by the CSV header names. `applicantName` in an app lookup file is the customer text on the screen, or JSON `null` when that box is empty. The command-line `applicantName` is still the `--name` argument.
- A portfolio file is the base columns plus trailing `LookupOutcome`, `Change`, `SourceAndNotes`, and `AllowableContractDate`. Portfolio JSON adds `lookupOutcome`, `change`, `sourceAndNotes`, and `allowableContractDate` on each row. A missing requested or pre-discount amount is blank in that file, matching the base columns. A blank amount is not a zero. The envelope `form`, `ben`, and `fundingYear` are set when every selected row shares that value, and JSON `null` when the selection mixes them. `fetchedAt` is the earliest stored observation time, or the time the file is written when no observation time is stored.
- The Windows and Avalonia save dialogs list JSON. Android lookup lists JSON next to Excel and CSV. Android portfolio has an **Export selected JSON** button. JSON files are UTF-8 without a BOM. CSV files stay UTF-8 with a BOM.

### Form 470 Original vs Current diff

- `ERateLookup.Cli --diff` compares published Original and Current rows for a Form 470 from USAC Open Data dataset `jt8s-3q52`. The comparison is field by field and service request by service request. Service lines match on `service_request_id`.
- An ordinary lookup still collapses to the Current version when USAC published one. The diff query does not require `fcc_form_470_status='Certified'`.
- The diff does not determine whether a change was substantial. It does not store a local history of intermediate revisions. Its table, CSV, and JSON use the diff columns, not the lookup export schema. In 1.0.6 it does not write Excel. v1.0.7 above writes that same column list to one Excel sheet.

### Committed and disbursed amounts from Open Data

- `--frn` reads committed, FCDL, and disbursed fields from the public USAC Open Data FRN Status dataset `qdmp-ygft`. The command does not sign in to EPC and does not scrape EPC.
- The command-line table, CSV, and JSON include `FrnStatus`, `CommittedAmount`, `FcdlDate`, `RevisedFcdlDate`, and `DisbursedAmount`. Form 470 and Form 471 application rows leave those columns blank. Excel does not include them in 1.0.6. v1.0.7 above adds them to Excel when `--frn` is used. Windows, macOS, Linux, and Android lookup and portfolio files do not write those five columns.
- `FrnStatus` is the published `form_471_frn_status_name`. `FcdlDate` is `fcdl_letter_date`. `RevisedFcdlDate` is `revised_fcdl_date`. `DisbursedAmount` is `total_authorized_disbursement`. A missing disbursement stays blank.
- **[Inference]** `CommittedAmount` is `funding_commitment_request` when the status is Funded, and blank otherwise. **Q8 is pending for Ying:** this has not been confirmed against an FCDL, including when a revised FCDL date is present.
- `RequestedAmount` on an FRN row remains the published `funding_commitment_request` for every status. That is the existing column, not the committed-amount rule.
- The FRN query still keeps `form_version='Current'`.
- Checked 2026-10-19. Current FRN `2099010373` (Webster Groves School District, BEN 136910, FY 2020) was `Funded`, with `funding_commitment_request` `14908.32`, `fcdl_letter_date` `2020-05-09T00:00:00.000`, `revised_fcdl_date` `2026-07-14T00:00:00.000`, and `total_authorized_disbursement` `14908.32`. URL: https://opendata.usac.org/resource/qdmp-ygft.json?funding_request_number=2099010373&$select=funding_request_number,application_number,ben,funding_year,organization_name,form_471_frn_status_name,funding_commitment_request,fcdl_letter_date,revised_fcdl_date,total_authorized_disbursement,form_version,pending_reason
- Field text is from https://opendata.usac.org/api/views/qdmp-ygft.json read the same day.

## v1.0.5 — draft, October 19, 2026: applicant search and linked forms

Draft for review. Do not tag this version until the latest nightly USAC check says `passed` or `passed after retry`. Release files are unsigned by design.

- Search published Form 470 and Form 471 rows by applicant name, by BEN, or by both. The name match uses the published USAC applicant name.
- Every command-line row includes its USAC Open Data source link in the table, CSV, and JSON. The source link is not shortened.
- The published 1.0.4 CLI already writes JSON (`--json`) and CSV (`--csv`). Version 1.0.5 keeps both. CSV rows include `Source`, `Linked`, `Form470Count`, and `Form471Count`. Counts are filled for `--form both` and left blank when that form was not queried.
- `--form both` reads Form 470 and Form 471 for the same applicant and funding year. Each row keeps its own form and source link. A published Form 470 does not establish a Form 471.
- An empty result says that it is not proof that no filing exists. If USAC cannot be reached while linking the two forms, the command does not present a partial link.
- The lookup stays read-only. It does not create, change, certify, or submit a filing.
- A name-only `--form both` result is printed only when every row shares one published BEN. An FRN row with no funding-request number keeps its source link on the FRN dataset.
- The source-link fix landed in [PR #19](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/pull/19). An FRN row with a blank funding-request number keeps its link on the FRN dataset (`qdmp-ygft`). The quoted column filter was checked against live USAC Open Data and left unchanged.
- Version 1.0.5 metadata; Android version code 114. All seven desktop package variants and the command-line packages remain supported build targets.
- Release files are unsigned by design. Windows, macOS, and Linux packages are not signed or notarized. The Android preview still uses a generated debug signing key.

Not in this version, and left for follow-on work after 1.0.5 merges:

- A Category 2 budget helper that multiplies a per-student figure by enrollment, labeled as computed and not USAC data.
- Authentication or token handling for EPC.
- Diffing Form 470 versions over time.
- Pulling actual committed amounts.

## v1.0.3 — October 14, 2026: hardened lookups, tests, and release workflows

Prepared from [PR #12](https://github.com/yingyu-wang/erate-form-470-471-lookup-tool/pull/12). Release files are unsigned by design.

- Shared offline checks and the Windows watchlist checks are xUnit projects. Offline runs use `dotnet test --filter Category!=Live`. A nightly workflow can run the live USAC cases and records `passed`, `passed after retry`, or `skipped due to USAC unreachable`.
- The current funding year follows the date: July through December are year N, and January through June are year N−1. New-cycle Form 470 queries no longer assume 2026 and 2027.
- Windows, macOS, Linux, and Android share one lookup view for search validation, lookup, new-cycle notes, budget text, the Form 471 window banner, and export rows.
- Every Form 471 lookup, including a cache hit, requires `epc_organization_id` to match the requested BEN. A mismatch is an error, not an empty result.
- Certified and modified dates are parsed before sorting. A parsed value displays as `yyyy-MM-dd`; an unparseable value is kept as published.
- Workflow actions are pinned to commit SHAs. `contents: write` is limited to jobs that publish or move a tag. Rebuilding an existing release moves the lightweight tag only in the `release-tag-move` environment.
- The Windows program file is `ERateLookup.exe`. User data stays in `%LOCALAPPDATA%\ERate470LookupDotNet`.
- Closing the Windows window releases the query-cache file. Expired cache rows are pruned, and operational UI errors are logged.
- Version 1.0.3 metadata; Android version code 113. All seven package variants remain supported build targets.
- Release files are unsigned by design. Windows, macOS, and Linux packages are not signed or notarized. The Android preview still uses a generated debug signing key.

## v1.0.2 — rebuilt October 12, 2026: search-result watchlist saving

- Select one or more partial-name search matches and choose **Add selected BENs
  to watchlist**, without running a filing lookup. Works even with no published
  2027 Form 470 or C2 budget. Available on Windows, macOS, Linux, and Android.
- Confirm the destination, selected districts, and optional tags. Existing BENs
  are skipped without changing their names/tags; batch additions are atomic.
- Keep the main-screen shortcut for a directly identified BEN, including empty
  filing results.
- Keep ordinary lookup available when saved portfolio data is unreadable or belongs
  to a newer app; show the error when a watchlist action is used.
- Clear the previous customer when input changes so a direct BEN cannot inherit
  another district's display name.

The October 12 rebuild includes PRs #9–#11 and regenerates all seven platform
archives and SHA256SUMS.txt. Download the rebuilt v1.0.2 packages to use these
controls; earlier v1.0.2 downloads have the previous UI.

### Saved BEN portfolios

- Dedicated Saved BENs / Watchlists screen on Windows, macOS/Linux Avalonia, and Android.
- Named lists with saved BENs, names/tags, and validated atomic CSV import.
- Cancellable batch refresh across up to five years and both form types, with distinct failure/empty outcomes.
- Durable offline snapshots and overlap-safe comparison baselines.
- Persistent unread changes, before/after history, and explicit acknowledgement.
- Service/keyword filters, selection across 50-row pages, and consolidated CSV/Excel exports.
- District summaries with independently dated C2 budget snapshots and observed Form 471 requested-funding totals.
- Source-reported Form 470 contract dates and optional filing-window dates; missing data remains Unknown.
- Android system share chooser for filing summaries and HTTPS document links.
- Version 1.0.2 metadata; Android version code 112. All seven package variants remain supported build targets.

See [portfolio usage](docs/PORTFOLIO_GUIDE.md), [source mappings](docs/V1_0_2_SOURCE_CONTRACTS.md),
and [validation status](docs/V1_0_2_VALIDATION.md). Provider comparisons are unavailable
in the application-level view. Hands-on desktop and physical Android checks remain outstanding.
Merged implementation CI passed across all supported build targets; the release workflow
rebuilds all seven packages from the v1.0.2 tag and publishes them with SHA256 checksums.

### v1.0.2 downloads

| Asset | Platform | Runtime prerequisite |
| --- | --- | --- |
| ERateLookup-v1.0.2-win-x64.zip | Windows x64 | .NET 10 Desktop Runtime x64 |
| ERateLookup-v1.0.2-win-arm64.zip | Windows ARM64 | .NET 10 Desktop Runtime ARM64 |
| ERateLookup-v1.0.2-macos-arm64.zip | macOS 14+ Apple Silicon | .NET 10 Runtime ARM64 |
| ERateLookup-v1.0.2-macos-x64.zip | macOS 14+ Intel | .NET 10 Runtime x64 |
| ERateLookup-v1.0.2-linux-x64.tar.gz | Linux x64 | Runtime bundled; native libraries and X11/XWayland required |
| ERateLookup-v1.0.2-linux-arm64.tar.gz | Linux ARM64 | Runtime bundled; native libraries and X11/XWayland required |
| ERateLookup-v1.0.2-android-preview.zip | Android 8.0+ ARM64; x64 emulators | Runtime bundled; extract APK to install |

Android remains a development preview with a generated debug signing key; an update may
require uninstalling the prior preview, which deletes local app data. Export needed data first.
Windows and macOS packages are unsigned; macOS packages are not notarized.

## v1.0.1 — Published

Unified 1.0.1 release for Windows x64/ARM64, macOS Apple Silicon/Intel, Linux x64/ARM64, and Android preview.

Android packaging removes command-line executable paths from the verifier and includes four security regression checks. Android remains a development preview: optional lookup failures preserve filings, result views are paged in groups of 50, exports honor cancellation during generation and copying, and stale California data refreshes at startup with offline fallback.

Linux packages were added after the original v1.0.1 tag; the release notes link
the exact Linux build commit. They share the Avalonia desktop screen and include
.NET 10. Ubuntu 24.04 x64 and ARM64 are the build/window-launch-check baseline.
See `docs/LINUX_INSTALL.md` for installation, dependencies, and compilation.

## Features

- Form 470 and Form 471 lookup by BEN and funding year.
- Bundled California directory with local partial-name suggestions, capped at 15.
- Shared local SQLite database; two-hour filing caches keyed by BEN, year, and form.
- C2 budget display, including forecast labeling and available snapshot information.
- All distinct certified applications returned by the published USAC dataset.
- Select All / Unselect All, individual and range selection, and selected-only CSV/Excel exports.
- Mint Glass, Midnight, and Classic themes, with saved theme preference.
- Mint Glass icon embedded in Windows and registered in macOS bundles.

## Downloads

| Asset | Platform | Runtime prerequisite |
| --- | --- | --- |
| ERateLookup-v1.0.1-win-x64.zip | Windows x64 | .NET 10 Desktop Runtime x64 |
| ERateLookup-v1.0.1-win-arm64.zip | Windows ARM64 | .NET 10 Desktop Runtime ARM64 |
| ERateLookup-v1.0.1-macos-arm64.zip | macOS Apple Silicon | .NET 10 Runtime Arm64 |
| ERateLookup-v1.0.1-macos-x64.zip | macOS Intel | .NET 10 Runtime x64 |
| ERateLookup-v1.0.1-linux-x64.tar.gz | Linux x64 desktop | Runtime bundled; native Linux libraries required |
| ERateLookup-v1.0.1-linux-arm64.tar.gz | Linux ARM64 desktop | Runtime bundled; native Linux libraries required |
| ERateLookup-v1.0.1-android-preview.zip | Android 8.0+ ARM64; x64 emulators | Runtime bundled |

Download the Android ZIP and extract it to get **ERateLookup-v1.0.1-android-preview.apk**, then tap the APK to install. Android installation instructions are included in the Android ZIP and `docs/ANDROID_INSTALL.md`. The preview uses a generated debug signing certificate; updates from another build may require uninstalling first, which removes the app’s local cache. Android version code is 111. No iOS package is included.

Install the matching runtime from [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), extract the ZIP, and run the EXE or .app. Windows/macOS runtimes are not bundled. Linux runtimes are bundled: extract the matching tar.gz and run ERateLookup. SHA256SUMS.txt provides checksums for all seven package archives.

## Validation and limitations

CI builds Windows/macOS packages and verifies the Android APK signature, manifest, native SQLite libraries, and package contents. All 52 host checks and four verifier security regression tests pass. These GUI builds have not been launched on Windows or macOS in this build environment; hands-on launch, selection, export, and layout testing is still required. Packages are unsigned; macOS packages are not notarized. The funding-year selector currently covers 2016–2027. Local suggestions cover California; USAC publishing delays and API errors can affect results.
