using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace ERateLookup.Core;

public enum FilingForm
{
    Form470 = 470,
    Form471 = 471
}

public sealed class UsacRow
{
    [JsonPropertyName("application_number")] public string Number { get; set; } = "";
    [JsonPropertyName("billed_entity_number")] public string Ben { get; set; } = "";
    [JsonPropertyName("epc_organization_id")] public string EpcOrganizationId { get; set; } = "";
    [JsonPropertyName("billed_entity_name")] public string Name { get; set; } = "";
    [JsonPropertyName("billed_entity_city")] public string City { get; set; } = "";
    [JsonPropertyName("billed_entity_state")] public string State { get; set; } = "";
    [JsonPropertyName("certified_date_time")] public string Certified { get; set; } = "";
    [JsonPropertyName("last_modified_date_time")] public string Modified { get; set; } = "";
    [JsonPropertyName("form_version")] public string Version { get; set; } = "";
    [JsonPropertyName("form_nickname")] public string Nickname { get; set; } = "";
    [JsonPropertyName("service_category")] public string Category { get; set; } = "";
    [JsonPropertyName("service_type")] public string Service { get; set; } = "";
    [JsonPropertyName("function")] public string Function { get; set; } = "";
    [JsonPropertyName("filing_status")] public string Status { get; set; } = "";
    [JsonPropertyName("fcc_form_470_status")] public string Status470 { get; set; } = "";
    [JsonPropertyName("allowable_contract_date")] public string AllowableContractDate { get; set; } = "";
    [JsonPropertyName("funding_request_amount")] public string RequestedAmount { get; set; } = "";
    [JsonPropertyName("pre_discount_eligible_amount")] public string PreDiscountAmount { get; set; } = "";
    [JsonPropertyName("pdf_url")] public string PdfUrl { get; set; } = "";
    [JsonPropertyName("funding_request_number")] public string FundingRequestNumber { get; set; } = "";
    [JsonPropertyName("service_request_id")] public string ServiceRequestId { get; set; } = "";
    [JsonPropertyName("service_request_rfp_attachment")][JsonConverter(typeof(SodaTextConverter))] public string RfpAttachmentCount { get; set; } = "";
    [JsonPropertyName("rfp_documents")]
    public UrlField? RfpDocuments
    {
        get; set;
    }
    [JsonPropertyName("rfp_upload_date")] public string RfpUploadDate { get; set; } = "";
    [JsonPropertyName("rfp_identifier")][JsonConverter(typeof(SodaTextConverter))] public string RfpIdentifier { get; set; } = "";
    [JsonPropertyName("contact_name")] public string ContactName { get; set; } = "";
    [JsonPropertyName("contact_email")] public string ContactEmail { get; set; } = "";
    [JsonPropertyName("contact_phone")] public string ContactPhone { get; set; } = "";
    [JsonPropertyName("technical_contact_name")] public string TechnicalContactName { get; set; } = "";
    [JsonPropertyName("technical_contact_email")] public string TechnicalContactEmail { get; set; } = "";
    [JsonPropertyName("technical_contact_phone")] public string TechnicalContactPhone { get; set; } = "";
    [JsonPropertyName("authorized_person_name")] public string AuthorizedPersonName { get; set; } = "";
    [JsonPropertyName("authorized_person_email")] public string AuthorizedPersonEmail { get; set; } = "";
    [JsonPropertyName("authorized_person_phone")] public string AuthorizedPersonPhone { get; set; } = "";
    [JsonPropertyName("category_one_description")] public string CategoryOneDescription { get; set; } = "";
    [JsonPropertyName("category_two_description")] public string CategoryTwoDescription { get; set; } = "";
    [JsonPropertyName("number_of_eligible_entities")][JsonConverter(typeof(SodaTextConverter))] public string EligibleEntities { get; set; } = "";
    [JsonPropertyName("other_function")] public string OtherFunction { get; set; } = "";
    [JsonPropertyName("quantity")][JsonConverter(typeof(SodaTextConverter))] public string Quantity { get; set; } = "";
    [JsonPropertyName("unit")] public string Unit { get; set; } = "";
    [JsonPropertyName("minimum_capacity")] public string MinimumCapacity { get; set; } = "";
    [JsonPropertyName("maximum_capacity")] public string MaximumCapacity { get; set; } = "";
    [JsonPropertyName("manufacturer")] public string Manufacturer { get; set; } = "";
    [JsonPropertyName("other_manufacturer")] public string OtherManufacturer { get; set; } = "";
    [JsonPropertyName("entities")][JsonConverter(typeof(SodaTextConverter))] public string Entities { get; set; } = "";
    [JsonPropertyName("installation_initial")][JsonConverter(typeof(SodaTextConverter))] public string InstallationInitial { get; set; } = "";
    [JsonPropertyName("maintenance_technical_support")][JsonConverter(typeof(SodaTextConverter))] public string MaintenanceTechnicalSupport { get; set; } = "";
    [JsonPropertyName("funding_year")][JsonConverter(typeof(SodaTextConverter))] public string FundingYear { get; set; } = "";
    [JsonPropertyName("spin_name")][JsonConverter(typeof(SodaTextConverter))] public string ProviderName { get; set; } = "";
    [JsonPropertyName("provider_spin")][JsonConverter(typeof(SodaTextConverter))] public string ProviderSpin { get; set; } = "";
    [JsonPropertyName("establishing_form_470")][JsonConverter(typeof(SodaTextConverter))] public string EstablishingForm470 { get; set; } = "";
    [JsonPropertyName("award_date")][JsonConverter(typeof(SodaTextConverter))] public string AwardDate { get; set; } = "";
    [JsonPropertyName("contract_expiration_date")][JsonConverter(typeof(SodaTextConverter))] public string ContractExpirationDate { get; set; } = "";
    [JsonPropertyName("total_pre_discount_costs")][JsonConverter(typeof(SodaTextConverter))] public string TotalPreDiscountCost { get; set; } = "";
    [JsonPropertyName("form_471_line_item_number")][JsonConverter(typeof(SodaTextConverter))] public string LineItemNumber { get; set; } = "";
    [JsonPropertyName("form_471_product_name")][JsonConverter(typeof(SodaTextConverter))] public string Product { get; set; } = "";
    [JsonPropertyName("model_of_equipment")][JsonConverter(typeof(SodaTextConverter))] public string EquipmentModel { get; set; } = "";
    [JsonPropertyName("monthly_quantity")][JsonConverter(typeof(SodaTextConverter))] public string MonthlyQuantity { get; set; } = "";
    [JsonPropertyName("one_time_quantity")][JsonConverter(typeof(SodaTextConverter))] public string OneTimeQuantity { get; set; } = "";
    [JsonPropertyName("pre_discount_extended_eligible_line_item_costs")][JsonConverter(typeof(SodaTextConverter))] public string LineEligibleCost { get; set; } = "";
    // Published FRN Status (qdmp-ygft) fields. CommittedAmount is not stored here.
    // FrnCommitment maps funding_commitment_request when the status is Funded.
    // That mapping is an inference; Q8 (confirming it against an FCDL) is pending.
    [JsonPropertyName("funding_commitment_request")] public string FundingCommitmentRequest { get; set; } = "";
    [JsonPropertyName("fcdl_letter_date")] public string FcdlLetterDate { get; set; } = "";
    [JsonPropertyName("revised_fcdl_date")] public string RevisedFcdlDate { get; set; } = "";
    [JsonPropertyName("total_authorized_disbursement")] public string TotalAuthorizedDisbursement { get; set; } = "";
    [JsonPropertyName("form_pdf")]
    public UrlField? Pdf
    {
        get; set;
    }
}

