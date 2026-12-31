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
        Assert.Equal(["New certified Form 470", "Form 470 revised", "Form 470 revised"], forms.Select(c => c.Kind));
        var reversed = WatchlistChangeReporter.Changes(district, key, [
            Event("Form 470 B", "Changed · function"), Event("B", "Changed")]);
        Assert.Equal("Form 470 revised", Assert.Single(reversed).Kind);
        var funding = WatchlistChangeReporter.Changes(district, PortfolioStore.FrnKey(key), [
            Event("471", "New"), Event("FRN 9", FrnSnapshot.StatusKind, "Pending", "Denied"),
            Event("FRN 10", FrnSnapshot.NewKind, "", "status Funded; reported committed amount 10"),
            Event("FRN 10", FrnSnapshot.DisbursedAmountKind, "1", "2")]).ToList();
        Assert.Equal(3, funding.Count);
        Assert.Equal("New Form 471", funding[0].Kind);
        Assert.Equal("Pending → Denied", funding[1].Detail);
        Assert.Equal("10", funding[2].ApplicationOrFrn);
        Assert.Equal("Newly observed as Funded", funding[2].Detail);
        Assert.DoesNotContain(funding, a => a.Kind == FrnSnapshot.DisbursedAmountKind);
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
        Assert.Equal(["2026-12-30", "2027-01-13"], results.Where(r => r.Kind == "Allowable contract date").Select(r => r.Detail));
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
            var session = new PortfolioSession(client, store);
            session.LoadSaved([key]);
            var displayed = Assert.Single(session.Rows);
            session.Selected.Add(displayed.Id);
            var reporter = new WatchlistChangeReporter(session, directory, () => now);
            var published = false;
            await Assert.ThrowsAsync<HttpRequestException>(() => reporter.CheckAsync("Favorites", 2026, _ => published = true));
            Assert.False(published);
            Assert.Single(store.UnreadChanges(key));
            handler.Fail = false;
            WatchAlert? sent = null;
            var acceptedDeliveryIds = new HashSet<string>(StringComparer.Ordinal);
            await Assert.ThrowsAsync<IOException>(() => reporter.CheckAsync("Favorites", 2026, rows =>
            {
                sent = Assert.Single(rows);
                Assert.True(acceptedDeliveryIds.Add(sent.DeliveryId));
                throw new IOException("Interrupted after output");
            }));
            Assert.Same(displayed, Assert.Single(session.Rows));
            Assert.Contains(displayed.Id, session.Selected);
            Assert.Equal("47001", sent!.ApplicationOrFrn);
            handler.Fail = true;
            var reopened = new WatchlistChangeReporter(new(client, new PortfolioStore(path)), directory, () => now);
            Assert.Equal(1, await reopened.CheckAsync("Favorites", 2026, rows =>
            {
                var retried = Assert.Single(rows);
                Assert.Equal(sent, retried);
                // An external consumer that already accepted the alert sees the same ID after recovery.
                Assert.False(acceptedDeliveryIds.Add(retried.DeliveryId));
            }));
            Assert.Single(acceptedDeliveryIds);
            Assert.Single(store.UnreadChanges(key));
            store.Acknowledge(key, long.MaxValue);
            handler.Fail = true;
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Empty(rows)));
            Assert.Equal(1, await reporter.CheckAsync("Favorites", 2026, _ => { }, now));
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, _ => { }, now.AddDays(1)));
        }
        finally { Directory.Delete(path, true); }
    }

    [Fact]
    public async Task LaterCommitWithEarlierSequenceSurvivesReplayAndCursorAdvance()
    {
        var path = Directory.CreateTempSubdirectory();
        try
        {
            var handler = new Handler { Fail = false };
            using var http = new HttpClient(handler);
            using var client = new UsacClient(http, path.FullName, () => now);
            var store = new PortfolioStore(path.FullName);
            store.SaveEntry("favorites", district);
            var directory = new CaliforniaDirectory(http, path.FullName);
            directory.Replace([], [], DateTimeOffset.UtcNow);
            var reporter = new WatchlistChangeReporter(new(client, store), directory, () => now);
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, _ => { }));
            var slow = store.BeginObservation();
            var fast = store.BeginObservation();
            var filing = new Filing("471", district.Ben, "Example", "", "", "", "");
            store.SaveLive(PortfolioStore.FrnKey(key), fast, new([filing], now, false));
            Assert.Equal(1, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Equal("471", Assert.Single(rows).ApplicationOrFrn)));
            var frn = new UsacRow { Ben = district.Ben, Number = "471", FundingRequestNumber = "9", Status = "Funded", Version = "Current" };
            Assert.True(store.SaveFrns(key, slow, new([frn], now, false)));
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, _ => { }, now.AddDays(1)));
            Assert.Equal(1, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Equal("9", Assert.Single(rows).ApplicationOrFrn)));
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, _ => { }));
        }
        finally { path.Delete(true); }
    }

    [Fact]
    public async Task PendingDigestSurvivesListEditsEvenWhenListIsEmpty()
    {
        var path = Directory.CreateTempSubdirectory();
        try
        {
            var store = new PortfolioStore(path.FullName);
            store.SaveEntry("favorites", district);
            store.SaveLive(key, store.BeginObservation(), new([], now.AddDays(-1), false));
            var handler = new Handler { Fail = false };
            using var http = new HttpClient(handler);
            using var client = new UsacClient(http, path.FullName, () => now);
            var directory = new CaliforniaDirectory(http, path.FullName);
            directory.Replace([], [], DateTimeOffset.UtcNow);
            var reporter = new WatchlistChangeReporter(new(client, store), directory, () => now);
            WatchAlert? queued = null;
            await Assert.ThrowsAsync<IOException>(() => reporter.CheckAsync("Favorites", 2026, rows =>
            {
                queued = Assert.Single(rows);
                throw new IOException("Output unavailable");
            }));
            store.RemoveEntry("favorites", district.Ben);
            handler.Fail = true;
            Assert.Equal(1, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Equal(queued, Assert.Single(rows))));
            await Assert.ThrowsAsync<ArgumentException>(() => reporter.CheckAsync("Favorites", 2026, _ => { }));
        }
        finally { path.Delete(true); }
    }

    [Fact]
    public async Task FirstScheduledCheckDoesNotResendOldEventsButExplicitReplayIncludesLegacyRows()
    {
        var path = Directory.CreateTempSubdirectory();
        try
        {
            var store = new PortfolioStore(path.FullName);
            store.SaveEntry("favorites", district);
            var form471 = new LookupKey(district.Ben, key.Year, FilingForm.Form471);
            store.SaveLive(form471, store.BeginObservation(), new([], now.AddDays(-2), false));
            store.SaveLive(form471, store.BeginObservation(), new([new Filing("471", district.Ben, "", "", "", "", "")], now.AddDays(-1), false));
            // Simulate a retained change written before the optional delivery-order table existed.
            using (var db = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + Path.Combine(path.FullName, "portfolio.sqlite3") + ";Pooling=False"))
            {
                db.Open();
                using var command = db.CreateCommand();
                command.CommandText = "DELETE FROM watch_event_order";
                command.ExecuteNonQuery();
            }
            var handler = new Handler { Fail = false };
            using var http = new HttpClient(handler);
            using var client = new UsacClient(http, path.FullName, () => now);
            var directory = new CaliforniaDirectory(http, path.FullName);
            directory.Replace([], [], DateTimeOffset.UtcNow);
            var reporter = new WatchlistChangeReporter(new(client, store), directory, () => now);
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Empty(rows)));
            Assert.Equal(1, await reporter.CheckAsync("Favorites", 2026, rows =>
            {
                var alert = Assert.Single(rows);
                Assert.Equal("New Form 471", alert.Kind);
                Assert.Equal("471", alert.ApplicationOrFrn);
            }, now.AddDays(-2)));
            Assert.Equal(0, await reporter.CheckAsync("Favorites", 2026, rows => Assert.Empty(rows)));
        }
        finally { path.Delete(true); }
    }

    [Fact]
    public async Task MembershipIsRevalidatedAfterNetworkWork()
    {
        var path = Directory.CreateTempSubdirectory();
        try
        {
            var store = new PortfolioStore(path.FullName);
            store.SaveEntry("favorites", district);
            store.SaveLive(key, store.BeginObservation(), new([], now, false));
            var handler = new Handler { Fail = false, OnRequest = () => store.RemoveEntry("favorites", district.Ben) };
            using var http = new HttpClient(handler);
            using var client = new UsacClient(http, path.FullName, () => now);
            var directory = new CaliforniaDirectory(http, path.FullName);
            directory.Replace([], [], DateTimeOffset.UtcNow);
            var reporter = new WatchlistChangeReporter(new(client, store), directory, () => now);
            bool published = false;
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                reporter.CheckAsync("Favorites", 2026, _ => published = true));
            Assert.Contains("membership", error.Message);
            Assert.False(published);
        }
        finally { path.Delete(true); }
    }

    sealed class Handler : HttpMessageHandler
    {
        public bool Fail { get; set; } = true;
        public Action? OnRequest { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.ToString());
            OnRequest?.Invoke();
            OnRequest = null;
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
