using System.Globalization;
using System.IO;
using System.Text;

namespace RefineryLab.Desktop;

public static class SamplePdfReport
{
    public static byte[] Create(SampleRecord sample, SampleCustodyRecord? custody, LabOperationsData operations)
    {
        var lines = new List<(string Text, int Size)>
        {
            ($"RefineryLab - Sample report - {sample.SampleId}", 17),
            ($"Generated {DateTime.Now:yyyy-MM-dd HH:mm} local time", 9),
            ("DRAFT QUALITY REVIEW - NOT A PRODUCT RELEASE CERTIFICATE", 10),
            ("", 9),
            ("SAMPLE DETAILS", 11),
            ($"Sample ID: {sample.SampleId}", 9),
            ($"Type: {SampleTypes.NameOf(sample.TypeId)}", 9),
            ($"Source / stream: {sample.Source}", 9),
            ($"Purpose: {sample.Purpose}", 9),
            ($"Collected: {sample.CollectedAt:yyyy-MM-dd}", 9),
            ($"Analyst: {sample.Analyst}", 9),
            ($"Overall screening status: {DecisionEngine.StateLabel(DecisionEngine.GetSampleState(sample))}", 9),
            ($"Specification source: {sample.SpecificationProfileName} | {sample.SpecificationReference} | Revision {sample.SpecificationRevision}", 9),
            ($"Intake notes: {sample.Notes}", 9),
            ("", 9),
            ("CHAIN OF CUSTODY", 11)
        };

        if (custody is null) lines.Add(("No custody record is attached to this sample.", 9));
        else
        {
            lines.Add(($"Received: {custody.ReceivedAt:yyyy-MM-dd HH:mm} by {custody.ReceivedBy}", 9));
            lines.Add(($"Container: {custody.ContainerCondition} | Seal: {custody.SealCondition}", 9));
            lines.Add(($"Storage: {custody.StorageCondition} | Location: {custody.StorageLocation}", 9));
            foreach (var custodyEvent in custody.Events.OrderBy(x => x.At))
                lines.Add(($"{custodyEvent.At:yyyy-MM-dd HH:mm} | {custodyEvent.Actor} | {custodyEvent.Action} | {custodyEvent.FromLocation} -> {custodyEvent.ToLocation} | {custodyEvent.Condition} | {custodyEvent.Notes}", 8));
        }

        lines.Add(("", 9));
        lines.Add(("RECORDED TEST RESULTS", 11));
        foreach (var entry in sample.Tests)
        {
            var test = TestCatalog.Get(entry.TestId);
            lines.Add(($"{test.Name} - {test.Method} | Revision: {entry.MethodRevision} | Instrument: {entry.InstrumentId}", 9));
            lines.Add(($"Performed by: {entry.Performer} | Completed: {entry.CompletedAt?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "Not complete"}", 8));
            foreach (var field in test.Fields)
            {
                entry.Results.TryGetValue(field.Key, out var result);
                entry.Specifications.TryGetValue(field.Key, out var range);
                var resultText = result?.ToString("G", CultureInfo.InvariantCulture) ?? "Not entered";
                var limits = range is null ? "No entered limits" : $"{range.Minimum?.ToString("G", CultureInfo.InvariantCulture) ?? "-inf"} to {range.Maximum?.ToString("G", CultureInfo.InvariantCulture) ?? "+inf"}";
                lines.Add(($"  {field.Label}: {resultText} {field.Unit} | Limits: {limits} | Status: {DecisionEngine.StateLabel(DecisionEngine.GetTestState(entry))}", 8));
            }
            if (!string.IsNullOrWhiteSpace(entry.Notes)) lines.Add(($"  Notes: {entry.Notes}", 8));
        }

        lines.Add(("", 9));
        lines.Add(("PEER REVIEW", 11));
        lines.Add((sample.PeerReviewedAt is null ? "Review status: Not peer reviewed" : $"Review status: Recorded by {sample.PeerReviewer} on {sample.PeerReviewedAt:yyyy-MM-dd HH:mm}", 9));
        lines.Add(($"Review notes: {sample.PeerReviewNotes}", 9));
        lines.Add(("The peer-review entry records a review step; it is not an authenticated signature or product-release authorization.", 8));

        lines.Add(("", 9));
        lines.Add(("AUDIT TRAIL", 11));
        var audit = operations.AuditTrail.Where(x => x.SampleKey == sample.Key).TakeLast(30).ToList();
        if (audit.Count == 0) lines.Add(("No application audit events are recorded for this sample.", 8));
        foreach (var item in audit)
            lines.Add(($"{item.AtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} | {item.Actor} | {item.Action} | {item.Field} | {item.PreviousValue} -> {item.NewValue}", 7));

        lines.Add(("", 9));
        lines.Add(("LIMITATIONS", 11));
        lines.Add(("This report summarizes locally entered data. Verify applicable methods, units, specification revisions, instrument status, and QC records. It is not an accredited certificate, validated LIMS output, process-control instruction, or product-release approval.", 8));

        var wrapped = lines.SelectMany(line => Wrap(line.Text, line.Size, 105).Select(text => (text, line.Size))).ToList();
        const int linesPerPage = 50;
        var pages = Enumerable.Range(0, Math.Max(1, (wrapped.Count + linesPerPage - 1) / linesPerPage))
            .Select(index => wrapped.Skip(index * linesPerPage).Take(linesPerPage).ToList()).ToList();
        return BuildPdf(pages);
    }

