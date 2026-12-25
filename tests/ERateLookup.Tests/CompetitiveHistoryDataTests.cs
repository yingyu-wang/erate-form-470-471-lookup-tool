using System.Net;
using System.Text;
using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Tests;

public sealed class CompetitiveHistoryDataTests
{
    [Fact]
    public async Task ReadsCurrentProviderAndLineItemRecordsAndCachesCompleteYear()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var handler = new Handler();
            using var http = new HttpClient(handler);
            using var client = new UsacClient(http, dir);
            var result = await client.GetCompetitiveYearAsync("144027", 2026, true);
            Assert.Equal("Development Group", Assert.Single(result.Requests).Provider);
            Assert.Equal("143000000", result.Requests[0].Spin);
            Assert.Equal("CISCO", Assert.Single(result.Lines).Manufacturer);
            Assert.Equal("CW9174I", result.Lines[0].Model);
            Assert.Equal("1000.00", result.Lines[0].EligibleCost);
            Assert.False(result.FromCache);
            Assert.All(handler.Queries.Where(q => q.Contains("$where=")), q =>
            {
                Assert.Contains("ben='144027'", q);
                Assert.Contains("funding_year='2026'", q);
                Assert.Contains("form_version='Current'", q);
            });
            var count = handler.Queries.Count;
            var cached = await client.GetCompetitiveYearAsync("144027", 2026, false);
            Assert.True(cached.FromCache);
            Assert.Equal(count, handler.Queries.Count);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task DuplicateRowsFailAndDoNotPoisonCache()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var handler = new Handler { Duplicate = true };
            using var http = new HttpClient(handler);
            using var client = new UsacClient(http, dir);
            await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetCompetitiveYearAsync("144027", 2026, true));
            handler.Duplicate = false;
            var result = await client.GetCompetitiveYearAsync("144027", 2026, false);
            Assert.Single(result.Requests);
        }
        finally { Directory.Delete(dir, true); }
    }

    sealed class Handler : HttpMessageHandler
    {
        public bool Duplicate { get; set; }
        public List<string> Queries { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.ToString());
            Queries.Add(url);
            var line = url.Contains(UsacSources.FundingRequestLineItemDataset);
            const string frn = """{"billed_entity_number":"144027","funding_year":"2026","application_number":"261000000","funding_request_number":"2699000001","form_version":"Current","spin_name":"Development Group","provider_spin":"143000000","filing_status":"Funded","funding_commitment_request":"600"}""";
            const string item = """{"billed_entity_number":"144027","funding_year":"2026","application_number":"261000000","funding_request_number":"2699000001","form_version":"Current","form_471_line_item_number":"2699000001.001","manufacturer":"CISCO","model_of_equipment":"CW9174I","pre_discount_extended_eligible_line_item_costs":"1000.00"}""";
            var body = url.Contains("/api/views/") ? "{\"rowsUpdatedAt\":123}" : url.Contains("count(*)") ? (Duplicate && !line ? "[{\"count\":\"2\"}]" : "[{\"count\":\"1\"}]") : Duplicate && !line ? "[" + frn + "," + frn + "]" : "[" + (line ? item : frn) + "]";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