public sealed class UrlField
{
    [JsonPropertyName("url")] public string Url { get; set; } = "";
}

/// <summary>
/// Reads a Socrata value that may arrive as a string, number, or checkbox boolean.
/// Form 470 rows publish <c>rfp_identifier</c> and similar checkboxes as JSON booleans.
/// </summary>
public sealed class SodaTextConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString() ?? "";
            case JsonTokenType.Number:
                return reader.TryGetInt64(out var whole)
                    ? whole.ToString(CultureInfo.InvariantCulture)
                    : reader.GetDouble().ToString(CultureInfo.InvariantCulture);
            case JsonTokenType.True:
                return "true";
            case JsonTokenType.False:
                return "false";
            case JsonTokenType.Null:
                return "";
            default:
                throw new JsonException("Unexpected JSON token for a USAC field.");
        }
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

public sealed record Entity(string Ben, string Name, string City, string State)
{
    public override string ToString() => $"{Name} | BEN {Ben} | {City}, {State}";
}

public sealed record Filing(
    string Number,
    string Ben,
    string Name,
    string Nickname,
    string Certified,
    string Services,
    string Pdf,
    string Status = "Certified",
    string AllowableContractDate = "",
    string RequestedAmount = "",
    string PreDiscountAmount = "");

public sealed record QueryResult<T>(T Data, DateTimeOffset FetchedAt, bool FromCache);
public sealed record EntityResults(List<Entity> Matches, bool Limited);
public sealed record CacheEntry(DateTimeOffset FetchedAt, List<UsacRow> Rows);

