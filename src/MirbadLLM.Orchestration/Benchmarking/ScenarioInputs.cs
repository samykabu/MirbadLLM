using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed record ScenarioInput(Guid Id, string Name, string Mode, string Selection);
public sealed record PreparedInput(string? Text, string? ImageUrl);
public sealed record ScenarioInputData(byte[] Original, PreparedInput Prepared);
public sealed record AnswerCheck(string Field, bool Passed);

public static class ScenarioInputs
{
    private static readonly string[] PdfTextArgs = ["-layout", "-enc", "UTF-8"];
    public const int MaxBytes = 4 * 1024 * 1024;
    public static bool ValidName(string name) => name.Length is > 0 and <= 96 && char.IsLetterOrDigit(name[0]) &&
        !name.EndsWith('.') && !name.EndsWith(' ') && !name.Contains("..", StringComparison.Ordinal) &&
        name.All(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' or ' ') && ScenarioPublication.ValidName(string.Concat(name.Select(c => c > 127 || c == ' ' ? 'x' : c)));
    public static bool RequiresVision(ScenarioInput input) => input.Mode is "image" or "pdf-image";
    public static DeploymentProbeTask? VisionProbe(ScenarioInput input) => input.Mode switch
    {
        "pdf-image" => DeploymentProbeTask.Vision,
        "image" when Path.GetExtension(input.Name).Equals(".png", StringComparison.OrdinalIgnoreCase) => DeploymentProbeTask.Vision,
        "image" when Path.GetExtension(input.Name).Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
            Path.GetExtension(input.Name).Equals(".jpeg", StringComparison.OrdinalIgnoreCase) => DeploymentProbeTask.VisionJpeg,
        _ => null,
    };
    public static bool SupportsVisionInputs(IEnumerable<ScenarioInput> inputs, IReadOnlyList<DeploymentProbeEvidence> evidence, bool configured) =>
        inputs.Where(RequiresVision).All(input => VisionProbe(input) is { } task
            ? DeploymentProbeEvidence.OffersVisionFormat(evidence, task, configured)
            : DeploymentProbeEvidence.OffersVision(evidence, configured));
    public static bool Supports(ModelDefinition model) => ModelCapabilities.ScenarioChat(model);

    public static void ValidateExpected(string? expected)
    {
        if (string.IsNullOrWhiteSpace(expected)) return;
        if (expected.Length > 4096 || JsonNode.Parse(expected) is not JsonObject obj || obj.Count is < 1 or > 32 ||
            obj.Any(k => string.IsNullOrWhiteSpace(k.Key) || k.Key.Length > 80))
            throw new ArgumentException("Enter a JSON object with 1–32 named expected fields (up to 4096 characters).");
    }

    public static IReadOnlyList<AnswerCheck>? Check(string? expected, string output)
    {
        if (string.IsNullOrWhiteSpace(expected)) return null;
        var fields = JsonNode.Parse(expected)!.AsObject();
        try
        {
            var actual = JsonNode.Parse(output) as JsonObject;
            return fields.Select(f => new AnswerCheck(f.Key, actual is not null && actual.TryGetPropertyValue(f.Key, out var value) &&
                JsonNode.DeepEquals(f.Value, value))).ToList();
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return fields.Select(f => new AnswerCheck(f.Key, false)).ToList();
        }
    }

    public static async Task<PreparedInput> PrepareAsync(string name, byte[] bytes, string mode, string selection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (!ValidName(name) || bytes.Length is 0 or > MaxBytes || selection.Length > 150)
            throw new ArgumentException("Use a portable filename and a nonempty file up to 4 MiB.");
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (mode == "image")
        {
            var mime = ext switch
            {
                ".png" when bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) => "image/png",
                ".jpg" or ".jpeg" when bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 }) => "image/jpeg",
                ".webp" when bytes.AsSpan().StartsWith("RIFF"u8) && bytes.Length >= 12 && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8) => "image/webp",
                _ => throw new ArgumentException("Choose a PNG, JPEG or WebP image.")
            };
            return Image(mime, bytes);
        }
        if (ext == ".pdf" && mode is "pdf-image" or "pdf-text")
        {
            if (!bytes.AsSpan().StartsWith("%PDF-"u8) || !int.TryParse(selection, CultureInfo.InvariantCulture, out var page) || page is < 1 or > 10000)
                throw new ArgumentException("Choose a PDF and a page number from 1 to 10000.");
            return await PdfAsync(bytes, mode, page, ct).ConfigureAwait(false);
        }
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        if (zip.Entries.Count > 2048 || zip.Entries.Sum(e => e.Length) > 24 * 1024 * 1024)
            throw new InvalidDataException("Office document exceeds the expanded size limit.");
        if (ext == ".docx" && mode == "document")
        {
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var body = Part(zip, "word/document.xml").Descendants(w + "body").FirstOrDefault() ?? throw new InvalidDataException("Missing Word document body.");
            string Line(XElement e) => string.Concat(e.Descendants(w + "t").Select(t => t.Value));
            return Plain(string.Join("\n", body.Elements().SelectMany(e => e.Name == w + "tbl"
                ? e.Elements(w + "tr").Select(row => string.Join("\t", row.Elements(w + "tc").Select(Line))) : [Line(e)])));
        }
        if (ext == ".xlsx" && mode == "worksheet") return Worksheet(zip, selection);
        throw new ArgumentException("Unsupported document format.");
    }

    private static PreparedInput Image(string mime, byte[] bytes) => new(null, $"data:{mime};base64,{Convert.ToBase64String(bytes)}");
    private static PreparedInput Plain(string text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 120000
        ? new(text, null) : throw new InvalidDataException("No readable text or too much text. Select a smaller range or render the PDF page.");

    private static XDocument Part(ZipArchive zip, string name)
    {
        using var stream = (zip.GetEntry(name) ?? throw new InvalidDataException("Missing Office document part.")).Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 12000000 });
        return XDocument.Load(reader);
    }

    private static (int Col, int Row) Cell(string address)
    {
        var match = System.Text.RegularExpressions.Regex.Match(address, @"^([A-Z]{1,3})([1-9][0-9]{0,6})$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        if (!match.Success) throw new InvalidDataException("Use an Excel range such as Sheet1!A1:D20.");
        int col = match.Groups[1].Value.Aggregate(0, (n, c) => n * 26 + c - 'A' + 1);
        return (col, int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    private static PreparedInput Worksheet(ZipArchive zip, string selection)
    {
        XNamespace x = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        int pos = selection.LastIndexOf('!');
        if (pos <= 0) throw new InvalidDataException("Enter a worksheet and range, for example Sheet1!A1:D20.");
        var bounds = selection[(pos + 1)..].ToUpperInvariant().Split(':');
        if (bounds.Length > 2) throw new InvalidDataException("Invalid cell range.");
        var start = Cell(bounds[0]); var end = Cell(bounds[^1]);
        if (start.Row > end.Row || start.Col > end.Col || ((long)end.Row - start.Row + 1) * (end.Col - start.Col + 1) > 4096)
            throw new InvalidDataException("Select up to 4096 cells.");
        var sheet = Part(zip, "xl/workbook.xml").Descendants(x + "sheet").FirstOrDefault(s => (string?)s.Attribute("name") == selection[..pos])
            ?? throw new InvalidDataException("Worksheet not found.");
        var id = (string?)sheet.Attribute(XName.Get("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships"));
        var rel = Part(zip, "xl/_rels/workbook.xml.rels").Root?.Elements().FirstOrDefault(e => (string?)e.Attribute("Id") == id);
        if ((string?)rel?.Attribute("Target") is not string target || target.Contains("..", StringComparison.Ordinal) || rel.Attribute("TargetMode") is not null)
            throw new InvalidDataException("Unsupported worksheet target.");
        var path = target.StartsWith('/') ? target[1..] : "xl/" + target;
        var strings = zip.GetEntry("xl/sharedStrings.xml") is null ? [] :
            Part(zip, "xl/sharedStrings.xml").Descendants(x + "si").Select(si => string.Concat(si.Descendants(x + "t").Select(t => t.Value))).ToArray();
        var lines = new List<string>();
        foreach (var c in Part(zip, path).Descendants(x + "c"))
        {
            var address = (string?)c.Attribute("r") ?? throw new InvalidDataException("Missing cell address.");
            var p = Cell(address);
            if (p.Col < start.Col || p.Col > end.Col || p.Row < start.Row || p.Row > end.Row) continue;
            var value = c.Element(x + "v")?.Value;
            value = (string?)c.Attribute("t") switch
            {
                "s" => int.TryParse(value, CultureInfo.InvariantCulture, out var i) && i >= 0 && i < strings.Length ? strings[i] : throw new InvalidDataException("Invalid shared string."),
                "inlineStr" => string.Concat(c.Descendants(x + "t").Select(t => t.Value)),
                _ => value ?? c.Element(x + "f")?.Value
            };
            if (value is not null) lines.Add($"{address}\t{value}");
        }
        return Plain(string.Join("\n", lines));
    }

    private static async Task<PreparedInput> PdfAsync(byte[] bytes, string mode, int page, CancellationToken ct)
    {
        var dir = Directory.CreateTempSubdirectory("mirbad-pdf-");
        try
        {
            string input = Path.Combine(dir.FullName, "input.pdf"), output = Path.Combine(dir.FullName, "page");
            await File.WriteAllBytesAsync(input, bytes, ct).ConfigureAwait(false);
            bool render = mode == "pdf-image";
            var info = new ProcessStartInfo(render ? "pdftoppm" : "pdftotext") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            string number = page.ToString(CultureInfo.InvariantCulture);
            foreach (string arg in new[] { "-f", number, "-l", number }.Concat(render ? ["-scale-to", "1600", "-singlefile", "-png"] : PdfTextArgs).Append(input).Append(output))
                info.ArgumentList.Add(arg);
            using var process = Process.Start(info) ?? throw new IOException("Could not start Poppler.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
            try { await Task.WhenAll(process.WaitForExitAsync(timeout.Token), errors).ConfigureAwait(false); }
            catch (OperationCanceledException) { if (!process.HasExited) process.Kill(true); process.WaitForExit(); ct.ThrowIfCancellationRequested(); throw new IOException("PDF processing timed out."); }
            if (process.ExitCode != 0) throw new InvalidDataException("Cannot read this PDF page. Check the page number and password protection.");
            if (render) output += ".png";
            if (new FileInfo(output).Length > MaxBytes) throw new InvalidDataException("PDF page is too large.");
            return render ? Image("image/png", await File.ReadAllBytesAsync(output, ct).ConfigureAwait(false)) : Plain(await File.ReadAllTextAsync(output, ct).ConfigureAwait(false));
        }
        catch (System.ComponentModel.Win32Exception ex) { throw new IOException("PDF inputs need Poppler (pdftotext and pdftoppm) on the console host.", ex); }
        finally { dir.Delete(true); }
    }
}

public sealed partial class BenchmarkStore
{
    public async Task<ScenarioInputData> ReadInputAsync(ScenarioInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var file = File.OpenRead(Path.Combine(_root, "scenario-inputs", input.Id.ToString("N") + ".json"));
        return await JsonSerializer.DeserializeAsync<ScenarioInputData>(file, JsonOptions, ct).ConfigureAwait(false) ?? throw new InvalidDataException("Missing scenario input.");
    }
}
