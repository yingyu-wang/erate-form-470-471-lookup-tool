using System.Globalization;
using System.Text.Json;

namespace ERateLookup.Core;

/// <summary>One published Current FRN. Amounts retain USAC's original meaning; not a contract award.</summary>
public sealed record CompetitiveFrn(
    string Ben, string Year, string Application, string Frn, string Provider, string Spin,
    string ServiceType, string Status, string Form470, string ContractAwardDate, string ContractEndDate,
    string PreDiscountCost, string FundingRequest, string Disbursement)
{
    public string Applicant { get; init; } = "";
    public string State { get; init; } = "";
}

/// <summary>One published Current FRN line. Costs are pre-discount eligible costs, not a share of the FRN commitment.</summary>
public sealed record CompetitiveLine(
    string Ben, string Year, string Application, string Frn, string Line, string Function,
    string Product, string Manufacturer, string OtherManufacturer, string Model, string Unit,
    string MonthlyQuantity, string OneTimeQuantity, string EligibleCost);

public sealed record CompetitiveYear(int Year, IReadOnlyList<CompetitiveFrn> Requests,
    IReadOnlyList<CompetitiveLine> Lines, DateTimeOffset RequestsFetchedAt, DateTimeOffset LinesFetchedAt,
    bool FromCache);

public sealed partial class UsacClient
{
    // Extend the existing cache row type only for this feature, using explicit aliases to avoid
    // confusing the applicant EPC ID with a service provider's SPIN in the FRN dataset.
    public const string CompetitiveFrnSelect = "ben as billed_entity_number,funding_year,application_number,funding_request_number,spin_name,epc_organization_id as provider_spin,form_471_service_type_name as service_type,form_471_frn_status_name as filing_status,establishing_form_470,award_date,contract_expiration_date,total_pre_discount_costs,funding_commitment_request,total_authorized_disbursement,form_version";
    public const string CompetitiveLineSelect = "ben as billed_entity_number,funding_year,application_number,funding_request_number,form_471_line_item_number,form_471_function_name as function,form_471_product_name,form_471_manufacturer_name as manufacturer,other_manufacturer_desc as other_manufacturer,model_of_equipment,form_471_unit_name as unit,monthly_quantity,one_time_quantity,pre_discount_extended_eligible_line_item_costs,form_version";
    public const string CompetitiveLineEndpoint = UsacSources.OpenDataResource + UsacSources.FundingRequestLineItemDataset + ".json";

