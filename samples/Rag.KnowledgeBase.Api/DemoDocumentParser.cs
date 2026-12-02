using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Aspros.Base.Framework.RAG.Abstractions;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace Rag.KnowledgeBase.Api;

public sealed class DemoDocumentParser : IDocumentParser
{
    private const int MaxExtractedCharacters = 2_000_000;
    private const int MaxPdfPages = 500;
    private const int MaxWordParagraphs = 100_000;
    private const int MaxExcelWorksheets = 50;
    private const int MaxExcelCells = 100_000;
    private const int MaxPackageEntries = 2_000;
    private const long MaxExpandedPackageBytes = 64 * 1024 * 1024;

    public async Task<ParsedDocument> ParseAsync(
        Stream content,
        string mediaType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        cancellationToken.ThrowIfCancellationRequested();

        return mediaType switch
        {
            "text/plain" => await ParseTextAsync(content, markdown: false, cancellationToken),
            "text/markdown" => await ParseTextAsync(content, markdown: true, cancellationToken),
            "application/pdf" => ParsePdf(content, cancellationToken),
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ParseWord(content, cancellationToken),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ParseExcel(content, cancellationToken),
            _ => throw new InvalidDataException($"Unsupported document media type: {mediaType}.")
        };
    }

    private static async Task<ParsedDocument> ParseTextAsync(Stream content, bool markdown, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(content,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        EnsureTextLimit(text.Length);

        var sections = new List<ParsedDocumentSection>();
        var current = new StringBuilder();
        string? currentHeading = null;
        var lineNumber = 0;
        var sectionStartLine = 1;
        var sectionEndLine = 0;

        foreach (var rawLine in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            cancellationToken.ThrowIfCancellationRequested();
            lineNumber++;
            var line = rawLine.Trim();
            if (line.Length == 0) continue;

            string? heading = null;
            if (markdown)
            {
                var match = Regex.Match(line, "^#{1,6}\\s+(.+)$");
                if (match.Success) heading = match.Groups[1].Value.Trim();
            }

            if (heading is not null)
            {
                Flush();
                currentHeading = heading;
                sectionStartLine = lineNumber;
                current.AppendLine(heading);
                sectionEndLine = lineNumber;
            }
            else
            {
                if (current.Length == 0) sectionStartLine = lineNumber;
                current.AppendLine(line);
                sectionEndLine = lineNumber;
            }
        }
        Flush();
        return new ParsedDocument(sections);

        void Flush()
        {
            var value = current.ToString().Trim();
            if (value.Length > 0)
                sections.Add(new ParsedDocumentSection(value, SectionTitle: currentHeading,
                    SourceLocation: $"lines:{sectionStartLine}-{sectionEndLine}"));
            current.Clear();
        }
    }

    private static ParsedDocument ParsePdf(Stream content, CancellationToken cancellationToken)
    {
        using var document = PdfDocument.Open(new NonClosingStream(content));
        if (document.NumberOfPages > MaxPdfPages)
            throw new InvalidDataException($"PDF exceeds the {MaxPdfPages}-page limit.");

        var sections = new List<ParsedDocumentSection>();
        var extractedCharacters = 0;
        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();
            // PdfPig's page.Text concatenates positioned text fragments. Rebuild
            // visual lines from words so adjacent lines never become one run-on sentence.
            var words = page.GetWords()
                .Where(word => !string.IsNullOrWhiteSpace(word.Text))
                .OrderByDescending(word => word.BoundingBox.Bottom)
                .ThenBy(word => word.BoundingBox.Left)
                .ToList();

            var lines = new List<(double Baseline, List<(double Left, string Text)> Words)>();
            foreach (var word in words)
            {
                var baseline = word.BoundingBox.Bottom;
                var lineIndex = lines.FindIndex(line => Math.Abs(line.Baseline - baseline) <= 2.0);
                if (lineIndex < 0)
                {
                    lines.Add((baseline, [(word.BoundingBox.Left, word.Text)]));
                }
                else
                {
                    lines[lineIndex].Words.Add((word.BoundingBox.Left, word.Text));
                }
            }

            var text = string.Join(
                Environment.NewLine,
                lines.OrderByDescending(line => line.Baseline)
                    .Select(line => string.Join(" ", line.Words.OrderBy(word => word.Left)
                        .Select(word => word.Text)))
            ).Trim();
            if (text.Length == 0) continue;
            extractedCharacters += text.Length;
            EnsureTextLimit(extractedCharacters);
            sections.Add(new ParsedDocumentSection(text, PageNumber: page.Number,
                SourceLocation: $"page:{page.Number}"));
        }
        if (sections.Count == 0)
            throw new InvalidDataException("The PDF contains no extractable text. Scanned PDFs require OCR, which is not supported.");
        return new ParsedDocument(sections);
    }

