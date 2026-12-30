using System.Globalization;
using QRCoder;
using SkiaSharp;

namespace MyBackend.Modules.Academy.Application;

public sealed record AcademyCertificatePdfModel(
    string LearnerName,
    string CourseTitle,
    DateTime CompletedAtUtc,
    string CertificateCode,
    string VerificationUrl);

public static class AcademyCertificatePdf
{
    private const float PageWidth = 841.89f;
    private const float PageHeight = 595.28f;
    private static readonly SKColor Ink = new(0x1B, 0x2A, 0x41);
    private static readonly SKColor Muted = new(0x5B, 0x67, 0x78);
    private static readonly SKColor Accent = new(0xB8, 0x8A, 0x2E);
    private static readonly SKColor Paper = new(0xFB, 0xF9, 0xF4);

    public static byte[] Generate(AcademyCertificatePdfModel model) => Generate(model, out _);

    public static byte[] Generate(AcademyCertificatePdfModel model, out string qrText)
    {
        qrText = model.VerificationUrl;
        using var stream = new MemoryStream();
        using var document = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata
        {
            Title = $"Tradingclub certificate - {model.CourseTitle}",
            Author = "Tradingclub",
            Creator = "Tradingclub Academy",
            Subject = "Certificate of completion"
        });
        var canvas = document.BeginPage(PageWidth, PageHeight);
        Draw(canvas, model);
        document.EndPage();
        document.Close();
        return stream.ToArray();
    }

    public static string BuildVerificationUrl(string publicWebBaseUrl, string code)
    {
        var root = string.IsNullOrWhiteSpace(publicWebBaseUrl) ? "http://localhost:4200" : publicWebBaseUrl.TrimEnd('/');
        return $"{root}/verify/{Uri.EscapeDataString(code.Trim())}";
    }

    private static void Draw(SKCanvas canvas, AcademyCertificatePdfModel model)
    {
        canvas.Clear(Paper);
        using var regular = LoadTypeface(false);
        using var bold = LoadTypeface(true);

        using (var border = new SKPaint { Color = Ink, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3 })
            canvas.DrawRect(32, 32, PageWidth - 64, PageHeight - 64, border);
        using (var accent = new SKPaint { Color = Accent, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f })
            canvas.DrawRect(42, 42, PageWidth - 84, PageHeight - 84, accent);

        DrawText(canvas, "TRADINGCLUB", 78, 105, 20, Ink, bold);
        DrawText(canvas, "CERTIFICATE OF COMPLETION", 78, 165, 13, Accent, bold);

        DrawText(canvas, model.LearnerName, 78, 235, 34, Ink, bold);
        DrawText(canvas, "has completed", 78, 270, 14, Muted, regular);

        var courseLines = Wrap(model.CourseTitle, 520, 24, bold);
        var y = 318f;
        foreach (var line in courseLines)
        {
            DrawText(canvas, line, 78, y, 24, Ink, bold);
            y += 32;
        }

        y += 12;
        DrawText(canvas, $"Completed on {model.CompletedAtUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}", 78, y, 13, Muted, regular);
        y += 26;
        DrawText(canvas, $"Certificate code: {model.CertificateCode}", 78, y, 13, Ink, regular);

        const float qrSize = 132;
        var qrX = PageWidth - 78 - qrSize;
        const float qrY = 340;
        DrawQr(canvas, model.VerificationUrl, qrX, qrY, qrSize);
        DrawText(canvas, "Scan to verify", qrX + qrSize / 2, qrY + qrSize + 20, 11, Muted, regular, center: true);
        DrawText(canvas, ShortUrl(model.VerificationUrl), qrX + qrSize / 2, qrY + qrSize + 38, 9, Muted, regular, center: true);

        DrawText(canvas, "Tradingclub Academy", 78, PageHeight - 72, 11, Muted, regular);
    }

    private static void DrawText(SKCanvas canvas, string text, float x, float y, float size, SKColor color, SKTypeface typeface, bool center = false)
    {
        using var font = new SKFont(typeface, size);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        var drawX = center ? x - font.MeasureText(text) / 2 : x;
        canvas.DrawText(text, drawX, y, SKTextAlign.Left, font, paint);
    }

    private static List<string> Wrap(string text, float maxWidth, float size, SKTypeface typeface)
    {
        using var font = new SKFont(typeface, size);
        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : $"{current} {word}";
            if (current.Length > 0 && font.MeasureText(candidate) > maxWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }
        if (current.Length > 0) lines.Add(current);
        return lines.Count == 0 ? new List<string> { text } : lines;
    }

    private static void DrawQr(SKCanvas canvas, string text, float x, float y, float size)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var matrix = data.ModuleMatrix;
        const int quietZone = 4;
        var total = matrix.Count + quietZone * 2;
        var module = size / total;

        using var background = new SKPaint { Color = SKColors.White, IsAntialias = false };
        canvas.DrawRect(x, y, size, size, background);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = false };
        for (var row = 0; row < matrix.Count; row++)
        {
            for (var col = 0; col < matrix[row].Count; col++)
            {
                if (!matrix[row][col]) continue;
                canvas.DrawRect(x + (col + quietZone) * module, y + (row + quietZone) * module, module + 0.2f, module + 0.2f, paint);
            }
        }
    }

    private static string ShortUrl(string url)
        => url.Length <= 48 ? url : $"{url[..45]}...";

    private static SKTypeface LoadTypeface(bool bold)
    {
        var style = bold ? SKFontStyle.Bold : SKFontStyle.Normal;
        foreach (var family in new[] { "Arial", "Liberation Sans", "DejaVu Sans", "Segoe UI", "Helvetica" })
        {
            var typeface = SKTypeface.FromFamilyName(family, style);
            if (typeface is not null) return typeface;
        }
        return SKTypeface.Default;
    }
}
