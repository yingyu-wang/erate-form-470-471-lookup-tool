using System.Globalization;
using System.Text.Json;

namespace ERateLookup.Core;

public sealed record WatchAlert(string Ben, string District, int Year, string Kind, string ApplicationOrFrn,
    DateTimeOffset ObservedAt, string Detail, string Source);

internal sealed record WatchCheckpoint(long Through, DateTimeOffset? RefreshedAt,
    Dictionary<string, bool> Confirmed, List<WatchAlert> RecentReminders);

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
            yield return new(entry.Ben, entry.Name, key.Year, kind, number, item.ObservedAt, detail, source);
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
        if (entries.Count > maxBen)
            throw new ArgumentException($"List has {entries.Count} BENs, above --max-ben {maxBen}. No partial check was made.");
        var queries = PortfolioSession.Queries(entries, [year], 2);
        var now = clock?.Invoke() ?? DateTimeOffset.Now;
        var prior = store.StartCheck(id, year);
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
            alerts.AddRange(recent);
        var through = prior.Through;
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
            foreach (var query in new[] { key, PortfolioStore.FrnKey(key) })
            {
                var changes = store.WatchEvents(query, since is null ? prior.Through : 0);
                if (changes.Count > 0)
                    through = Math.Max(through, changes[^1].Sequence);
                alerts.AddRange(Changes(district, query, changes));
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
        store.FinishCheck(id, year, prior, new(through, fresh ? prior.RefreshedAt : now, confirmed, recent), () => publish(digest));
        return digest.Count;
    }
}

public sealed partial class PortfolioStore
{
    // Reserve a starting position even on the first attempt. A failed multi-BEN check can then
    // replay already saved events on retry, including events acknowledged in the desktop meanwhile.
    internal WatchCheckpoint StartCheck(string listId, int year)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var read = Command(db, tx, "SELECT payload FROM watch_checks WHERE list_id=$id AND year=$year",
            ("$id", listId), ("$year", year));
        if (read.ExecuteScalar() is string json)
            return JsonSerializer.Deserialize<WatchCheckpoint>(json)!;
        using var position = Command(db, tx, "SELECT value FROM sequence");
        var start = new WatchCheckpoint((long)position.ExecuteScalar()!, null, [], []);
        using var create = Command(db, tx, "INSERT INTO watch_checks VALUES($id,$year,$payload)",
            ("$id", listId), ("$year", year), ("$payload", JsonSerializer.Serialize(start)));
        create.ExecuteNonQuery();
        tx.Commit();
        return start;
    }

    internal List<SavedChange> WatchEvents(LookupKey key, long after)
    {
        using var db = Open();
        using var cmd = Command(db, null, """
            SELECT sequence,observed_utc,payload FROM change_events
            WHERE query_key=$key AND sequence>$after ORDER BY sequence,application
            """, ("$key", key.Id), ("$after", after));
        using var r = cmd.ExecuteReader();
        var changes = new List<SavedChange>();
        while (r.Read())
            changes.Add(new(r.GetInt64(0), JsonSerializer.Deserialize<FilingChange>(r.GetString(2), Json)!,
                DateTimeOffset.Parse(r.GetString(1), CultureInfo.InvariantCulture)));
        return changes;
    }

    internal void FinishCheck(string listId, int year, WatchCheckpoint prior, WatchCheckpoint next, Action publish)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var update = Command(db, tx, """
            UPDATE watch_checks SET payload=$next WHERE list_id=$id AND year=$year AND payload=$prior
            """, ("$id", listId), ("$year", year), ("$prior", JsonSerializer.Serialize(prior)), ("$next", JsonSerializer.Serialize(next)));
        if (update.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("Another check finished or history was cleared. Retry the check.");
        publish();
        tx.Commit();
    }
}