    public async Task<CompetitiveYear> GetCompetitiveYearAsync(string ben, int year, bool refresh, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ben) || !ben.All(char.IsAsciiDigit))
            throw new ArgumentException("BEN must contain digits only.", nameof(ben));
        if (year is < 2016 or > 2100)
            throw new ArgumentOutOfRangeException(nameof(year));
        var where = "ben=" + Literal(ben) + " AND funding_year=" + Literal(year.ToString(CultureInfo.InvariantCulture)) + " AND form_version='Current'";
        var requests = await CompetitiveRowsAsync(FrnStatusEndpoint, UsacSources.FundingRequestDataset,
            CompetitiveFrnSelect, where, "funding_request_number,application_number,:id", false, r => r.Ben == ben, year, refresh, ct).ConfigureAwait(false);
        var lines = await CompetitiveRowsAsync(CompetitiveLineEndpoint, UsacSources.FundingRequestLineItemDataset,
            CompetitiveLineSelect, where, "funding_request_number,form_471_line_item_number,:id", true, r => r.Ben == ben, year, refresh, ct).ConfigureAwait(false);
        return new(year,
            requests.Data.Select(MapRequest).ToList(),
            lines.Data.Select(r => new CompetitiveLine(r.Ben, r.FundingYear, r.Number, r.FundingRequestNumber, r.LineItemNumber, r.Function,
                r.Product, r.Manufacturer, r.OtherManufacturer, r.EquipmentModel, r.Unit, r.MonthlyQuantity, r.OneTimeQuantity, r.LineEligibleCost)).ToList(),
            requests.FetchedAt, lines.FetchedAt, requests.FromCache && lines.FromCache);
    }

    static CompetitiveFrn MapRequest(UsacRow r) => new CompetitiveFrn(r.Ben, r.FundingYear, r.Number, r.FundingRequestNumber, r.ProviderName, r.ProviderSpin,
                r.Service, r.Status, r.EstablishingForm470, r.AwardDate, r.ContractExpirationDate, r.TotalPreDiscountCost,
                r.FundingCommitmentRequest, r.TotalAuthorizedDisbursement)
    {
        Applicant = r.Name,
        State = r.State
    };

    /// <summary>Read five consecutive years, inclusive of the selected end year. Fail on incomplete coverage, never synthesize empty years.</summary>
    public async Task<IReadOnlyList<CompetitiveYear>> GetCompetitiveHistoryAsync(string ben, int endYear, bool refresh, CancellationToken ct = default)
    {
        if (endYear is < 2020 or > 2100)
            throw new ArgumentOutOfRangeException(nameof(endYear));
        var history = new List<CompetitiveYear>();
        for (var year = endYear - 4; year <= endYear; year++)
        {
            ct.ThrowIfCancellationRequested();
            history.Add(await GetCompetitiveYearAsync(ben, year, refresh, ct).ConfigureAwait(false));
        }
        return history;
    }

    async Task<QueryResult<List<UsacRow>>> CompetitiveRowsAsync(string endpoint, string dataset, string select, string where,
        string order, bool lineItems, Func<UsacRow, bool> matches, int year, bool refresh, CancellationToken ct)
    {
        // Cache only whole, validated result sets, never individual pages of a partially completed query.
        var key = CacheKey(endpoint, "competitive-v1:" + select + ":" + where);
        if (!refresh && await ReadCacheAsync(key, ct).ConfigureAwait(false) is { } prior)
            return prior;
        var before = await RowsUpdatedAtAsync(dataset, ct).ConfigureAwait(false);
        var count = await CountRowsAsync(endpoint, where, ct).ConfigureAwait(false);
        if (count < 0 || count > MaxFilingRows)
            throw new InvalidOperationException(ResultLimitMessage);
        var all = new List<UsacRow>();
        var identities = new HashSet<(string, string, string)>();
        for (var offset = 0; offset < count; offset += FilingPageSize)
        {
            var query = EncodeQuery(new Dictionary<string, string>
            {
                ["$select"] = select,
                ["$where"] = where,
                ["$order"] = order,
                ["$limit"] = Math.Min((long)FilingPageSize, count - offset).ToString(CultureInfo.InvariantCulture),
                ["$offset"] = offset.ToString(CultureInfo.InvariantCulture)
            });
            using var document = await ReadJsonAsync(endpoint + "?" + query, ct).ConfigureAwait(false);
            var page = document.RootElement.Deserialize<List<UsacRow>>() ?? throw new JsonException("USAC returned an empty response body.");
            if (page.Count != Math.Min((long)FilingPageSize, count - offset))
                throw new InvalidOperationException("Competitive history row count changed during paging.");
            foreach (var row in page)
            {
                if (!matches(row) || row.FundingYear != year.ToString(CultureInfo.InvariantCulture) || row.Version != "Current" ||
                    string.IsNullOrWhiteSpace(row.Number) || string.IsNullOrWhiteSpace(row.FundingRequestNumber) ||
                    (lineItems && string.IsNullOrWhiteSpace(row.LineItemNumber)) ||
                    !identities.Add((row.Number, row.FundingRequestNumber, lineItems ? row.LineItemNumber : "")))
                    throw new InvalidOperationException("USAC competitive history returned an invalid or duplicate row identity.");
                all.Add(row);
            }
        }
        var after = await RowsUpdatedAtAsync(dataset, ct).ConfigureAwait(false);
        if (before != after)
            throw new InvalidOperationException(PagingDriftMessage(dataset, before, after));
        var fetched = clock();
        if (!long.TryParse(after, NumberStyles.None, CultureInfo.InvariantCulture, out var revision))
            throw new JsonException("Invalid USAC competitive history dataset revision.");
        await WriteCacheAsync(key, fetched, all, ct, revision).ConfigureAwait(false);
        return new(all, fetched, false);
    }
}