public sealed partial class UsacClient : IDisposable
{
    public const string Endpoint = "https://opendata.usac.org/resource/jt8s-3q52.json";
    public const string Form471Endpoint = "https://opendata.usac.org/resource/9s6i-myen.json";
    public const string Form470VersionOrder = "application_number,form_version,service_request_id,service_request_rfp_attachment";
    public const string Form470VersionSelect =
        "application_number,billed_entity_number,billed_entity_name,form_version,form_nickname,fcc_form_470_status,certified_date_time,last_modified_date_time,allowable_contract_date,number_of_eligible_entities,contact_name,contact_email,contact_phone,technical_contact_name,technical_contact_email,technical_contact_phone,authorized_person_name,authorized_person_email,authorized_person_phone,category_one_description,category_two_description,rfp_identifier,service_request_id,service_category,service_type,function,other_function,quantity,unit,minimum_capacity,maximum_capacity,manufacturer,other_manufacturer,entities,installation_initial,maintenance_technical_support,service_request_rfp_attachment,rfp_documents,rfp_upload_date";
    public const string FrnStatusEndpoint = "https://opendata.usac.org/resource/qdmp-ygft.json";

    // Current rows from FRN Status (qdmp-ygft). funding_commitment_request is
    // selected under its published name and again as funding_request_amount so
    // the existing RequestedAmount column stays the published after-discount
    // figure. CommittedAmount is not that alias. See FrnCommitment.
    public const string FrnStatusSelect =
        "funding_request_number,application_number,ben as billed_entity_number,organization_name as billed_entity_name,form_471_frn_status_name as filing_status,nickname as form_nickname,form_471_service_type_name as service_type,funding_commitment_request,funding_commitment_request as funding_request_amount,fcdl_letter_date,revised_fcdl_date,total_authorized_disbursement,form_version";

    const string Form471Select =
        "application_number,epc_organization_id,organization_name as billed_entity_name,org_city as billed_entity_city,org_state as billed_entity_state,certified_datetime as certified_date_time,last_modified_timestamp as last_modified_date_time,form_version,nickname as form_nickname,chosen_category_of_service as service_category,form_471_status_name as filing_status,file_url as pdf_url,funding_request_amount,pre_discount_eligible_amount";

    public const int FilingPageSize = 1000;
    public const int MaxFilingRows = 50000;
    public const string DatasetViewEndpoint = "https://opendata.usac.org/api/views/";
    public const string ResultLimitMessage = "Result limit reached; a complete lookup could not be made.";

    // :id is Socrata's row identifier. Live check on 2026-10-19: GET
    // https://opendata.usac.org/resource/9s6i-myen.json?$select=:id&$limit=1
    // returned HTTP 200 and [{":id":"row-xxfz-5tfw_miz2"}]. The Form 471 $select
    // ordered by application_number,form_version,last_modified_timestamp,:id
    // also returned HTTP 200 without adding :id to the select list.
    public static string FilingOrder(FilingForm form)
    {
        return form switch
        {
            FilingForm.Form470 => "application_number,service_request_id,service_request_rfp_attachment",
            FilingForm.Form471 => "application_number,form_version,last_modified_timestamp,:id",
            _ => throw new ArgumentException("Unsupported form type.")
        };
    }

    public static string BroadSearchLimitMessage(long count)
    {
        return count.ToString(CultureInfo.InvariantCulture) + " rows match; narrow the name or pass --ben";
    }

    public static string PagingDriftMessage(string datasetId, string before, string after)
    {
        return "Published dataset " + datasetId + " changed during paging (rowsUpdatedAt " + before + " to " + after + "). A complete lookup could not be made.";
    }

    readonly HttpClient http;
    readonly Func<DateTimeOffset> clock;
    readonly TimeSpan ttl = TimeSpan.FromHours(2);
    readonly SqliteConnection cacheConnection;
    readonly SemaphoreSlim cacheGate = new(1, 1);
    int disposed;

