using System.Globalization;
using System.Text;
using System.Text.Json;
using ERateLookup.Core;

namespace ERateLookup.Cli;

public static partial class CliCommand
{
    public const int ExitWatchChanges = 10;
    public const int ExitWatchUsage = 2;

    internal static bool IsPortfolioCommand(string[] args) =>
        args.Any(a => a.Split('=', 2)[0] is "--watch" or "--spin" or "--provider");

    internal static async Task<int> RunPortfolioAsync(string[] args, HttpClient http, string directory,
        TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var watch = args.Contains("--watch");
        if (args.Any(a => a is "--help" or "-h" or "-?"))
        {
            stdout.WriteLine(HelpText);
            return ExitFound;
        }

        try
        {
            var options = ParsePortfolio(args, watch);
            var format = options.GetValueOrDefault("--format", watch ? "text" : "table");
            var output = options.GetValueOrDefault("--output");
            var now = DateTimeOffset.Now;
            var year = ERateCalendar.CurrentFundingYear(now);
            var cache = PortfolioPaths.Cache(directory);
            using var client = new UsacClient(http, cache);
            if (watch)
            {
                if (!options.TryGetValue("--list", out var list))
                    throw new ArgumentException("--watch requires --list <name>.");
                if (format is not ("text" or "csv" or "json"))
                    throw new ArgumentException("Choose --format text, csv or json.");
                var fy = Integer(options, "--fy", year);
                var window = Integer(options, "--ac-window", WatchlistChangeReporter.DefaultWindow);
                var limit = Integer(options, "--max-ben", 500);
                DateTimeOffset? since = null;
                if (options.TryGetValue("--since", out var date))
                {
                    if (!DateTimeOffset.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal, out var parsed))
                        throw new ArgumentException("--since requires YYYY-MM-DD.");
                    since = parsed;
                }
                var store = new PortfolioStore(directory);
                var reporter = new WatchlistChangeReporter(new PortfolioSession(client, store), new CaliforniaDirectory(http, cache));
                var match = store.Lists().FirstOrDefault(l => l.Name.Equals(list, StringComparison.OrdinalIgnoreCase));
                if (match != null && store.Entries(match.Id).Count >= 100)
                    stderr.WriteLine("Large watchlist. Allow time for paced USAC queries. Use --max-ben to cap the check.");
                int count = await reporter.CheckAsync(list, fy, rows =>
                    WriteDigest(rows, format, output, stdout, ct), since, window, limit, ct).ConfigureAwait(false);
                return count == 0 ? ExitFound : ExitWatchChanges;
            }

            if (format is not ("table" or "csv" or "json" or "xlsx") || (format == "xlsx" && output is null))
                throw new ArgumentException("Choose table, csv, json or xlsx. Excel requires --output.");
            if (options.ContainsKey("--state") && options.ContainsKey("--nationwide"))
                throw new ArgumentException("Choose --state or --nationwide.");
            var state = options.ContainsKey("--nationwide") ? ProviderScope.Nationwide : options.GetValueOrDefault("--state", "CA").ToUpperInvariant();
            var scope = ProviderScope.Parse(options.GetValueOrDefault("--fy"), state, now);
            if (options.TryGetValue("--provider", out var term))
            {
                var matches = await client.FindProvidersAsync(term, scope, ct: ct).ConfigureAwait(false);
                if (matches.Data.Count != 1)
                {
                    var candidates = new CompetitiveTable(["SPIN", "Names", "Source", "Coverage UTC"],
                        matches.Data.Select(p => new[] { p.Spin, p.Names,
                            UsacSources.Record(UsacSources.FundingRequestDataset, "epc_organization_id", p.Spin),
                            matches.FetchedAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture) }).ToList());
                    WriteProvider(candidates, format, output, stdout, ct);
                    stderr.WriteLine(matches.Data.Count == 0 ? "No matching provider in this scope." : "Multiple providers match. Rerun with --spin <id>.");
                    return matches.Data.Count == 0 ? ExitNotFound : ExitFound;
                }
                options["--spin"] = matches.Data[0].Spin;
            }
            var spin = options["--spin"];
            var history = await client.GetProviderHistoryAsync(spin, scope, ct: ct).ConfigureAwait(false);
            var dashboard = new ProviderDashboard(spin, scope, history);
            var report = dashboard.Filter(DateOnly.FromDateTime(now.Date), options.GetValueOrDefault("--service"), options.GetValueOrDefault("--status"));
            var table = dashboard.Table(report, ProviderView.Requests);
            stderr.WriteLine($"{table.Rows.Count} matching FRNs of {dashboard.Count} · SPIN {spin} · {scope.State} · {dashboard.Coverage}");
            stderr.WriteLine(ProviderDashboard.Disclaimer);
            WriteProvider(table, format, output, stdout, ct);
            return table.Rows.Count == 0 ? ExitNotFound : ExitFound;
        }
        catch (ArgumentException ex)
        {
            stderr.WriteLine(ex.Message);
            return watch ? ExitWatchUsage : ExitBadArgs;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            stderr.WriteLine("USAC unavailable. " + ex.Message);
            return ExitUsacUnreachable;
        }
        catch (Exception ex) when (AppExceptions.IsOperational(ex))
        {
            stderr.WriteLine("Lookup failed. " + ex.Message);
            return ExitLookupFailed;
        }
    }

    static Dictionary<string, string> ParsePortfolio(string[] args, bool watch)
    {
        var options = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i++)
        {
            var split = args[i].Split('=', 2);
            var key = split[0];
            var allowed = key is "--fy" or "--format" or "--output" || (watch
                ? key is "--watch" or "--list" or "--since" or "--ac-window" or "--max-ben"
                : key is "--spin" or "--provider" or "--state" or "--nationwide" or "--service" or "--status" or "--xlsx" or "--excel");
            if (!allowed && key is not ("--csv" or "--json"))
                throw new ArgumentException("Unexpected option " + key);
            string value;
            if (key is "--watch" or "--nationwide" or "--csv" or "--json" or "--xlsx" or "--excel")
            {
                if (split.Length != 1)
                    throw new ArgumentException(key + " takes no value.");
                value = key == "--excel" ? "xlsx" : key[2..];
                if (key is not ("--watch" or "--nationwide"))
                    key = "--format";
            }
            else
            {
                value = split.Length == 2 ? split[1] : ++i < args.Length ? args[i] : "";
                if (string.IsNullOrWhiteSpace(value) || (value.StartsWith("--", StringComparison.Ordinal) && !(key == "--list" && split.Length == 2)))
                    throw new ArgumentException("Missing value for " + key);
            }
            if (!options.TryAdd(key, value.Trim()))
                throw new ArgumentException("Duplicate option " + key);
        }
        if (!watch && options.ContainsKey("--spin") == options.ContainsKey("--provider"))
            throw new ArgumentException("Choose one of --spin or --provider.");
        return options;
    }

    static int Integer(Dictionary<string, string> options, string key, int fallback) =>
        !options.TryGetValue(key, out var value) ? fallback :
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n :
        throw new ArgumentException("Expected a whole number for " + key);

    static void WriteDigest(IReadOnlyList<WatchAlert> rows, string format, string? path, TextWriter stdout, CancellationToken ct)
    {
        WriteText(path, stdout, format, writer =>
        {
            if (format == "json")
                writer.WriteLine(JsonSerializer.Serialize(rows, JsonOptions));
            else
            {
                string[] header = ["BEN", "District", "FY", "Kind", "ApplicationOrFrn", "ObservedAt", "Detail", "Source", "DeliveryId"];
                var data = rows.Select(r => new[] { r.Ben, r.District, r.Year.ToString(CultureInfo.InvariantCulture),
                    r.Kind, r.ApplicationOrFrn, r.ObservedAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture), r.Detail, r.Source, r.DeliveryId });
                if (format == "csv")
                    DataExporter.WriteCsv(writer, data.Prepend(header), ct);
                else
                    foreach (var row in data)
                        writer.WriteLine(string.Join(" | ", row.Select(PrintableCell)));
            }
        }, ct);
    }

    static void WriteProvider(CompetitiveTable table, string format, string? path, TextWriter stdout, CancellationToken ct)
    {
        var rows = new List<string[]> { table.Columns };
        rows.AddRange(table.Rows);
        if (format == "xlsx")
        {
            DataExporter.WriteExcel(path!, rows, ct, "Provider history");
            return;
        }
        WriteText(path, stdout, format, writer =>
        {
            if (format == "json")
                writer.WriteLine(JsonSerializer.Serialize(table.Rows.Select(row => table.Columns.Zip(row)
                    .ToDictionary(x => x.First, x => x.Second)), JsonOptions));
            else if (format == "csv")
                DataExporter.WriteCsv(writer, rows, ct);
            else
                writer.Write(RenderTable(rows.Select(row => row.Select(PrintableCell).ToArray()).ToList()));
        }, ct);
    }

    // Human-readable output is a single printable line per cell. Preserve structured export values.
    static string PrintableCell(string cell) =>
        new(cell.ReplaceLineEndings(" ").Select(c => char.IsControl(c) ? ' ' : c).ToArray());

    // A failed scheduled write must preserve the preceding file and leave the check pending.
    static void WriteText(string? path, TextWriter stdout, string format, Action<TextWriter> write, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (path is null)
        {
            write(stdout);
            stdout.Flush();
            return;
        }
        var destination = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var writer = new StreamWriter(temp, false, new UTF8Encoding(format == "csv")))
                write(writer);
            ct.ThrowIfCancellationRequested();
            File.Move(temp, destination, true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
