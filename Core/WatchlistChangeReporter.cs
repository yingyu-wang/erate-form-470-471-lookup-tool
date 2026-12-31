using System.Globalization;
using System.Text.Json;

namespace ERateLookup.Core;

public sealed record WatchAlert(string Ben, string District, int Year, string Kind, string ApplicationOrFrn,
    DateTimeOffset ObservedAt, string Detail, string Source)
{
    // File and stdout writes cannot commit atomically with SQLite. Keep the ID stable on retry.
    public string DeliveryId { get; init; } = Guid.NewGuid().ToString("N");
}

internal sealed record WatchCheckpoint(long Through, DateTimeOffset? RefreshedAt,
    Dictionary<string, bool> Confirmed, List<WatchAlert> RecentReminders, WatchBatch? Pending = null);

internal sealed record WatchBatch(List<WatchlistEntry> Entries, List<WatchAlert> Digest, WatchCheckpoint Next);

/// <summary>Scheduled delivery has its own cursor per list and year. It never acknowledges GUI changes.</summary>
public sealed class WatchlistChangeReporter(PortfolioSession session, CaliforniaDirectory directory,
    Func<DateTimeOffset>? clock = null)
{
    public const int DefaultWindow = 14;

    public static IEnumerable<WatchAlert> Changes(WatchlistEntry entry, LookupKey key, IEnumerable<SavedChange> changes)
    {
        // A single edit can change many revision fields and the collapsed filing at the same time.
        var revisions = new HashSet<(long, string)>();
        foreach (var item in changes)
        {
            var c = item.Change;
            string number = c.Application;
            string source, kind, detail = "";
            if (number.StartsWith("FRN ", StringComparison.Ordinal))
            {
                number = number[4..];
                if (c.Kind == FrnSnapshot.StatusKind)
                    detail = $"{c.Before} → {c.After}";
                else if (c.Kind == FrnSnapshot.NewKind && c.After.StartsWith("status Funded;", StringComparison.OrdinalIgnoreCase))
                    detail = "Newly observed as Funded";
                else
                    continue;
                kind = "FRN status";
                source = UsacSources.FundingRequest(number, "");
            }
            else
            {
                if (c.Kind == "New")
                    kind = key.Form == FilingForm.Form470 ? "New certified Form 470" : "New Form 471";
                else if (key.Form == FilingForm.Form470 && (c.Kind == "Changed" ||
                    (Form470Revisions.IsChange(c) && c.Kind != Form470Revisions.NotReturnedKind)))
                {
                    if (Form470Revisions.IsChange(c))
                        number = number[Form470Revisions.ApplicationPrefix.Length..];
                    if (!revisions.Add((item.Sequence, number)))
                        continue;
                    kind = "Form 470 revised";
                    detail = "Locally observed change";
                }
                else
                    continue;
                source = UsacSources.Application(key.Form, number);
            }
            yield return new(entry.Ben, entry.Name, key.Year, kind, number, item.ObservedAt, detail, source)
            {
                DeliveryId = $"{key.Id}/{item.Sequence}/{number}/{kind}"
            };
        }
    }

    public static IEnumerable<WatchAlert> Reminders(WatchlistEntry entry, SavedLookup saved, DateTimeOffset now,
        int window, BudgetRow? budget, bool? wasConfirmed)
    {
        var today = DateOnly.FromDateTime(now.Date);
        foreach (var filing in saved.Filings)
        {
            var raw = PortfolioInsights.ContractDate(filing);
            if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                && date >= today && date <= today.AddDays(window))
                yield return new(entry.Ben, entry.Name, saved.Key.Year, "Allowable contract date", filing.Number,
                    now, raw, UsacSources.Application(FilingForm.Form470, filing.Number));
        }
        if (wasConfirmed == false && Confirmed(budget))
            yield return new(entry.Ben, entry.Name, saved.Key.Year, "C2 balance confirmed", budget!.Cycle,
                now, BudgetRow.Money(budget.Available), UsacSources.Record("6brt-5pbv", "ben", entry.Ben));
    }

    static bool Confirmed(BudgetRow? budget) =>
        budget is not null && budget.ReportedStatus.Equals("Confirmed", StringComparison.OrdinalIgnoreCase)
        && decimal.TryParse(budget.Available, NumberStyles.Number, CultureInfo.InvariantCulture, out _);

    /// <summary>Refresh and deliver a watchlist digest. Scheduled deliveries are persisted before publication.</summary>
    /// <remarks>
    /// Publication is at-least-once: a crash after the callback publishes but before the checkpoint commits
    /// retries the same persisted alerts with unchanged delivery IDs. Downstream consumers must deduplicate
    /// by DeliveryId if duplicate side effects are unacceptable. A successful callback acknowledges the batch.
    /// Explicit since replays do not acknowledge scheduled deliveries.
    /// </remarks>
    public async Task<int> CheckAsync(string listName, int year, Action<IReadOnlyList<WatchAlert>> publish,
        DateTimeOffset? since = null, int window = DefaultWindow, int maxBen = 500, CancellationToken ct = default)
    {
        if (window is < 0 or > 365 || maxBen is < 1 or > 500)
            throw new ArgumentException("Use a window of 0–365 days and a BEN limit of 1–500.");
        var store = session.Store;
        var matches = store.Lists().Where(l => l.Name.Equals(listName.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count != 1)
            throw new ArgumentException("Choose one uniquely named local watchlist.");
        var id = matches[0].Id;
        var entries = store.Entries(id);
        if (year is < 2016 or > 2100)
            throw new ArgumentException("Choose a funding year between 2016 and 2100.");
        var now = clock?.Invoke() ?? DateTimeOffset.Now;
        var validSize = entries.Count > 0 && entries.Count <= maxBen;
        // Do not initialize a cursor for an invalid list; an already queued batch can still be retried.
        var prior = store.StartCheck(id, year, validSize);
        // A persisted batch is complete even if the list was edited after it was queued.
        // Deliver it first, including when the list is now empty or above the refresh limit.
        // The transaction still detects concurrent edits and checkpoint changes.
        if (since is null && prior?.Pending is { } pending)
        {
            ct.ThrowIfCancellationRequested();
            store.FinishCheck(id, year, entries, prior, pending.Next, () => publish(pending.Digest));
            return pending.Digest.Count;
        }
        if (entries.Count > maxBen)
            throw new ArgumentException($"List has {entries.Count} BENs, above --max-ben {maxBen}. No partial check was made.");
        var queries = PortfolioSession.Queries(entries, [year], 2);
        if (prior is null)
            throw new InvalidOperationException("Unable to establish watch delivery state.");
        var bens = entries.Select(e => e.Ben).ToHashSet(StringComparer.Ordinal);
        var fresh = prior.RefreshedAt is { } fetched && now >= fetched && now - fetched < TimeSpan.FromHours(2)
            && bens.SetEquals(prior.Confirmed.Keys);
        if (year is >= 2021 and <= 2030)
        {
            directory.LoadSeedIfEmpty();
            if (directory.NeedsRefresh)
                await directory.RefreshAsync(ct).ConfigureAwait(false);
        }
        var budgets = directory.GetBudgets(bens, year, ct).Rows;
        if (!fresh)
            await session.RefreshForWatchAsync(queries, ct).ConfigureAwait(false);

        var recent = prior.RecentReminders.Where(a => bens.Contains(a.Ben) && (a.ObservedAt >= now.AddDays(-90)
            || (a.Kind == "Allowable contract date" && string.CompareOrdinal(a.Detail, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) >= 0))).ToList();
        var knownDates = recent.Where(a => a.Kind == "Allowable contract date")
            .Select(a => (a.Ben, a.ApplicationOrFrn, a.Detail)).ToHashSet();
        var confirmed = new Dictionary<string, bool>();
        var alerts = new List<WatchAlert>();
        if (since is not null)
            alerts.AddRange(recent.Where(a => a.Kind != "Form 470 revised"));
        var seenRevisions = recent.Where(a => a.Kind == "Form 470 revised").Select(a => a.DeliveryId).ToHashSet();
        // Freeze the upper bound before reading any BEN. A commit made during this scan
        // gets a higher position and will be picked up on the next scheduled check.
        var through = Math.Max(prior.Through, store.WatchPosition());
        foreach (var entry in entries)
        {
            ct.ThrowIfCancellationRequested();
            var key = new LookupKey(entry.Ben, year, FilingForm.Form470);
            var saved = store.Read(key) ?? throw new InvalidOperationException("Saved watchlist history was cleared.");
            var budget = budgets.GetValueOrDefault(entry.Ben);
            var name = entry.Name.Length > 0 ? entry.Name : saved.Filings.FirstOrDefault()?.Name
                ?? budget?.Name ?? store.Read(PortfolioStore.FrnKey(key))?.Filings.FirstOrDefault()?.Name ?? "";
            var district = entry with
            {
                Name = name
            };
            // FRN events and Form 471 application events share the Form 471 lookup key.
            foreach (var query in new[] { key, new LookupKey(entry.Ben, year, FilingForm.Form471) })
            {
                var changes = store.WatchEvents(query, since is null ? prior.Through : null, through);
                foreach (var change in Changes(district, query, changes))
                {
                    if (since is null && change.Kind == "Form 470 revised")
                    {
                        if (!seenRevisions.Add(change.DeliveryId))
                            continue;
                        recent.Add(change);
                    }
                    alerts.Add(change);
                }
            }
            bool? previous = prior.Confirmed.TryGetValue(entry.Ben, out var was) ? was : null;
            confirmed[entry.Ben] = budget is null ? previous ?? false : Confirmed(budget);
            foreach (var alert in Reminders(district, saved, now, window, budget, previous))
            {
                if (alert.Kind == "Allowable contract date" && !knownDates.Add((alert.Ben, alert.ApplicationOrFrn, alert.Detail)))
                    continue;
                alerts.Add(alert);
                recent.Add(alert);
            }
        }
        var digest = alerts.Where(a => !since.HasValue || a.ObservedAt >= since.Value)
            .OrderBy(a => a.ObservedAt).ThenBy(a => a.Ben, StringComparer.Ordinal).ToList();
        ct.ThrowIfCancellationRequested();
        // Explicit replays never consume a scheduled event, reminder or pending delivery.
        var next = since is null ? new WatchCheckpoint(through, fresh ? prior.RefreshedAt : now, confirmed, recent) : prior;
        if (since is null && digest.Count > 0)
        {
            var queued = prior with
            {
                Pending = new(entries, digest, next)
            };
            store.FinishCheck(id, year, entries, prior, queued, () => { });
            prior = queued;
        }
        ct.ThrowIfCancellationRequested();
        store.FinishCheck(id, year, entries, prior, next, () => publish(digest));
        return digest.Count;
    }
}

