using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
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
    public async Task ParseMarkdown_SectionSourceRangesDoNotOverlap()
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            "# First Section\nFirst section content.\n\n## Second Section\nSecond section content."));
        var parsed = await _parser.ParseAsync(stream, "text/markdown");

        Assert.Equal(2, parsed.Sections.Count);
        Assert.Equal("lines:1-2", parsed.Sections[0].SourceLocation);
        Assert.Equal("lines:4-5", parsed.Sections[1].SourceLocation);
        Assert.Equal("First Section", parsed.Sections[0].SectionTitle);
        Assert.Equal("Second Section", parsed.Sections[1].SectionTitle);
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
    public async Task ParsePdf_PreservesWordAndLineSeparators()
    {
        await using var stream = CreatePdf(
            "M2 PDF Acceptance",
            "The unique phrase is golden meadow 486.",
            "This document validates PDF text and page extraction.");
        var parsed = await _parser.ParseAsync(stream, "application/pdf");

        Assert.Single(parsed.Sections);
        Assert.Contains("M2 PDF Acceptance" + Environment.NewLine
            + "The unique phrase is golden meadow 486." + Environment.NewLine
            + "This document validates PDF text and page extraction.", parsed.Sections[0].Content);
    }

    [Fact]
    public async Task ParseDocx_PreservesHeadingAndParagraphLocation()
    {
        await using var stream = CreateDocx();
        var parsed = await _parser.ParseAsync(stream,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document");

        Assert.Equal(2, parsed.Sections.Count);
        Assert.Equal("Architecture", parsed.Sections[0].SectionTitle);
        Assert.Equal("paragraphs:1-2", parsed.Sections[0].SourceLocation);
        Assert.Equal("Details", parsed.Sections[1].SectionTitle);
        Assert.Equal("paragraphs:3-4", parsed.Sections[1].SourceLocation);
        Assert.Contains("Canonical chunk text", parsed.Sections[0].Content);
        Assert.Contains("Additional detail", parsed.Sections[1].Content);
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
                new Paragraph(new Run(new Text("Canonical chunk text is stored in SQL."))),
                new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }),
                    new Run(new Text("Details"))),
                new Paragraph(new Run(new Text("Additional detail is preserved.")))));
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

    private static MemoryStream CreatePdf(params string[] lines)
    {
        var streamBuilder = new StringBuilder("BT /F1 12 Tf 20 100 Td ");
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0) streamBuilder.Append("0 -20 Td ");
            var escaped = lines[index].Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("(", "\\(", StringComparison.Ordinal)
                .Replace(")", "\\)", StringComparison.Ordinal);
            streamBuilder.Append($"({escaped}) Tj ");
        }
        streamBuilder.Append("ET");
        var streamText = streamBuilder.ToString();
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


public sealed class DemoDocumentUploadLimitsTests
{
    [Fact]
    public void Apply_SetsRequestBodyLimitToFileLimitPlusMultipartOverhead()
    {
        var context = new DefaultHttpContext();
        var feature = new TestMaxRequestBodySizeFeature();
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);

        DemoDocumentUploadLimits.Apply(context.Request);

        Assert.Equal(10 * 1024 * 1024 + 64 * 1024, feature.MaxRequestBodySize);
    }

    [Fact]
    public void Apply_DoesNotChangeLimitAfterRequestBodyHasStarted()
    {
        var context = new DefaultHttpContext();
        var feature = new TestMaxRequestBodySizeFeature
        {
            IsReadOnly = true,
            MaxRequestBodySize = 1234
        };
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);

        DemoDocumentUploadLimits.Apply(context.Request);

        Assert.Equal(1234, feature.MaxRequestBodySize);
    }

    private sealed class TestMaxRequestBodySizeFeature : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly { get; set; }
        public long? MaxRequestBodySize { get; set; }
    }
}