    public UsacClient(HttpClient http, string cacheDirectory, Func<DateTimeOffset>? clock = null)
    {
        this.http = http;
        this.clock = clock ?? (() => DateTimeOffset.UtcNow);
        Directory.CreateDirectory(cacheDirectory);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(cacheDirectory, "cache.sqlite3"),
            Pooling = false,
            DefaultTimeout = 15
        }.ToString();
        cacheConnection = new SqliteConnection(connectionString);
        cacheConnection.Open();
        using var command = cacheConnection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS query_cache (query_key TEXT PRIMARY KEY, fetched_utc TEXT NOT NULL, payload_json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS provider_versions (query_key TEXT PRIMARY KEY, revision INTEGER NOT NULL);
            """;
        command.ExecuteNonQuery();
    }

    public (int Current, int Next) NewCycleFundingYears()
    {
        var current = ERateCalendar.CurrentFundingYear(clock());
        return (current, current + 1);
    }

    public static string Literal(string text) => "'" + text.Replace("'", "''") + "'";

    public static string EncodeQuery(IReadOnlyDictionary<string, string> parameters) =>
        string.Join("&", parameters.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(x.Value)));

    public static string FilingFilter(string ben, int year)
    {
        if (ben.Length == 0 || !ben.All(char.IsAsciiDigit))
            throw new ArgumentException("BEN must contain digits only.");
        if (year < 2016 || year > 2100)
            throw new ArgumentException("Invalid funding year.");
        return $"billed_entity_number={Literal(ben)} AND funding_year={Literal(year.ToString(CultureInfo.InvariantCulture))} AND fcc_form_470_status='Certified'";
    }

    public static string FilingFilter(string ben, int year, FilingForm form)
    {
        var filter = FilingFilter(ben, year);
        return form switch
        {
            FilingForm.Form470 => filter,
            FilingForm.Form471 => $"epc_organization_id={Literal(ben)} AND funding_year={Literal(year.ToString(CultureInfo.InvariantCulture))} AND certified_datetime IS NOT NULL",
            _ => throw new ArgumentException("Unsupported form type.")
        };
    }

    public static string SearchFilter(string? ben, string? name, int year, FilingForm form)
    {
        if (year < 2016 || year > 2100)
        {
            throw new ArgumentException("Invalid funding year.");
        }

        var applicant = ApplicantClause(form, ben, name);
        var yearText = Literal(year.ToString(CultureInfo.InvariantCulture));
        return form switch
        {
            FilingForm.Form470 => $"{applicant} AND funding_year={yearText} AND fcc_form_470_status='Certified'",
            FilingForm.Form471 => $"{applicant} AND funding_year={yearText} AND certified_datetime IS NOT NULL",
            _ => throw new ArgumentException("Unsupported form type.")
        };
    }

    public static string ApplicantClause(FilingForm form, string? ben, string? name, string? benColumn = null)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(ben))
        {
            if (ben.Length == 0 || !ben.All(char.IsAsciiDigit))
            {
                throw new ArgumentException("BEN must contain digits only.");
            }

            var column = benColumn ?? (form == FilingForm.Form471 ? "epc_organization_id" : "billed_entity_number");
            parts.Add($"{column}={Literal(ben)}");
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            var trimmed = name.Trim();
            if (trimmed.Length < 2)
            {
                throw new ArgumentException("Applicant name must contain at least 2 characters.");
            }

            var column = form == FilingForm.Form471 ? "organization_name" : "billed_entity_name";
            parts.Add($"contains(upper({column}),{Literal(trimmed.ToUpperInvariant())})");
        }

        if (parts.Count == 0)
        {
            throw new ArgumentException("Applicant name or BEN is required.");
        }

        return string.Join(" AND ", parts);
    }

    /// <summary>
    /// Current FRN Status rows for an applicant. The column list is
    /// <see cref="FrnStatusSelect"/>. <c>CommittedAmount</c> is not selected
    /// under that name; <see cref="FrnCommitment"/> maps it later.
    /// </summary>
    public static string FundingRequestWhere(string? ben, string? name, int year, string? applicationNumber, string? fundingRequestNumber)
    {
        var where = ApplicantClause(FilingForm.Form471, ben, name, "ben");
        where += " AND funding_year=" + Literal(year.ToString(CultureInfo.InvariantCulture));
        where += " AND form_version='Current'";
        if (!string.IsNullOrEmpty(applicationNumber))
        {
            where += " AND application_number=" + Literal(applicationNumber);
        }

        if (!string.IsNullOrEmpty(fundingRequestNumber))
        {
            where += " AND funding_request_number=" + Literal(fundingRequestNumber);
        }

        return where;
    }

    /// <summary>
    /// Reads every Current FRN Status row for one BEN and funding year.
    /// Pages use <see cref="FrnStatusSelect"/> and <see cref="FrnStatusEndpoint"/>,
    /// the same columns as <c>--frn</c>. The command line still requests one page.
    /// This read continues until the published count is loaded or the filing row cap is hit.
    /// </summary>
    public async Task<QueryResult<List<UsacRow>>> GetFundingRequestsAsync(string ben, int year, bool refresh, CancellationToken ct)
    {
        if (year < 2016 || year > 2100)
        {
            throw new ArgumentException("Invalid funding year.");
        }

        var filter = FundingRequestWhere(ben, null, year, null, null);
        var count = await CountRowsAsync(FrnStatusEndpoint, filter, ct).ConfigureAwait(false);
        if (count > MaxFilingRows)
        {
            throw new InvalidOperationException(ResultLimitMessage);
        }

        var before = await RowsUpdatedAtAsync(UsacSources.FundingRequestDataset, ct).ConfigureAwait(false);
        var all = new List<UsacRow>();
        var pageKeys = new List<string>();
        var fetched = DateTimeOffset.MaxValue;
        var cached = true;
        var complete = false;
        for (var offset = 0; offset < MaxFilingRows; offset += FilingPageSize)
        {
            var parameters = new Dictionary<string, string>
            {
                ["$select"] = FrnStatusSelect,
                ["$where"] = filter,
                ["$order"] = "funding_request_number",
                ["$limit"] = FilingPageSize.ToString(CultureInfo.InvariantCulture),
                ["$offset"] = offset.ToString(CultureInfo.InvariantCulture)
            };
            pageKeys.Add(CacheKey(FrnStatusEndpoint, EncodeQuery(parameters)));
            var page = await QueryAsync(parameters, refresh, ct, FrnStatusEndpoint).ConfigureAwait(false);
            all.AddRange(page.Data);
            if (page.FetchedAt < fetched)
            {
                fetched = page.FetchedAt;
            }

            cached &= page.FromCache;
            if (page.Data.Count < FilingPageSize || all.Count >= count)
            {
                complete = true;
                break;
            }
        }

        if (!complete || all.Count != count)
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw new InvalidOperationException(complete ? "USAC returned an incomplete page set. Retry the lookup." : ResultLimitMessage);
        }

        string after;
        try
        {
            after = await RowsUpdatedAtAsync(UsacSources.FundingRequestDataset, ct).ConfigureAwait(false);
        }
        catch
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw;
        }

        if (!string.Equals(before, after, StringComparison.Ordinal))
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw new InvalidOperationException(PagingDriftMessage(UsacSources.FundingRequestDataset, before, after));
        }

        return new QueryResult<List<UsacRow>>(all, fetched == DateTimeOffset.MaxValue ? clock() : fetched, cached);
    }

    public async Task<QueryResult<List<UsacRow>>> QueryAsync(Dictionary<string, string> parameters, bool refresh, CancellationToken ct, string endpoint = Endpoint)
    {
        var query = EncodeQuery(parameters);
        var hash = CacheKey(endpoint, query);
        if (!refresh)
        {
            var cached = await ReadCacheAsync(hash, ct).ConfigureAwait(false);
            if (cached is not null)
                return cached;
        }

        using var response = await SendAsync(endpoint + "?" + query, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new HttpRequestException("USAC is limiting requests. Please try again shortly.");
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var rows = await JsonSerializer.DeserializeAsync<List<UsacRow>>(stream, cancellationToken: ct).ConfigureAwait(false)
            ?? throw new JsonException("USAC returned an empty response body.");
        var fetched = clock();
        await WriteCacheAsync(hash, fetched, rows, ct).ConfigureAwait(false);
        return new QueryResult<List<UsacRow>>(rows, fetched, false);
    }

    async Task<QueryResult<List<UsacRow>>?> ReadCacheAsync(string hash, CancellationToken ct)
    {
        await cacheGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            PruneExpired();
            using var command = cacheConnection.CreateCommand();
            command.CommandText = "SELECT fetched_utc,payload_json FROM query_cache WHERE query_key=$key";
            command.Parameters.AddWithValue("$key", hash);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
                return null;
            if (!DateTimeOffset.TryParse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var cachedFetched))
                return null;
            var age = clock() - cachedFetched;
            if (age < TimeSpan.Zero || age >= CacheLifetime(hash))
                return null;
            try
            {
                var cachedRows = JsonSerializer.Deserialize<List<UsacRow>>(reader.GetString(1));
                return cachedRows is null ? null : new QueryResult<List<UsacRow>>(cachedRows, cachedFetched, true);
            }
            catch (JsonException)
            {
                return null;
            }
        }
        finally
        {
            cacheGate.Release();
        }
    }

    async Task WriteCacheAsync(string hash, DateTimeOffset fetched, List<UsacRow> rows, CancellationToken ct, long? revision = null)
    {
        await cacheGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            // Guard the comparison and write across clients sharing this SQLite cache.
            using var tx = revision.HasValue ? cacheConnection.BeginTransaction() : null;
            if (revision is long version)
            {
                using var guard = cacheConnection.CreateCommand();
                guard.Transaction = tx;
                guard.CommandText = """
                    INSERT INTO provider_versions VALUES($key,$version)
                    ON CONFLICT(query_key) DO UPDATE SET revision=excluded.revision
                    WHERE excluded.revision >= provider_versions.revision
                    """;
                guard.Parameters.AddWithValue("$key", hash);
                guard.Parameters.AddWithValue("$version", version);
                if (guard.ExecuteNonQuery() == 0)
                    return;
            }
            using var command = cacheConnection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = "INSERT INTO query_cache(query_key,fetched_utc,payload_json) VALUES($key,$time,$json) ON CONFLICT(query_key) DO UPDATE SET fetched_utc=excluded.fetched_utc,payload_json=excluded.payload_json";
            command.Parameters.AddWithValue("$key", hash);
            command.Parameters.AddWithValue("$time", fetched.ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$json", JsonSerializer.Serialize(rows));
            command.ExecuteNonQuery();
            tx?.Commit();
            PruneExpired();
        }
        finally
        {
            cacheGate.Release();
        }
    }

    TimeSpan CacheLifetime(string key) =>
        key.StartsWith("provider-names:", StringComparison.Ordinal) ? TimeSpan.FromDays(1) : ttl;

    void PruneExpired()
    {
        var now = clock();
        var expired = new List<string>();
        using (var select = cacheConnection.CreateCommand())
        {
            select.CommandText = "SELECT query_key, fetched_utc FROM query_cache";
            using var reader = select.ExecuteReader();
            while (reader.Read())
            {
                var key = reader.GetString(0);
                var raw = reader.GetString(1);
                if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var fetched) || now - fetched >= CacheLifetime(key))
                    expired.Add(key);
            }
        }

        foreach (var key in expired)
        {
            using var delete = cacheConnection.CreateCommand();
            delete.CommandText = "DELETE FROM query_cache WHERE query_key=$key";
            delete.Parameters.AddWithValue("$key", key);
            delete.ExecuteNonQuery();
        }
    }

    async Task<HttpResponseMessage> SendAsync(string url, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.GetAsync(url, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (attempt < 2 && !ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt + 1), ct).ConfigureAwait(false);
                continue;
            }

            if (attempt >= 2 || !(response.StatusCode == HttpStatusCode.TooManyRequests || response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout))
                return response;
            var retry = response.Headers.RetryAfter;
            var wait = retry?.Delta ?? (retry?.Date is { } date ? date - clock() : TimeSpan.FromSeconds(attempt + 1));
            if (wait > TimeSpan.FromSeconds(30))
                return response;
            response.Dispose();
            await Task.Delay(wait < TimeSpan.Zero ? TimeSpan.Zero : wait, ct).ConfigureAwait(false);
        }
    }

    public async Task<QueryResult<EntityResults>> FindEntitiesAsync(string name, string state, bool refresh, CancellationToken ct)
    {
        var fields = "billed_entity_number,billed_entity_name,billed_entity_city,billed_entity_state";
        var where = $"contains(upper(billed_entity_name),{Literal(name.ToUpperInvariant())})";
        if (!string.IsNullOrWhiteSpace(state))
            where += $" AND billed_entity_state={Literal(state.ToUpperInvariant())}";
        var response = await QueryAsync(new Dictionary<string, string>
        {
            ["$select"] = fields,
            ["$group"] = fields,
            ["$where"] = where,
            ["$order"] = "billed_entity_name",
            ["$limit"] = "101"
        }, refresh, ct).ConfigureAwait(false);
        var matches = response.Data.DistinctBy(r => r.Ben).Take(100).Select(r => new Entity(r.Ben, r.Name, r.City, r.State)).ToList();
        return new QueryResult<EntityResults>(new EntityResults(matches, response.Data.Count > 100), response.FetchedAt, response.FromCache);
    }

    public Task<QueryResult<List<Filing>>> GetFilingsAsync(string ben, int year, bool refresh, CancellationToken ct) =>
        GetFilingsAsync(ben, year, FilingForm.Form470, refresh, ct);

    public Task<QueryResult<List<Filing>>> GetFilingsAsync(string ben, int year, FilingForm form, bool refresh, CancellationToken ct) =>
        LoadFilingsAsync(form, FilingFilter(ben, year, form), ben, false, refresh, ct);

    public Task<QueryResult<List<Filing>>> SearchFilingsAsync(string? ben, string? name, int year, FilingForm form, bool refresh, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            if (string.IsNullOrEmpty(ben))
            {
                throw new ArgumentException("Applicant name or BEN is required.");
            }

            return GetFilingsAsync(ben, year, form, refresh, ct);
        }

        var requestedBen = string.IsNullOrEmpty(ben) ? null : ben;
        return LoadFilingsAsync(form, SearchFilter(requestedBen, name, year, form), requestedBen, true, refresh, ct);
    }

    async Task<QueryResult<List<Filing>>> LoadFilingsAsync(FilingForm form, string filter, string? requestedBen, bool nameSearch, bool refresh, CancellationToken ct)
    {
        var endpoint = form == FilingForm.Form471 ? Form471Endpoint : Endpoint;
        var datasetId = form == FilingForm.Form471 ? UsacSources.Form471Dataset : UsacSources.Form470Dataset;
        var count = await CountRowsAsync(endpoint, filter, ct).ConfigureAwait(false);
        if (count > MaxFilingRows)
        {
            throw new InvalidOperationException(nameSearch ? BroadSearchLimitMessage(count) : ResultLimitMessage);
        }

        var before = await RowsUpdatedAtAsync(datasetId, ct).ConfigureAwait(false);
        var all = new List<UsacRow>();
        var pageKeys = new List<string>();
        var fetched = DateTimeOffset.MaxValue;
        var cached = true;
        var complete = false;
        for (var offset = 0; offset < MaxFilingRows; offset += FilingPageSize)
        {
            var parameters = new Dictionary<string, string>
            {
                ["$where"] = filter,
                ["$order"] = FilingOrder(form),
                ["$limit"] = FilingPageSize.ToString(CultureInfo.InvariantCulture),
                ["$offset"] = offset.ToString(CultureInfo.InvariantCulture)
            };
            if (form == FilingForm.Form471)
            {
                parameters["$select"] = Form471Select;
            }

            pageKeys.Add(CacheKey(endpoint, EncodeQuery(parameters)));
            var page = await QueryAsync(parameters, refresh, ct, endpoint).ConfigureAwait(false);
            all.AddRange(page.Data);
            if (page.FetchedAt < fetched)
            {
                fetched = page.FetchedAt;
            }

            cached &= page.FromCache;
            if (page.Data.Count < FilingPageSize || all.Count >= count)
            {
                complete = true;
                break;
            }
        }

        if (!complete || all.Count != count)
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw new InvalidOperationException(complete ? "USAC returned an incomplete page set. Retry the lookup." : ResultLimitMessage);
        }

        string after;
        try
        {
            after = await RowsUpdatedAtAsync(datasetId, ct).ConfigureAwait(false);
        }
        catch
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw;
        }

        if (!string.Equals(before, after, StringComparison.Ordinal))
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw new InvalidOperationException(PagingDriftMessage(datasetId, before, after));
        }

        if (form == FilingForm.Form471)
        {
            if (requestedBen is null)
            {
                Form471Identity.ValidatePublishedRows(all);
            }
            else
            {
                Form471Identity.Validate(requestedBen, all);
            }
        }

        return new QueryResult<List<Filing>>(Collapse(all), fetched, cached);
    }

    async Task<long> CountRowsAsync(string endpoint, string filter, CancellationToken ct)
    {
        var url = endpoint + "?" + EncodeQuery(new Dictionary<string, string>
        {
            ["$select"] = "count(*)",
            ["$where"] = filter
        });
        using var document = await ReadJsonAsync(url, ct).ConfigureAwait(false);
        if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() == 0 || document.RootElement[0].ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("USAC did not return a row count.");
        }

        foreach (var property in document.RootElement[0].EnumerateObject())
        {
            if (!property.Name.StartsWith("count", StringComparison.Ordinal))
            {
                continue;
            }

            var text = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.GetRawText();
            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
            {
                return count;
            }
        }

        throw new JsonException("USAC did not return a row count.");
    }

    async Task<string> RowsUpdatedAtAsync(string datasetId, CancellationToken ct)
    {
        var url = DatasetViewEndpoint + datasetId + ".json";
        using var document = await ReadJsonAsync(url, ct).ConfigureAwait(false);
        if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("rowsUpdatedAt", out var value))
        {
            throw new JsonException("USAC view " + datasetId + " did not include rowsUpdatedAt.");
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
        if (string.IsNullOrEmpty(text))
        {
            throw new JsonException("USAC view " + datasetId + " did not include rowsUpdatedAt.");
        }

        return text;
    }

    static string CacheKey(string endpoint, string query) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint + "?" + query)));

    async Task ForgetCacheAsync(IReadOnlyList<string> hashes, CancellationToken ct)
    {
        if (hashes.Count == 0)
        {
            return;
        }

        await cacheGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            foreach (var hash in hashes)
            {
                using var delete = cacheConnection.CreateCommand();
                delete.CommandText = "DELETE FROM query_cache WHERE query_key=$key";
                delete.Parameters.AddWithValue("$key", hash);
                delete.ExecuteNonQuery();
            }
        }
        finally
        {
            cacheGate.Release();
        }
    }

    async Task<JsonDocument> ReadJsonAsync(string url, CancellationToken ct)
    {
        using var response = await SendAsync(url, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new HttpRequestException("USAC is limiting requests. Please try again shortly.");
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Loads Form 470 Original and Current rows for one applicant and funding year.
    /// Unlike <see cref="FilingFilter(string,int)"/>, this filter does not require
    /// <c>fcc_form_470_status='Certified'</c>, so a non-certified Current view stays in the result.
    /// </summary>
    public static string Form470VersionFilter(string? ben, string? name, int year, string? applicationNumber)
    {
        if (year < 2016 || year > 2100)
        {
            throw new ArgumentException("Invalid funding year.");
        }

        var filter = ApplicantClause(FilingForm.Form470, ben, name)
            + " AND funding_year="
            + Literal(year.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(applicationNumber))
        {
            filter += " AND application_number=" + Literal(applicationNumber.Trim());
        }

        return filter;
    }

    public async Task<QueryResult<List<UsacRow>>> GetForm470VersionRowsAsync(string? ben, string? name, int year, string? applicationNumber, bool refresh, CancellationToken ct)
    {
        var filter = Form470VersionFilter(ben, name, year, applicationNumber);
        var nameSearch = !string.IsNullOrWhiteSpace(name);
        var count = await CountRowsAsync(Endpoint, filter, ct).ConfigureAwait(false);
        if (count > MaxFilingRows)
        {
            throw new InvalidOperationException(nameSearch ? BroadSearchLimitMessage(count) : ResultLimitMessage);
        }

        var before = await RowsUpdatedAtAsync(UsacSources.Form470Dataset, ct).ConfigureAwait(false);
        var all = new List<UsacRow>();
        var pageKeys = new List<string>();
        var fetched = DateTimeOffset.MaxValue;
        var cached = true;
        var complete = false;
        for (var offset = 0; offset < MaxFilingRows; offset += FilingPageSize)
        {
            var parameters = new Dictionary<string, string>
            {
                ["$select"] = Form470VersionSelect,
                ["$where"] = filter,
                ["$order"] = Form470VersionOrder,
                ["$limit"] = FilingPageSize.ToString(CultureInfo.InvariantCulture),
                ["$offset"] = offset.ToString(CultureInfo.InvariantCulture)
            };
            pageKeys.Add(CacheKey(Endpoint, EncodeQuery(parameters)));
            var page = await QueryAsync(parameters, refresh, ct).ConfigureAwait(false);
            all.AddRange(page.Data);
            if (page.FetchedAt < fetched)
            {
                fetched = page.FetchedAt;
            }

            cached &= page.FromCache;
            if (page.Data.Count < FilingPageSize || all.Count >= count)
            {
                complete = true;
                break;
            }
        }

        if (!complete || all.Count != count)
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw new InvalidOperationException(complete ? "USAC returned an incomplete page set. Retry the lookup." : ResultLimitMessage);
        }

        string after;
        try
        {
            after = await RowsUpdatedAtAsync(UsacSources.Form470Dataset, ct).ConfigureAwait(false);
        }
        catch
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw;
        }

        if (!string.Equals(before, after, StringComparison.Ordinal))
        {
            await ForgetCacheAsync(pageKeys, ct).ConfigureAwait(false);
            throw new InvalidOperationException(PagingDriftMessage(UsacSources.Form470Dataset, before, after));
        }

        return new QueryResult<List<UsacRow>>(all, fetched, cached);
    }

    public async Task<QueryResult<bool>> HasNewCycleForm470Async(string ben, bool refresh, CancellationToken ct)
    {
        var (current, next) = NewCycleFundingYears();
        _ = FilingFilter(ben, next);
        var years = Literal(current.ToString(CultureInfo.InvariantCulture)) + "," + Literal(next.ToString(CultureInfo.InvariantCulture));
        var page = await QueryAsync(new Dictionary<string, string>
        {
            ["$select"] = "application_number",
            ["$where"] = $"billed_entity_number={Literal(ben)} AND funding_year in ({years}) AND fcc_form_470_status='Certified'",
            ["$limit"] = "1"
        }, refresh, ct).ConfigureAwait(false);
        return new QueryResult<bool>(page.Data.Count > 0, page.FetchedAt, page.FromCache);
    }

    public static List<Filing> Collapse(IEnumerable<UsacRow> rows)
    {
        var projected = rows.GroupBy(r => r.Number).Select(group =>
        {
            var current = group.Where(r => r.Version == "Current").ToList();
            if (current.Count == 0)
                current = group.ToList();
            var row = current
                .OrderByDescending(r => UsacTimestamps.TryParse(r.Modified, out var modified) ? modified : DateTimeOffset.MinValue)
                .ThenByDescending(r => r.Modified, StringComparer.Ordinal)
                .First();
            var services = string.Join("; ", current
                .Select(r => string.Join(" / ", new[] { r.Category, r.Service, r.Function }.Where(s => !string.IsNullOrWhiteSpace(s))))
                .Distinct()
                .OrderBy(s => s, StringComparer.Ordinal));
            var certifiedAt = UsacTimestamps.TryParse(row.Certified, out var certified) ? certified : (DateTimeOffset?)null;
            var filing = new Filing(
                row.Number,
                row.Ben,
                row.Name,
                row.Nickname,
                UsacTimestamps.CalendarDate(row.Certified),
                services,
                row.Pdf?.Url ?? (row.PdfUrl.Length > 0 ? row.PdfUrl : group.Select(r => r.PdfUrl).FirstOrDefault(u => u.Length > 0) ?? ""),
                !string.IsNullOrWhiteSpace(row.Status) ? row.Status : !string.IsNullOrWhiteSpace(row.Status470) ? row.Status470 : "Unknown",
                row.AllowableContractDate,
                row.RequestedAmount,
                row.PreDiscountAmount);
            return (filing, certifiedAt);
        });
        return projected
            .OrderByDescending(item => item.certifiedAt ?? DateTimeOffset.MinValue)
            .ThenByDescending(item => item.filing.Certified, StringComparer.Ordinal)
            .Select(item => item.filing)
            .ToList();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        cacheGate.Wait();
        try
        {
            cacheConnection.Dispose();
        }
        finally
        {
            cacheGate.Release();
            cacheGate.Dispose();
        }
    }

    void ThrowIfDisposed()
    {
        if (disposed != 0)
            throw new ObjectDisposedException(nameof(UsacClient));
    }
}
