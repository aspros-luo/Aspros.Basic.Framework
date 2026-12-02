using System.Text;
using Aspros.Base.Framework.RAG.Abstractions;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Rag.KnowledgeBase.Api;
using Xunit;
using WordDocument = DocumentFormat.OpenXml.Wordprocessing.Document;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class DemoDocumentParserTests
{
    private readonly DemoDocumentParser _parser = new();

    [Fact]
    public async Task ParseText_PreservesTextAndLineLocation()
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("First paragraph.\n\nSecond paragraph."));
        var parsed = await _parser.ParseAsync(stream, "text/plain");

        Assert.Contains("First paragraph.", parsed.Sections[0].Content);
        Assert.Contains("Second paragraph.", parsed.Sections[0].Content);
        Assert.StartsWith("lines:", parsed.Sections[0].SourceLocation);
    }

    [Fact]
    public async Task ParseMarkdown_PreservesHeadingAsSectionTitle()
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("# Architecture\nRAG core stores canonical chunks."));
        var parsed = await _parser.ParseAsync(stream, "text/markdown");

        Assert.Equal("Architecture", parsed.Sections[0].SectionTitle);
        Assert.Contains("RAG core stores canonical chunks.", parsed.Sections[0].Content);
    }

    [Fact]
    public async Task ParsePdf_PreservesPageNumber()
    {
        await using var stream = CreatePdf("PDF extraction marker");
        var parsed = await _parser.ParseAsync(stream, "application/pdf");

        Assert.Single(parsed.Sections);
        Assert.Equal(1, parsed.Sections[0].PageNumber);
        Assert.Contains("PDF extraction marker", parsed.Sections[0].Content);
    }

    [Fact]
    public async Task ParseDocx_PreservesHeadingAndParagraphLocation()
    {
        await using var stream = CreateDocx();
        var parsed = await _parser.ParseAsync(stream,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document");

        Assert.Contains(parsed.Sections, section => section.SectionTitle == "Architecture");
        Assert.Contains(parsed.Sections, section => section.Content.Contains("Canonical chunk text", StringComparison.Ordinal));
        Assert.All(parsed.Sections, section => Assert.StartsWith("paragraphs:", section.SourceLocation));
    }

    [Fact]
    public async Task ParseXlsx_PreservesWorksheetAndRowLocation()
    {
        await using var stream = CreateXlsx();
        var parsed = await _parser.ParseAsync(stream,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

        Assert.Single(parsed.Sections);
        Assert.Equal("Products", parsed.Sections[0].SectionTitle);
        Assert.Contains("SKU-001", parsed.Sections[0].Content);
        Assert.DoesNotContain("C=3", parsed.Sections[0].Content);
        Assert.Contains("rows:", parsed.Sections[0].SourceLocation);
    }

    [Fact]
    public async Task ParseScannedOrTextlessPdf_FailsInsteadOfPretendingItWasIndexed()
    {
        await using var stream = CreatePdf(string.Empty);
        await Assert.ThrowsAsync<InvalidDataException>(() => _parser.ParseAsync(stream, "application/pdf"));
    }

    [Fact]
    public async Task ParseCorruptOfficePackage_FailsClearly()
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not an OpenXML package"));
        await Assert.ThrowsAsync<InvalidDataException>(() => _parser.ParseAsync(stream,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document"));
    }

    [Fact]
    public void Chunker_CarriesPageAndSectionMetadata()
    {
        var chunks = DemoDocumentChunker.Create(new ParsedDocument([
            new ParsedDocumentSection("Text on page one.", 1, "Intro", "page:1")
        ]));

        Assert.Single(chunks);
        Assert.Equal(1, chunks[0].PageNumber);
        Assert.Equal("Intro", chunks[0].SectionTitle);
        Assert.Equal("page:1", chunks[0].SourceLocation);
    }

    private static MemoryStream CreateDocx()
    {
        var stream = new MemoryStream();
        using (var word = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = word.AddMainDocumentPart();
            main.Document = new WordDocument(new Body(
                new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
                    new Run(new Text("Architecture"))),
                new Paragraph(new Run(new Text("Canonical chunk text is stored in SQL.")))));
            main.Document.Save();
        }
        stream.Position = 0;
        return stream;
    }

    private static MemoryStream CreateXlsx()
    {
        var stream = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.Worksheets.Add("Products");
            sheet.Cell(1, 1).Value = "SKU";
            sheet.Cell(1, 2).Value = "Name";
            sheet.Cell(2, 1).Value = "SKU-001";
            sheet.Cell(2, 2).Value = "Coffee grinder";
            sheet.Cell(2, 3).FormulaA1 = "1+2";
            workbook.SaveAs(stream);
        }
        stream.Position = 0;
        return stream;
    }

    private static MemoryStream CreatePdf(string text)
    {
        var streamText = $"BT /F1 12 Tf 20 80 Td ({text}) Tj ET";
        var streamLength = Encoding.ASCII.GetByteCount(streamText);
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 144] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {streamLength} >>\nstream\n{streamText}\nendstream"
        };
        var builder = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int> { 0 };
        for (var index = 0; index < objects.Length; index++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(builder.ToString()));
            builder.Append($"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }
        var xrefOffset = Encoding.ASCII.GetByteCount(builder.ToString());
        builder.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) builder.Append($"{offset:D10} 00000 n \n");
        builder.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF");
        return new MemoryStream(Encoding.ASCII.GetBytes(builder.ToString()));
    }
}
