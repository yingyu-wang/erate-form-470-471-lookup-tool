using ERateLookup.Core;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ERateLookup.Tests;

public sealed class DistrictSearchTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory().FullName;
    readonly HttpClient http = new();
    readonly CaliforniaDirectory directory;

    public DistrictSearchTests()
    {
        directory = new CaliforniaDirectory(http, folder);
        directory.Replace([
            District("143662", "San Diego City Unif Sch Dist"),
            District("143636", "San Dieguito Un High Sch Dist"),
            District("143618", "Chula Vista Elem School Dist"),
            District("143619", "Sweetwater Un High Sch Dist"),
            District("143696", "Central Union High School Dist"),
            new DirectoryRow { Number = "501", Name = "County Library", State = "CA", Type = "Library System" },
            new DirectoryRow { Number = "500", Name = "100%_Library", State = "CA", Type = "Library System" }
        ], [], DateTimeOffset.UtcNow);
    }

    static DirectoryRow District(string ben, string name) =>
        new() { Number = ben, Name = name, State = "CA", Type = "School District" };

    [Theory]
    [InlineData("SDUSD", "143662")]
    [InlineData(" s.d.u.s.d. ", "143662")]
    [InlineData("San Diego USD", "143662")]
    [InlineData("San Diego Unified", "143662")]
    [InlineData("San Diego Unified School District", "143662")]
    [InlineData("unified diego san", "143662")]
    [InlineData("San Diego City Unif Sch Dist", "143662")]
    [InlineData("CVESD", "143618")]
    [InlineData("Chula Vista Elementary", "143618")]
    [InlineData("Sweetwater UHSD", "143619")]
    [InlineData("SUHSD", "143619")]
    [InlineData("143662", "143662")]
    [InlineData("Central HSD", "143696")]
    public void ReturnsPublishedBen(string query, string ben)
    {
        Assert.Equal(ben, Assert.Single(directory.Search(query)).Ben);
    }

    [Fact]
    public void WildcardCharactersMatchOnlyLiteralText()
    {
        var matches = directory.Search("%_");
        Assert.DoesNotContain(matches, e => e.Ben == "501");
        Assert.Equal("500", Assert.Single(matches).Ben);
    }

    [Theory]
    [InlineData("SDUSD")]
    [InlineData("143662")]
    public void MissingCachedLocationKeepsTheDistrictSearchable(string query)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, "cache.sqlite3"),
            Pooling = false
        };
        using (var db = new SqliteConnection(connection.ToString()))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "UPDATE entities SET city=NULL, state=NULL WHERE number='143662'";
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        var match = Assert.Single(directory.Search(query));
        Assert.Equal("143662", match.Ben);
        Assert.Equal("", match.City);
        Assert.Equal("", match.State);
    }

    [Fact]
    public void DoesNotGuessOrExpandNumericPrefixes()
    {
        Assert.Empty(directory.Search("14366"));
        Assert.Empty(directory.Search("   "));
        Assert.Empty(directory.Search("San Vista Unified"));
        Assert.Contains("San Diego City Unif Sch Dist", Assert.Single(directory.Search("SDUSD")).Name);
    }

    [Fact]
    public void KeepsAmbiguousInitialsAndRanksBeforeCapping()
    {
        var entries = Enumerable.Range(1, 20).Select(i => District(i.ToString(), $"AAA SDUSD {i}")).ToList();
        entries.Add(District("100", "South Delta Unified School District"));
        entries.Add(District("101", "San Diego City Unif Sch Dist"));
        directory.Replace(entries, [], DateTimeOffset.UtcNow);
        var matches = directory.Search("SDUSD");
        Assert.Equal(15, matches.Count);
        Assert.Equal(new[] { "101", "100" }, matches.Take(2).Select(e => e.Ben).ToArray());
        Assert.Equal(15, matches.Select(e => e.Ben).Distinct().Count());
    }

    public void Dispose()
    {
        http.Dispose();
        Directory.Delete(folder, true);
    }
}
