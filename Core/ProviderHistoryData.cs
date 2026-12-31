using System.Globalization;
using System.Text.Json;

namespace ERateLookup.Core;

public sealed record ProviderCandidate(string Spin, string Names)
{
    public override string ToString() => $"{Spin} · {Names}";
}

public sealed record ProviderYear(int Year, IReadOnlyList<CompetitiveFrn> Requests, DateTimeOffset FetchedAt, bool FromCache);

public sealed record ProviderScope(int FirstYear, int LastYear, string State = "CA")
{
    public const string Nationwide = "ALL";
    public const int MaxYears = 10;
    public static ProviderScope Default(DateTimeOffset now)
    {
        int year = ERateCalendar.CurrentFundingYear(now);
        return new(year - 4, year);
    }

    public static ProviderScope Parse(string? years, string state, DateTimeOffset now)
    {
        var scope = Default(now) with
        {
            State = state.Trim().ToUpperInvariant()
        };
        if (years is not null)
        {
            var range = years.Split('-', StringSplitOptions.TrimEntries);
            if (range.Length > 2 || !int.TryParse(range[0], NumberStyles.None, CultureInfo.InvariantCulture, out var start)
                || !int.TryParse(range[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var end))
                throw new ArgumentException("Enter a funding year or a range like 2022-2026.");
            scope = new(start, end, scope.State);
        }
        scope.Validate();
        return scope;
    }

    public void Validate()
    {
        if (FirstYear < 2016 || LastYear > 2100 || LastYear < FirstYear)
            throw new ArgumentException("Choose a funding year or ascending range within 2016–2100.");
        if (LastYear - FirstYear + 1 > MaxYears)
            throw new ArgumentException($"Choose at most {MaxYears} funding years per provider lookup.");
        if (State != Nationwide && (State.Length != 2 || !State.All(char.IsAsciiLetterUpper)))
            throw new ArgumentException("Choose a two-letter state code or ALL for nationwide.");
    }

    internal string Filter => "form_version='Current'" +
        (State == Nationwide ? "" : " AND state=" + UsacClient.Literal(State));
}

public sealed partial class UsacClient
{
    public static bool IsSpin(string? spin) => spin is { Length: 9 } && spin.All(char.IsAsciiDigit);

    // qdmp-ygft identifies the service provider with epc_organization_id and the applicant with ben.
    // Unlike the Form 471 application dataset, its state column is the applicant's state.
    public const string ProviderSelect = CompetitiveFrnSelect + ",organization_name as billed_entity_name,state as billed_entity_state";

    public async Task<IReadOnlyList<ProviderYear>> GetProviderHistoryAsync(string spin, ProviderScope scope,
        bool refresh = false, CancellationToken ct = default)
    {
        if (!IsSpin(spin))
            throw new ArgumentException("A SPIN must be nine digits.", nameof(spin));
        scope.Validate();
        var history = new List<ProviderYear>();
        for (var year = scope.FirstYear; year <= scope.LastYear; year++)
        {
            ct.ThrowIfCancellationRequested();
            var filter = scope.Filter + " AND epc_organization_id=" + Literal(spin) +
                " AND funding_year=" + Literal(year.ToString(CultureInfo.InvariantCulture));
            var result = await CompetitiveRowsAsync(FrnStatusEndpoint, UsacSources.FundingRequestDataset,
                ProviderSelect, filter, "funding_request_number,application_number,:id", false,
                r => r.ProviderSpin == spin && !string.IsNullOrEmpty(r.Ben) && r.Ben.All(char.IsAsciiDigit)
                    && (scope.State == ProviderScope.Nationwide || r.State == scope.State),
                year, refresh, ct).ConfigureAwait(false);
            history.Add(new(year, result.Data.Select(MapRequest).ToList(), result.FetchedAt, result.FromCache));
        }
        return history;
    }

    public async Task<QueryResult<List<ProviderCandidate>>> FindProvidersAsync(string name, ProviderScope scope,
        bool refresh = false, CancellationToken ct = default)
    {
        var term = name.Trim();
        if (term.Length < 2)
            throw new ArgumentException("Enter at least two characters of a provider name.");
        scope.Validate();
        var where = scope.Filter + " AND epc_organization_id IS NOT NULL AND contains(upper(spin_name)," +
            Literal(term.ToUpperInvariant()) + ") AND funding_year between " +
            Literal(scope.FirstYear.ToString(CultureInfo.InvariantCulture)) + " and " + Literal(scope.LastYear.ToString(CultureInfo.InvariantCulture));
        var key = "provider-names:" + CacheKey(FrnStatusEndpoint, where);
        if (!refresh && await ReadCacheAsync(key, ct).ConfigureAwait(false) is { } prior)
            return Candidates(prior.Data, prior.FetchedAt, true);

        var before = await RowsUpdatedAtAsync(UsacSources.FundingRequestDataset, ct).ConfigureAwait(false);
        var rows = new List<UsacRow>();
        var seen = new HashSet<(string, string)>();
        for (var offset = 0; ; offset += FilingPageSize)
        {
            var query = EncodeQuery(new Dictionary<string, string>
            {
                ["$select"] = "epc_organization_id as provider_spin,spin_name",
                ["$where"] = where,
                ["$group"] = "epc_organization_id,spin_name",
                ["$order"] = "epc_organization_id,spin_name",
                ["$limit"] = FilingPageSize.ToString(CultureInfo.InvariantCulture),
                ["$offset"] = offset.ToString(CultureInfo.InvariantCulture)
            });
            using var doc = await ReadJsonAsync(FrnStatusEndpoint + "?" + query, ct).ConfigureAwait(false);
            var page = doc.RootElement.Deserialize<List<UsacRow>>() ?? throw new JsonException("Missing provider results.");
            if (page.Count > FilingPageSize || rows.Count + page.Count > MaxFilingRows)
                throw new InvalidOperationException(ResultLimitMessage);
            foreach (var row in page)
            {
                if (!IsSpin(row.ProviderSpin) || string.IsNullOrWhiteSpace(row.ProviderName) ||
                    !seen.Add((row.ProviderSpin, row.ProviderName)))
                    throw new InvalidOperationException("Invalid or duplicate provider directory row.");
                rows.Add(row);
            }
            if (page.Count < FilingPageSize)
                break;
        }
        var after = await RowsUpdatedAtAsync(UsacSources.FundingRequestDataset, ct).ConfigureAwait(false);
        if (before != after)
            throw new InvalidOperationException(PagingDriftMessage(UsacSources.FundingRequestDataset, before, after));
        if (!long.TryParse(after, NumberStyles.None, CultureInfo.InvariantCulture, out var revision))
            throw new JsonException("Invalid USAC provider directory revision.");
        var stamp = clock();
        await WriteCacheAsync(key, stamp, rows, ct, revision).ConfigureAwait(false);
        return Candidates(rows, stamp, false);
    }

    static QueryResult<List<ProviderCandidate>> Candidates(IEnumerable<UsacRow> rows, DateTimeOffset stamp, bool cached) =>
        new(rows.GroupBy(r => r.ProviderSpin).Select(g => new ProviderCandidate(g.Key,
            string.Join(" / ", g.Select(r => r.ProviderName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))))
            .OrderBy(p => p.Names, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Spin, StringComparer.Ordinal).ToList(), stamp, cached);
}
