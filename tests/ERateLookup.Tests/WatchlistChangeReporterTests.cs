using System.Net;
using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Tests;

public class WatchlistChangeReporterTests
{
    readonly DateTimeOffset now = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
    readonly WatchlistEntry district = new("144027", "District", "");
    readonly LookupKey key = new("144027", 2026, FilingForm.Form470);

    [Fact]
    public void ReportsEachRevisionOnceAndSeparatesFrnStatusFromAmounts()
    {
        SavedChange Event(string app, string kind, string before = "", string after = "") =>
            new(1, new(app, kind, before, after), now);
        var forms = WatchlistChangeReporter.Changes(district, key, [
            Event("A", "New"), Event("B", "Changed"), Event("Form 470 B", "Changed · function"),
            Event("Form 470 C", "Added · rfp_documents"), Event("Form 470 D", Form470Revisions.NotReturnedKind)]).ToList();
        Assert.Equal(["A", "B", "C"], forms.Select(c => c.ApplicationOrFrn));
        Assert.Contains("certified", forms[0].Kind);
        Assert.Contains("revised", forms[2].Kind);
        var funding = WatchlistChangeReporter.Changes(district, PortfolioStore.FrnKey(key), [
            Event("471", "New"), Event("FRN 9", FrnSnapshot.StatusKind, "Pending", "Denied"),
            Event("FRN 10", FrnSnapshot.NewKind, "", "status Funded; reported committed amount 10"),
            Event("FRN 10", FrnSnapshot.DisbursedAmountKind, "1", "2")]).ToList();
        Assert.Equal(3, funding.Count);
        Assert.Equal("New Form 471", funding[0].Kind);
        Assert.Equal("Pending → Denied", funding[1].Detail);
        Assert.Contains("qdmp-ygft", funding[2].Source);
    }

    [Fact]
    public void WindowIsInclusiveAndOnlyNewlyConfirmedBalancesCount()
    {
        Filing F(string date) => new(date, district.Ben, "", "", "", "", "", AllowableContractDate: date);
        var saved = new SavedLookup(key, now, 4,
            [F("2026-12-29"), F("2026-12-30"), F("2027-01-13"), F("2027-01-14"), F("")], []);
        var budget = new BudgetRow { Available = "0", Version = "Confirmed", Cycle = "FY2026-2030" };
        var results = WatchlistChangeReporter.Reminders(district, saved, now, 14, budget, false).ToList();
        Assert.Equal(3, results.Count);
        Assert.Equal("C2 balance confirmed", results[2].Kind);
        Assert.Single(WatchlistChangeReporter.Reminders(district, saved, now, 0, budget, true));
        budget.Available = null;
        Assert.Single(WatchlistChangeReporter.Reminders(district, saved, now, 0, budget, false));
    }

    [Fact]
    public async Task FailureAndOutputRetryDoNotConsumeChangesOrAcknowledgeTheGui()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var handler = new Handler();
            using var http = new HttpClient(handler);
            using var client = new UsacClient(http, path, () => now);
            var store = new PortfolioStore(path);
            store.SaveEntry("favorites", district);
            store.SaveLive(key, store.BeginObservation(), new([], now.AddDays(-1), false));
            var directory = new CaliforniaDirectory(http, path);
            directory.Replace([], [], DateTimeOffset.UtcNow);
            var reporter = new WatchlistChangeReporter(new(client, store), directory, () => now);
            var published = false;
            await Assert.ThrowsAsync<HttpRequestException>(() => reporter.CheckAsync("Favorites", 2026, _ => published = true));
            Assert.False(published);
            Assert.Single(store.UnreadChanges(key));
            handler.Fail = false;
            await Assert.ThrowsAsync<IOException>(() => reporter.CheckAsync("Favorites", 2026, _ => throw new IOException()));
            Assert.Equal(1, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Equal("47001", Assert.Single(rows).ApplicationOrFrn)));
            Assert.Single(store.UnreadChanges(key));
            store.Acknowledge(key, long.MaxValue);
            handler.Fail = true;
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Empty(rows)));
            Assert.Equal(1, await reporter.CheckAsync("Favorites", 2026, _ => { }, now));
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, _ => { }, now.AddDays(1)));
        }
        finally { Directory.Delete(path, true); }
    }

    sealed class Handler : HttpMessageHandler
    {
        public bool Fail { get; set; } = true;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.ToString());
            var form = url.Contains(UsacSources.Form470Dataset);
            if (Fail && url.Contains(UsacSources.FundingRequestDataset))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
            var body = url.Contains("/api/views/") ? """{"rowsUpdatedAt":123}""" :
                url.Contains("count(*)") ? form ? """[{"count":"1"}]""" : """[{"count":"0"}]""" :
                form ? """[{"application_number":"47001","billed_entity_number":"144027","form_version":"Current","fcc_form_470_status":"Certified"}]""" : "[]";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
