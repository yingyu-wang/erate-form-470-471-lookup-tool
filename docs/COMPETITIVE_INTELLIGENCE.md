# Competitive intelligence (v1.2.0 roadmap)

## Stage 1: data contracts

For five consecutive funding years selected by the user, use two USAC Open Data resources:
- [FRN Status](https://opendata.usac.org/d/qdmp-ygft): Current rows keyed by application and FRN. `spin_name` identifies the reported provider; `epc_organization_id` in this dataset is the provider number, not the applicant BEN. `funding_commitment_request` is a reported request; the funded-status proxy is not a confirmed FCDL amount. `total_authorized_disbursement` is separate.
- [FRN Line Items](https://opendata.usac.org/d/hbj5-2bpj): Current rows keyed by application, FRN and line number. Manufacturer, model, function, product, unit and quantities are optional. `pre_discount_extended_eligible_line_item_costs` is the line's pre-discount eligible cost; it is not a commitment or disbursement. Preserve the raw string; blank is not zero.

Join within BEN and funding year by application + FRN; do not multiply FRN-level totals by the number of lines, infer missing manufacturer or claim an RFP winner from a filing. Source records are applicant-reported. The data API does not represent all bidders; procurement awards are separate evidence. No contact fields are selected.

Complete result sets are cached separately by dataset and BEN/year with the existing two-hour SQLite policy; each page is counted and uniquely identified before caching. Metadata drift or incomplete results fail rather than returning misleading zero totals.

## Subsequent stages

Stage 2: provider/year/service analytics at FRN granularity; equipment manufacturer/model/function analytics at line granularity; explicit missing values and award limitations.

Stage 3: dashboard, filters, drill-down and selected exports using the shared Core on each platform; test offline fixtures and verify live Clovis Unified (BEN 144027) separately.

## Dashboard use

Select a single BEN in Saved BENs / Watchlists and enter one ending year. Five years are included, including years with zero published records. The chart shows requested funding (not committed or disbursed). Select Funding by year, Providers, Equipment, FRN details or Equipment line details; text filters apply to the selected table. Export writes all filtered records, not just the page. Source links in detail views open USAC. A failed or incomplete source lookup shows an error instead of zero. Excel exports preserve numeric strings like the existing exporter. No release is tagged until the repository's normal CI and live source gates pass.
