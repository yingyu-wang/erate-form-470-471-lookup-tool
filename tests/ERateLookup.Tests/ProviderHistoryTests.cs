using System.Net;
using System.Text.Json;
using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Tests;

public sealed class ProviderHistoryTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory().FullName;
    readonly ProviderScope scope = new(2026, 2026);
    const string Spin = "143004812";

    [Fact]
    public async Task ProviderIdentityPagingAndCoverage()
    {
        var handler = new Handler { Count = 1001 };
        using var http = new HttpClient(handler);
        using var client = new UsacClient(http, dir);
        var year = Assert.Single(await client.GetProviderHistoryAsync(Spin, scope));
        Assert.Equal(1001, year.Requests.Count);
        Assert.Equal("144027", year.Requests[0].Ben);
        Assert.Equal(Spin, year.Requests[0].Spin);
        Assert.Equal("District", year.Requests[0].Applicant);
        var page = Assert.Single(handler.Urls, u => u.Contains("$offset=1000"));
        Assert.Contains("$limit=1", page);
        Assert.Contains("ben as billed_entity_number", page);
        Assert.Contains("epc_organization_id as provider_spin", page);
        Assert.Contains("epc_organization_id='143004812'", page);
        Assert.Contains("state='CA'", page);
        Assert.DoesNotContain("ben='143004812'", page);
        Assert.True(Assert.Single(await client.GetProviderHistoryAsync(Spin, scope)).FromCache);
    }

    [Fact]
    public async Task InvalidSpinDoesNotQueryAndEmptyCoverageIsSuccessful()
    {
        var handler = new Handler { Count = 0 };
        using var http = new HttpClient(handler);
        using var client = new UsacClient(http, dir);
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetProviderHistoryAsync("144027", scope));
        await Assert.ThrowsAsync<ArgumentException>(() => client.FindProvidersAsync("A", scope));
        Assert.Empty(handler.Urls);
        var data = await client.GetProviderHistoryAsync(Spin, new(2025, 2026, "ALL"));
        Assert.Equal(2, data.Count);
        Assert.All(data, y => Assert.Empty(y.Requests));
        Assert.DoesNotContain(handler.Urls, u => u.Contains("state="));
    }

    [Fact]
    public async Task WrongProviderAndTruncatedPagesNeverPopulateCache()
    {
        var handler = new Handler { ReturnedSpin = "143000000" };
        using var http = new HttpClient(handler);
        using var client = new UsacClient(http, dir);
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetProviderHistoryAsync(Spin, scope));
        handler.ReturnedSpin = Spin;
        handler.Truncate = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetProviderHistoryAsync(Spin, scope));
        handler.Truncate = false;
        Assert.False(Assert.Single(await client.GetProviderHistoryAsync(Spin, scope)).FromCache);
    }

    [Fact]
    public async Task NameVariantsRemainDistinctBySpinAndDirectoryHasItsOwnTtl()
    {
        var handler = new Handler();
        using var http = new HttpClient(handler);
        var now = DateTimeOffset.UtcNow;
        using var client = new UsacClient(http, dir, () => now);
        var matches = await client.FindProvidersAsync("O'Neil", scope);
        Assert.Equal(2, matches.Data.Count);
        Assert.Contains("O'Neil / O'Neil Inc", matches.Data.Select(p => p.Names));
        Assert.Contains(handler.Urls, u => u.Contains("contains(upper(spin_name),'O''NEIL')") && u.Contains("$group="));
        now = now.AddHours(23);
        Assert.True((await client.FindProvidersAsync("O'Neil", scope)).FromCache);
        handler.Fail = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => client.FindProvidersAsync("O'Neil", scope, true));
        Assert.True((await client.FindProvidersAsync("O'Neil", scope)).FromCache);
        handler.Fail = false;
        now = now.AddHours(1);
        Assert.False((await client.FindProvidersAsync("O'Neil", scope)).FromCache);
    }

    [Fact]
    public void AnalyticsUseDistinctBensUnknownAmountsAndCalendarMonths()
    {
        var r = new CompetitiveFrn("1", "2026", "a", "1", "Provider", Spin, "Internal Connections", "Funded",
            "", "", "2027-02-28T00:00:00", "1500", "1000", "");
        ProviderYear[] history = [new(2025, [], DateTimeOffset.UtcNow, false),
            new(2026, [r, r with { Frn = "2", FundingRequest = "", ContractEndDate = "2027-03-01" },
                r with { Ben = "2", Frn = "3", Status = "Denied", ServiceType = "WAN", ContractEndDate = "" }], DateTimeOffset.UtcNow, false)];
        var report = ProviderAnalytics.Build(history, new(2026, 2, 28));
        Assert.Equal(2, report.Applicants.Count);
        Assert.Equal(2, report.Years[1].DistinctBens);
        Assert.Equal(3, report.Years[1].Totals.Requests);
        Assert.Null(report.Years[1].Totals.RequestedFunding);
        Assert.Equal(1, report.Years[1].Totals.MissingFundingRequests);
        Assert.Equal(r, Assert.Single(report.Expiring));
        var mixed = history[1] with
        {
            Requests = [.. history[1].Requests, r with { Frn = "4", ServiceType = "WAN" }, r with { Frn = "5", Status = "Denied" }]
        };
        var date = new DateOnly(2026, 2, 28);
        Assert.Equal(["3", "4"], ProviderAnalytics.Build([mixed], date, service: "wan").Requests.Select(x => x.Frn));
        Assert.Equal(["3", "5"], ProviderAnalytics.Build([mixed], date, status: "denied").Requests.Select(x => x.Frn));
        var filtered = ProviderAnalytics.Build([mixed], date, "wan", "denied");
        Assert.Equal(1000m, Assert.Single(filtered.Services).Totals.RequestedFunding);
        Assert.Equal("2", Assert.Single(filtered.Applicants).Key);
    }

    [Fact]
    public async Task StaleDirectoryWriteCannotReplaceNewerRevisionAcrossClients()
    {
        var handler = new Handler { Revision = 124 };
        using var http = new HttpClient(handler);
        using var newer = new UsacClient(http, dir);
        using var older = new UsacClient(http, dir);
        var expected = await newer.FindProvidersAsync("O'Neil", scope, true);
        handler.Revision = 123;
        var stale = await older.FindProvidersAsync("O'Neil", scope, true);
        Assert.NotEqual(expected.Data[0].Names, stale.Data[0].Names);
        var cached = await newer.FindProvidersAsync("O'Neil", scope);
        Assert.True(cached.FromCache);
        Assert.Equal(expected.Data, cached.Data);
    }

    [Fact]
    public async Task StaleHistoryWriteCannotReplaceNewerRevisionAcrossClients()
    {
        var handler = new Handler { Revision = 124 };
        using var http = new HttpClient(handler);
        using var newer = new UsacClient(http, dir);
        using var older = new UsacClient(http, dir);
        var expected = Assert.Single(await newer.GetProviderHistoryAsync(Spin, scope, true));
        handler.Revision = 123;
        var stale = Assert.Single(await older.GetProviderHistoryAsync(Spin, scope, true));
        Assert.NotEqual(expected.Requests[0].Applicant, stale.Requests[0].Applicant);
        var cached = Assert.Single(await newer.GetProviderHistoryAsync(Spin, scope));
        Assert.True(cached.FromCache);
        Assert.Equal(expected.Requests, cached.Requests);
    }

    [Fact]
    public async Task StaleHistoryCannotReplaceNewerRevisionAcrossClients()
    {
        var handler = new Handler { Revision = 124, Count = 2 };
        using var http = new HttpClient(handler);
        using var newer = new UsacClient(http, dir);
        using var older = new UsacClient(http, dir);
        Assert.Equal(2, Assert.Single(await newer.GetProviderHistoryAsync(Spin, scope, true)).Requests.Count);
        handler.Revision = 123; handler.Count = 1;
        Assert.Single(Assert.Single(await older.GetProviderHistoryAsync(Spin, scope, true)).Requests);
        var cached = Assert.Single(await older.GetProviderHistoryAsync(Spin, scope));
        Assert.True(cached.FromCache);
        Assert.Equal(2, cached.Requests.Count);
    }

    [Fact]
    public async Task BroadScopeIsRejectedBeforeAnyRequest()
    {
        var handler = new Handler();
        using var http = new HttpClient(handler);
        using var client = new UsacClient(http, dir);
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetProviderHistoryAsync(Spin, new(2016, 2100)));
        await Assert.ThrowsAsync<ArgumentException>(() => client.FindProvidersAsync("Provider", new(2016, 2100)));
        Assert.Empty(handler.Urls);
    }

    sealed class Handler : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];
        public int Count { get; set; } = 1;
        public int Revision { get; set; } = 123;
        public bool Truncate { get; set; }
        public bool Fail { get; set; }
        public string ReturnedSpin { get; set; } = Spin;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.ToString());
            Urls.Add(url);
            if (Fail)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
            var offset = url.Contains("$offset=1000") ? 1000 : 0;
            string body = url.Contains("/api/views/") ? JsonSerializer.Serialize(new { rowsUpdatedAt = Revision }) :
                url.Contains("count(*)") ? JsonSerializer.Serialize(new[] { new { count = Count } }) :
                url.Contains("$group=") ? """
                    [{"provider_spin":"143004812","spin_name":"O'Neil"},{"provider_spin":"143004812","spin_name":"O'Neil Inc"},
                     {"provider_spin":"143004813","spin_name":"O'Neil"}]
                    """ : JsonSerializer.Serialize(Enumerable.Range(offset, Truncate ? 0 : Math.Min(1000, Count - offset))
                        .Select(i => new
                        {
                            provider_spin = ReturnedSpin,
                            billed_entity_number = "144027",
                            billed_entity_name = Revision == 124 ? "New District" : "District",
                            funding_year = "2026",
                            form_version = "Current",
                            billed_entity_state = "CA",
                            application_number = "261000000",
                            funding_request_number = i.ToString()
                        }));
            if (Revision == 124)
                body = body.Replace("O'Neil", "O'Neil New");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    public void Dispose() => Directory.Delete(dir, true);
}
