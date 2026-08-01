using System.Security.Cryptography;
using System.Text;
using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Models;

namespace SporTotoFomApp.Api.Services;

public sealed class CouponExportService
{
    private const int MatchCount = 15;
    private readonly CouponExportRepository _repository;

    public CouponExportService(CouponExportRepository repository)
    {
        _repository = repository;
    }

    public async Task<CouponExportResponseDto> ExportAsync(
        CouponExportRequestDto request,
        SubscriptionSnapshot subscription,
        CancellationToken cancellationToken)
    {
        var format = NormalizeFormat(request.Format);
        var lines = request.Coupons
            .Select(NormalizeCouponLine)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (lines.Count == 0)
        {
            throw new ArgumentException("Export icin en az bir kupon satiri gonderilmelidir.");
        }

        var exportedAt = DateTimeOffset.Now;
        var content = format == "txt"
            ? BuildTxt(lines)
            : BuildExcelXml(lines, request.RoundId, exportedAt);
        var extension = format == "txt" ? "txt" : "xls";
        var contentType = format == "txt"
            ? "text/plain; charset=utf-8"
            : "application/vnd.ms-excel";
        var fileName = BuildFileName(request.FileName, request.RoundId, extension);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));

        await _repository.InsertAsync(
            subscription.UserId,
            request.RoundId,
            format,
            lines.Count,
            hash,
            cancellationToken);

        return new CouponExportResponseDto(
            fileName,
            contentType,
            Convert.ToBase64String(Encoding.UTF8.GetBytes(content)),
            lines.Count,
            exportedAt,
            SportotoProMaxText.Disclaimer);
    }

    private static string BuildTxt(IReadOnlyList<string> lines)
    {
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    private static string BuildExcelXml(
        IReadOnlyList<string> lines,
        int? roundId,
        DateTimeOffset exportedAt)
    {
        var builder = new StringBuilder();
        builder.AppendLine("""<?xml version="1.0" encoding="utf-8"?>""");
        builder.AppendLine("""<Workbook xmlns="urn:schemas-microsoft-com:office:spreadsheet" xmlns:ss="urn:schemas-microsoft-com:office:spreadsheet">""");
        builder.AppendLine("<Worksheet ss:Name=\"Coupons\"><Table>");
        builder.AppendLine("<Row><Cell><Data ss:Type=\"String\">Index</Data></Cell><Cell><Data ss:Type=\"String\">RoundId</Data></Cell><Cell><Data ss:Type=\"String\">CouponLine</Data></Cell><Cell><Data ss:Type=\"String\">ExportedAt</Data></Cell></Row>");

        for (var i = 0; i < lines.Count; i++)
        {
            builder.Append("<Row>");
            AppendCell(builder, (i + 1).ToString());
            AppendCell(builder, roundId?.ToString() ?? string.Empty);
            AppendCell(builder, lines[i]);
            AppendCell(builder, exportedAt.ToString("O"));
            builder.AppendLine("</Row>");
        }

        builder.AppendLine("</Table></Worksheet></Workbook>");
        return builder.ToString();
    }

    private static void AppendCell(StringBuilder builder, string value)
    {
        builder
            .Append("<Cell><Data ss:Type=\"String\">")
            .Append(System.Net.WebUtility.HtmlEncode(value))
            .Append("</Data></Cell>");
    }

    private static string NormalizeFormat(string format)
    {
        return format.Trim().ToLowerInvariant() switch
        {
            "excel" or "xls" or "xlsx" => "excel",
            "txt" or "text" => "txt",
            _ => throw new ArgumentException("Export formati txt veya excel olmalidir.")
        };
    }

    private static string NormalizeCouponLine(string line)
    {
        var normalized = new string(line
            .Where(c => !char.IsWhiteSpace(c))
            .Select(char.ToUpperInvariant)
            .ToArray());

        if (normalized.Length != MatchCount || normalized.Any(c => c is not ('1' or 'X' or '2')))
        {
            throw new ArgumentException("Kupon satirlari 15 karakterden olusmali ve yalnizca 1, X, 2 sembollerini icermelidir.");
        }

        return normalized;
    }

    private static string BuildFileName(string? requested, int? roundId, string extension)
    {
        var safeBaseName = string.IsNullOrWhiteSpace(requested)
            ? $"sportotopromax-round-{roundId?.ToString() ?? "current"}-coupons"
            : new string(requested
                .Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.')
                .ToArray());

        if (safeBaseName.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase))
        {
            return safeBaseName;
        }

        return $"{safeBaseName}.{extension}";
    }
}