    private static IEnumerable<string> Wrap(string text, int fontSize, int maxCharacters)
    {
        if (string.IsNullOrEmpty(text)) { yield return " "; yield break; }
        var width = Math.Min(maxCharacters, fontSize >= 16 ? 72 : fontSize >= 10 ? 105 : 128);
        var remaining = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        while (remaining.Length > width)
        {
            var split = remaining.LastIndexOf(' ', width);
            if (split < width / 2) split = width;
            yield return remaining[..split];
            remaining = remaining[split..].TrimStart();
        }
        yield return remaining;
    }

    private static byte[] BuildPdf(IReadOnlyList<List<(string Text, int Size)>> pages)
    {
        var objects = new List<byte[]> { Array.Empty<byte>(), Array.Empty<byte>(), Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>") };
        var pageObjectIds = new List<int>();
        for (var index = 0; index < pages.Count; index++)
        {
            var pageId = objects.Count + 1;
            var contentId = pageId + 1;
            pageObjectIds.Add(pageId);
            var pageBody = $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentId} 0 R >>";
            objects.Add(Encoding.ASCII.GetBytes(pageBody));
            var stream = MakeContent(pages[index], index + 1, pages.Count);
            var streamHeader = Encoding.ASCII.GetBytes($"<< /Length {stream.Length} >>\nstream\n");
            var streamFooter = Encoding.ASCII.GetBytes("\nendstream");
            objects.Add(streamHeader.Concat(stream).Concat(streamFooter).ToArray());
        }

        objects[0] = Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>");
        objects[1] = Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"))}] /Count {pageObjectIds.Count} >>");

        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n%RefineryLab\n");
        var offsets = new List<long> { 0 };
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(output.Position);
            WriteAscii(output, $"{index + 1} 0 obj\n");
            output.Write(objects[index]);
            WriteAscii(output, "\nendobj\n");
        }
        var xrefPosition = output.Position;
        WriteAscii(output, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) WriteAscii(output, $"{offset:0000000000} 00000 n \n");
        WriteAscii(output, $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPosition}\n%%EOF");
        return output.ToArray();
    }

    private static byte[] MakeContent(IReadOnlyList<(string Text, int Size)> lines, int pageNumber, int pageCount)
    {
        var output = new StringBuilder("BT\n50 754 Td\n");
        var first = true;
        var previousSize = 9;
        foreach (var line in lines)
        {
            if (!first) output.Append("0 -").Append(previousSize >= 16 ? 24 : 14).Append(" Td\n");
            output.Append("/F1 ").Append(line.Size).Append(" Tf\n(").Append(PdfText(line.Text)).Append(") Tj\n");
            first = false;
            previousSize = line.Size;
        }
        output.Append("0 -20 Td\n/F1 8 Tf\n(Page ").Append(pageNumber).Append(" of ").Append(pageCount).Append(") Tj\nET");
        return Encoding.Latin1.GetBytes(output.ToString());
    }

    private static string PdfText(string value)
    {
        var safe = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            var normalized = char.IsControl(ch) ? ' ' : ch <= 255 ? ch : '?';
            if (normalized is '\\' or '(' or ')') safe.Append('\\');
            safe.Append(normalized);
        }
        return safe.ToString();
    }

    private static void WriteAscii(Stream stream, string value) => stream.Write(Encoding.ASCII.GetBytes(value));
}

