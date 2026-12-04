using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class ScenarioInputTests
{
    private static byte[] Office(params (string Name, string Xml)[] parts)
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
            foreach (var part in parts)
            {
                using var writer = new StreamWriter(zip.CreateEntry(part.Name).Open());
                writer.Write(part.Xml);
            }
        return bytes.ToArray();
    }

    [Fact]
    public async Task WordTableIsKeptAndPublicInputNeedsConsent()
    {
        var ct = TestContext.Current.CancellationToken;
        var bytes = Office(("word/document.xml", """<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>Invoice</w:t></w:r></w:p><w:tbl><w:tr><w:tc><w:p><w:r><w:t>A17</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>120</w:t></w:r></w:p></w:tc></w:tr></w:tbl></w:body></w:document>"""));
        var input = new ScenarioInput(Guid.NewGuid(), "Private invoice.docx", "document", "");
        var prepared = await ScenarioInputs.PrepareAsync(input.Name, bytes, input.Mode, input.Selection, ct);
        Assert.Equal("Invoice\nA17\t120", prepared.Text);
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = root.FullName }));
            var expected = """{"answer":"A17","other":null}""";
            var revision = await store.SaveRevisionAsync(null, "Invoice", "Read an invoice", "Return JSON", [input], expected,
                new Dictionary<Guid, ScenarioInputData> { { input.Id, new(bytes, prepared) } }, ct);
            var saved = Assert.Single((await store.ScenarioRevisionsAsync(ct)).Single().Inputs!);
            Assert.Equal(bytes, (await store.ReadInputAsync(saved, ct)).Original);
            var checks = ScenarioInputs.Check(expected, """{"answer":"A17"}""");
            Assert.Collection(checks!, c => Assert.True(c.Passed), c => Assert.False(c.Passed));
            Assert.All(ScenarioInputs.Check(expected, "bad json")!, c => Assert.False(c.Passed));
            var trial = new ScenarioTrial(4096, 1, new(1, 0.1, 10, 5, "private answer"), null, Checks: checks);
            var now = DateTimeOffset.UtcNow;
            var run = new ScenarioExecution(Guid.NewGuid(), revision, new ModelDefinition { Id = "id", ServedName = "Inkling", ModelPath = "m" }, now, [trial], "Completed", now);
            var json = ScenarioPublication.Preview(run, trial, false, false);
            Assert.DoesNotContain("A17", json);
            Assert.DoesNotContain(input.Name, json);
            Assert.DoesNotContain("private answer", json);
            Assert.Contains("\"correctFields\":1", json.Replace(" ", "", StringComparison.Ordinal));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task WorkbookUsesSelectedRangeAndSharedStrings()
    {
        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var bytes = Office(("xl/workbook.xml", $"""<workbook xmlns="{ns}" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Sales" r:id="s"/></sheets></workbook>"""),
            ("xl/_rels/workbook.xml.rels", """<Relationships><Relationship Id="s" Target="worksheets/sheet1.xml"/></Relationships>"""),
            ("xl/sharedStrings.xml", $"""<sst xmlns="{ns}"><si><t>Invoice</t></si></sst>"""),
            ("xl/worksheets/sheet1.xml", $"""<worksheet xmlns="{ns}"><sheetData><row><c r="A1" t="s"><v>0</v></c><c r="B1"><v>42.50</v></c><c r="C1"><v>987</v></c></row></sheetData></worksheet>"""));
        var ct = TestContext.Current.CancellationToken;
        var input = await ScenarioInputs.PrepareAsync("report.xlsx", bytes, "worksheet", "Sales!A1:B1", ct);
        Assert.Equal("A1\tInvoice\nB1\t42.50", input.Text);
        await Assert.ThrowsAsync<InvalidDataException>(() => ScenarioInputs.PrepareAsync("report.xlsx", bytes, "worksheet", "Missing!A1:B1", ct));
        await Assert.ThrowsAsync<ArgumentException>(() => ScenarioInputs.PrepareAsync("../report.xlsx", bytes, "worksheet", "Sales!A1", ct));
    }
}
