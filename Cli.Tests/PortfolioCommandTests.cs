using System.Net;
using System.Text.Json;
using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Cli.Tests;

public class PortfolioCommandTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory().FullName;
    readonly StringWriter output = new();
    readonly StringWriter error = new();
    readonly Handler handler = new();

    async Task<int> Run(params string[] args)
    {
        using var http = new HttpClient(handler, false);
        return await CliCommand.RunPortfolioAsync(args, http, folder, output, error, CancellationToken.None);
    }

    [Theory]
    [InlineData("--watch --list Missing", 2)]
    [InlineData("--watch --list Favorites --since yesterday", 2)]
    [InlineData("--watch --list Favorites --fy 2022-2026", 2)]
    [InlineData("--watch --spin 143004812", 2)]
    [InlineData("--watch --list Favorites --max-ben 0", 2)]
    [InlineData("--watch --list Favorites --format xlsx", 2)]
    [InlineData("--spin 1", 1)]
    [InlineData("--provider a", 1)]
    [InlineData("--spin 143004812 --state CA --nationwide", 1)]
    [InlineData("--provider abc --fy 2026-2024", 1)]
    [InlineData("--provider abc --spin 143004812", 1)]
    [InlineData("--provider abc --csv --json", 1)]
    public async Task BadArgumentsDoNotFetch(string args, int code)
    {
        Assert.Equal(code, await Run(args.Split(' ')));
        Assert.Empty(handler.Urls);
        Assert.Empty(output.ToString());
    }

    PortfolioStore Setup()
    {
        var store = new PortfolioStore(folder);
        store.SaveEntry("favorites", new("144027", "District", ""));
        using var http = new HttpClient(handler, false);
        new CaliforniaDirectory(http, PortfolioPaths.Cache(folder)).Replace([], [], DateTimeOffset.UtcNow);
        store.SaveLive(new("144027", 2026, FilingForm.Form470), store.BeginObservation(), new([], DateTimeOffset.UtcNow.AddDays(-1), false));
        return store;
    }

    [Fact]
    public async Task WatchWritesOnceReplaysAndPreservesGuiState()
    {
        var store = Setup();
        var path = Path.Combine(folder, "out", "check.json");
        Assert.Equal(10, await Run("--watch", "--list", "Favorites", "--fy", "2026", "--format", "json", "--output", path));
        Assert.Empty(output.ToString());
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal("144027", json.RootElement[0].GetProperty("ben").GetString());
        var delivery = json.RootElement[0].GetProperty("deliveryId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(delivery));
        Assert.Equal(0, await Run("--watch", "--list", "Favorites", "--fy", "2026"));
        Assert.Empty(output.ToString());
        Assert.Single(store.UnreadChanges(new("144027", 2026, FilingForm.Form470)));
        Assert.Equal(10, await Run("--watch", "--list", "Favorites", "--fy", "2026", "--since", "2020-01-01", "--csv"));
        Assert.Contains("New certified Form 470", output.ToString());
        Assert.Contains(delivery, output.ToString());
    }

    [Fact]
    public async Task WatchAcceptsExplicitPrefixedListName()
    {
        var store = Setup();
        store.RemoveEntry("favorites", "144027");
        store.SaveEntry("favorites", new("143662", "Other district", ""));
        var list = store.CreateList("--Schools");
        store.SaveEntry(list.Id, new("144027", "Selected district", ""));
        Assert.Equal(10, await Run("--watch", "--list=--Schools", "--fy", "2026"));
        Assert.Contains("144027 | Selected district", output.ToString());
        Assert.Contains("New certified Form 470", output.ToString());
        Assert.DoesNotContain("143662", output.ToString());
        Assert.DoesNotContain(handler.Urls, u => u.Contains("143662"));
    }

    [Fact]
    public async Task WatchRejectsPartialResultsWithoutReplacingAnEarlierFile()
    {
        Setup();
        var path = Path.Combine(folder, "digest.txt");
        File.WriteAllText(path, "previous");
        handler.Fail = true;
        Assert.Equal(3, await Run("--watch", "--list", "Favorites", "--fy", "2026", "--output", path));
        Assert.Equal("previous", File.ReadAllText(path));
        Assert.Empty(output.ToString());
        handler.Fail = false;
        Assert.Equal(10, await Run("--watch", "--list", "Favorites", "--fy", "2026"));
        Assert.Contains("New certified Form 470", output.ToString());
        Assert.Single(output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task ProviderFiltersReturnFrnsWithCoverageAndNoSyntheticAmounts()
    {
        handler.Provider = true;
        Assert.Equal(0, await Run("--spin", "143004812", "--fy", "2026", "--service", "internal", "--status", "funded", "--json"));
        using var doc = JsonDocument.Parse(output.ToString());
        var row = Assert.Single(doc.RootElement.EnumerateArray());
        Assert.Equal("262", row.GetProperty("FRN").GetString());
        Assert.Equal("144027", row.GetProperty("BEN").GetString());
        Assert.Equal("", row.GetProperty("Requested funding").GetString());
        Assert.Contains("qdmp-ygft", row.GetProperty("Source").GetString());
        Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("Coverage UTC").GetString()));
        Assert.Equal(2, await Run("--spin", "143004812", "--fy", "2026", "--status", "denied"));
    }

    [Fact]
    public async Task AmbiguityReturnsCandidatesWithoutMergingHistory()
    {
        handler.Provider = true;
        Assert.Equal(0, await Run("--provider", "Example", "--nationwide", "--csv"));
        Assert.Contains("143004812", output.ToString());
        Assert.Contains("143004813", output.ToString());
        Assert.Contains("--spin", error.ToString());
        Assert.DoesNotContain(handler.Urls, u => u.Contains("count(*)") || u.Contains("state='CA'"));
        Assert.Contains(handler.Urls, u => u.Contains("$group=") && u.Contains("contains(upper(spin_name),'EXAMPLE')"));
    }

    [Fact]
    public async Task TextProviderOutputSanitizesControlCharacters()
    {
        handler.Provider = true;
        handler.ControlCharacterInName = true;
        Assert.Equal(0, await Run("--spin", "143004812", "--fy", "2026", "--service", "internal"));
        Assert.Contains("Sample District", output.ToString());
        Assert.DoesNotContain(output.ToString(), c => char.IsControl(c) && c is not ('\r' or '\n'));
    }

    sealed class Handler : HttpMessageHandler
    {
        public bool Fail { get; set; }
        public bool Provider { get; set; }
        public bool ControlCharacterInName { get; set; }
        public List<string> Urls { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.ToString());
            Urls.Add(url);
            if (Fail && url.Contains(UsacSources.FundingRequestDataset))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
            var hasRows = Provider || url.Contains(UsacSources.Form470Dataset);
            var body = url.Contains("/api/views/") ? """{"rowsUpdatedAt":123}""" :
                url.Contains("count(*)") ? Provider ? """[{"count":"2"}]""" : hasRows ? """[{"count":"1"}]""" : """[{"count":"0"}]""" :
                url.Contains("$group=") ? """[{"provider_spin":"143004812","spin_name":"Example"},{"provider_spin":"143004813","spin_name":"Example Ltd"}]""" :
                Provider ? JsonSerializer.Serialize(new[] { "Internal Connections", "Data Transmission and Internet Access" }.Select((service, i) => new
                {
                    application_number = "261",
                    funding_request_number = (262 + i).ToString(),
                    billed_entity_number = "144027",
                    billed_entity_name = ControlCharacterInName ? "Sample\u0007District" : "Sample District",
                    billed_entity_state = "CA",
                    form_version = "Current",
                    provider_spin = "143004812",
                    funding_year = "2026",
                    filing_status = "Funded",
                    service_type = service
                })) :
                hasRows ? """[{"application_number":"47001","billed_entity_number":"144027","form_version":"Current","fcc_form_470_status":"Certified"}]""" : "[]";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    public void Dispose()
    {
        handler.Dispose();
        Directory.Delete(folder, true);
    }
}
