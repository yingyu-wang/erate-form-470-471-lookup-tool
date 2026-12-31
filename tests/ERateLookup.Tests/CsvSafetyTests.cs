using ERateLookup.Core;
using Xunit;

namespace ERateLookup.Tests;

public class CsvSafetyTests
{
    [Theory]
    [InlineData("=1+1")]
    [InlineData("\n=1+1")]
    [InlineData(" \t=1+1")]
    [InlineData("\uFEFF=1+1")]
    public void FormulaLikeTextIsNeutralizedWithoutDiscardingOriginalText(string value)
    {
        using var output = new StringWriter();
        DataExporter.WriteCsv(output, [[value]]);
        Assert.StartsWith("\"'" + value, output.ToString());
    }

    [Fact]
    public void InterruptedCsvWriteDoesNotReplacePreviousExport()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName, "previous.csv");
            File.WriteAllText(path, "previous");
            using var cts = new CancellationTokenSource();
            IEnumerable<string[]> Rows()
            {
                yield return ["first"];
                cts.Cancel();
                yield return ["second"];
            }
            Assert.Throws<OperationCanceledException>(() => DataExporter.WriteCsvAtomic(path, Rows(), cts.Token));
            Assert.Equal("previous", File.ReadAllText(path));
            Assert.Single(Directory.GetFiles(dir.FullName));
        }
        finally { dir.Delete(true); }
    }
}
