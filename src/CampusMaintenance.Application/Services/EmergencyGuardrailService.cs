using CampusMaintenance.Application.DTOs.Requests;
using CampusMaintenance.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CampusMaintenance.Application.Services;

/// <summary>
/// Deterministic (Non-AI) emergency guardrail repurposed from DormFix's EmergencyKeywordRule.
/// Detects potential life-safety hazards while honoring contextual negative exclusions (e.g. "cháy bóng đèn")
/// and redirects reporters to the campus emergency hotline rather than processing emergencies in-system (FR-04).
/// </summary>
public sealed class EmergencyGuardrailService(
    ICampusMaintenanceDbContext context,
    string emergencyHotline) : IEmergencyGuardrailService
{
    private static readonly string[] DefaultHazardKeywords =
    [
        "chập điện", "bốc khói", "khói độc", "rò điện", "giật điện",
        "cháy nổ", "hỏa hoạn", "sập trần", "rò khí gas", "khẩn cấp",
        "fire", "smoke", "electric shock", "sparking", "gas leak", "ceiling collapse"
    ];

    private static readonly string[] DefaultNegativeExclusions =
    [
        "cháy bóng đèn", "cháy đèn", "bóng đèn cháy", "đèn bị cháy", "cháy bóng",
        "burnt bulb", "burned out bulb", "light bulb burnt"
    ];

    public string EmergencyHotline { get; } = string.IsNullOrWhiteSpace(emergencyHotline)
        ? "0208-3846-999 (Đường dây nóng An toàn / Bảo vệ ICTU)"
        : emergencyHotline.Trim();

    public async Task<EmergencyCheckResponse> EvaluateAsync(string description, CancellationToken cancellationToken = default)
    {
        var raw = description?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new EmergencyCheckResponse
            {
                IsPotentialEmergency = false,
                EmergencyHotline = EmergencyHotline
            };
        }

        var dbKeywords = await context.EmergencyKeywords
            .Where(k => k.IsActive)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var negativeExclusions = dbKeywords
            .Where(k => k.IsNegativeMatch && !string.IsNullOrWhiteSpace(k.Keyword))
            .Select(k => k.Keyword.Trim())
            .Concat(DefaultNegativeExclusions)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(k => k.Length)
            .ToList();

        var sanitized = raw;
        foreach (var exclusion in negativeExclusions)
        {
            if (sanitized.Contains(exclusion, StringComparison.OrdinalIgnoreCase))
            {
                sanitized = sanitized.Replace(exclusion, " [SAFE_CONTEXT] ", StringComparison.OrdinalIgnoreCase);
            }
        }

        var hazardKeywords = dbKeywords
            .Where(k => !k.IsNegativeMatch && !string.IsNullOrWhiteSpace(k.Keyword))
            .Select(k => k.Keyword.Trim())
            .ToList();

        if (hazardKeywords.Count == 0)
        {
            hazardKeywords = [.. DefaultHazardKeywords];
        }

        var matched = hazardKeywords
            .Where(keyword => sanitized.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var isPotentialEmergency = matched.Count > 0;
        return new EmergencyCheckResponse
        {
            IsPotentialEmergency = isPotentialEmergency,
            MatchedKeywords = matched,
            EmergencyHotline = EmergencyHotline,
            WarningMessageVi = isPotentialEmergency
                ? $"Cảnh báo an toàn: Mô tả có dấu hiệu sự cố khẩn cấp ({string.Join(", ", matched)}). Hệ thống này chỉ xử lý bảo trì thường nhật. Nếu đang có nguy hiểm cháy nổ/điện giật/mất an toàn, vui lòng rời khỏi khu vực và gọi ngay {EmergencyHotline}."
                : string.Empty,
            WarningMessageEn = isPotentialEmergency
                ? $"Safety Warning: Your description may indicate an emergency ({string.Join(", ", matched)}). This system handles routine maintenance only. If there is an active hazard, please evacuate and call {EmergencyHotline} immediately."
                : string.Empty
        };
    }
}