public sealed partial class PortfolioStore
{
    // Reserve a starting position even on the first attempt. A failed multi-BEN check can then
    // replay already saved events on retry, including events acknowledged in the desktop meanwhile.
    internal WatchCheckpoint? StartCheck(string listId, int year, bool createIfMissing = true)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var read = Command(db, tx, "SELECT payload FROM watch_checks WHERE list_id=$id AND year=$year",
            ("$id", listId), ("$year", year));
        if (read.ExecuteScalar() is string json)
            return JsonSerializer.Deserialize<WatchCheckpoint>(json)!;
        if (!createIfMissing)
            return null;
        using var position = Command(db, tx, "SELECT COALESCE(MAX(position),0) FROM watch_event_order");
        var start = new WatchCheckpoint((long)position.ExecuteScalar()!, null, [], []);
        using var create = Command(db, tx, "INSERT INTO watch_checks VALUES($id,$year,$payload)",
            ("$id", listId), ("$year", year), ("$payload", JsonSerializer.Serialize(start)));
        create.ExecuteNonQuery();
        tx.Commit();
        return start;
    }

    internal long WatchPosition()
    {
        using var db = Open();
        using var cmd = Command(db, null, "SELECT COALESCE(MAX(position),0) FROM watch_event_order");
        return (long)cmd.ExecuteScalar()!;
    }

    internal List<SavedChange> WatchEvents(LookupKey key, long? after, long through)
    {
        using var db = Open();
        // A replay also includes retained events from before scheduled delivery was installed.
        using var cmd = Command(db, null, """
            SELECT e.sequence,e.observed_utc,e.payload FROM change_events AS e
            LEFT JOIN watch_event_order AS w USING(query_key,sequence,application)
            WHERE e.query_key=$key AND ($after IS NULL OR w.position>$after)
                AND (w.position IS NULL OR w.position<=$through)
            ORDER BY e.sequence,e.application
            """, ("$key", key.Id), ("$after", after), ("$through", through));
        using var r = cmd.ExecuteReader();
        var changes = new List<SavedChange>();
        while (r.Read())
            changes.Add(new(r.GetInt64(0), JsonSerializer.Deserialize<FilingChange>(r.GetString(2), Json)!,
                DateTimeOffset.Parse(r.GetString(1), CultureInfo.InvariantCulture)));
        return changes;
    }

    internal void FinishCheck(string listId, int year, List<WatchlistEntry> entries, WatchCheckpoint prior, WatchCheckpoint next, Action publish)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        if (!entries.SequenceEqual(Entries(db, tx, listId)))
            throw new InvalidOperationException("Watchlist membership changed. Retry the check.");
        using var update = Command(db, tx, """
            UPDATE watch_checks SET payload=$next WHERE list_id=$id AND year=$year AND payload=$prior
            """, ("$id", listId), ("$year", year), ("$prior", JsonSerializer.Serialize(prior)), ("$next", JsonSerializer.Serialize(next)));
        if (update.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("Another check finished or history was cleared. Retry the check.");
        publish();
        tx.Commit();
    }
}