    private static ParsedDocument ParseWord(Stream content, CancellationToken cancellationToken)
    {
        ValidateOpenXmlPackage(content);
        content.Position = 0;
        using var word = WordprocessingDocument.Open(new NonClosingStream(content), false);
        var body = word.MainDocumentPart?.Document?.Body
            ?? throw new InvalidDataException("The DOCX package does not contain a main document body.");

        var sections = new List<ParsedDocumentSection>();
        var current = new StringBuilder();
        string? currentHeading = null;
        var paragraphCount = 0;
        var sectionStart = 1;
        var sectionEnd = 0;
        var extractedCharacters = 0;
        foreach (var paragraph in body.Descendants<Paragraph>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            paragraphCount++;
            if (paragraphCount > MaxWordParagraphs)
                throw new InvalidDataException($"DOCX exceeds the {MaxWordParagraphs}-paragraph limit.");

            var text = paragraph.InnerText.Trim();
            if (text.Length == 0) continue;
            var styleId = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
            var isHeading = styleId?.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) == true;
            if (isHeading)
            {
                Flush();
                currentHeading = text;
                sectionStart = paragraphCount;
            }
            else if (current.Length == 0)
            {
                sectionStart = paragraphCount;
            }
            current.AppendLine(text);
            sectionEnd = paragraphCount;
            extractedCharacters += text.Length;
            EnsureTextLimit(extractedCharacters);
        }
        Flush();
        if (sections.Count == 0) throw new InvalidDataException("The DOCX document contains no extractable text.");
        return new ParsedDocument(sections);

        void Flush()
        {
            var value = current.ToString().Trim();
            if (value.Length > 0)
                sections.Add(new ParsedDocumentSection(value, SectionTitle: currentHeading,
                    SourceLocation: $"paragraphs:{sectionStart}-{sectionEnd}"));
            current.Clear();
        }
    }

    private static ParsedDocument ParseExcel(Stream content, CancellationToken cancellationToken)
    {
        ValidateOpenXmlPackage(content);
        content.Position = 0;
        using var workbook = new XLWorkbook(new NonClosingStream(content));
        if (workbook.Worksheets.Count > MaxExcelWorksheets)
            throw new InvalidDataException($"XLSX exceeds the {MaxExcelWorksheets}-worksheet limit.");

        var sections = new List<ParsedDocumentSection>();
        var totalCells = 0;
        var totalCharacters = 0;
        foreach (var worksheet in workbook.Worksheets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var usedRange = worksheet.RangeUsed();
            if (usedRange is null) continue;
            var usedRows = worksheet.RowsUsed().ToList();
            if (usedRows.Count == 0) continue;
            var firstRow = usedRows[0].RowNumber();
            var lastRow = usedRows[^1].RowNumber();
            var rows = new StringBuilder();

            foreach (var row in usedRows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var values = new List<string>();
                foreach (var cell in row.CellsUsed())
                {
                    if (++totalCells > MaxExcelCells)
                        throw new InvalidDataException($"XLSX exceeds the {MaxExcelCells}-cell limit.");
                    // Never trigger formula recalculation during ingestion. Use the cached
                    // value from the workbook; ordinary cells retain their display formatting.
                    var value = (cell.HasFormula ? cell.CachedValue.ToString() : cell.GetFormattedString()).Trim();
                    if (value.Length > 0) values.Add($"{cell.Address.ColumnLetter}={value}");
                    totalCharacters += value.Length;
                    EnsureTextLimit(totalCharacters);
                }
                if (values.Count > 0) rows.AppendLine($"Row {row.RowNumber()}: {string.Join(" | ", values)}");
            }
            var sheetText = rows.ToString().Trim();
            if (sheetText.Length > 0)
                sections.Add(new ParsedDocumentSection(sheetText, SectionTitle: worksheet.Name,
                    SourceLocation: $"sheet:{worksheet.Name}!rows:{firstRow}-{lastRow}"));
        }
        if (sections.Count == 0) throw new InvalidDataException("The XLSX workbook contains no extractable cell values.");
        return new ParsedDocument(sections);
    }

    private static void ValidateOpenXmlPackage(Stream content)
    {
        if (!content.CanSeek) throw new InvalidDataException("DOCX/XLSX parsing requires a seekable document stream.");
        content.Position = 0;
        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count > MaxPackageEntries)
            throw new InvalidDataException($"Office package exceeds the {MaxPackageEntries}-entry limit.");
        long expandedBytes = 0;
        foreach (var entry in archive.Entries)
        {
            expandedBytes = checked(expandedBytes + entry.Length);
            if (expandedBytes > MaxExpandedPackageBytes)
                throw new InvalidDataException("Office package expands beyond the 64 MB safety limit.");
        }
        content.Position = 0;
    }

    private static void EnsureTextLimit(int characterCount)
    {
        if (characterCount > MaxExtractedCharacters)
            throw new InvalidDataException($"Extracted document text exceeds the {MaxExtractedCharacters}-character limit.");
    }

    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => inner.Read(buffer);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => inner.Write(buffer);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.WriteAsync(buffer, cancellationToken);
        protected override void Dispose(bool disposing) { }
    }
}
