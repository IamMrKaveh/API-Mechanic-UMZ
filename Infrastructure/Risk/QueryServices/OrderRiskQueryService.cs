using Application.Risk.Contracts;
using Application.Risk.Features.Commands;
using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Domain.Risk.Enums;
using Microsoft.Extensions.Options;

namespace Infrastructure.Risk.QueryServices;

public sealed class OrderRiskQueryService(
    DBContext context,
    IOptions<RiskScoringOptions> options) : IOrderRiskQueryService
{
    private readonly RiskScoringOptions _options = options.Value;

    public async Task<IReadOnlyList<OrderRiskAssessmentDto>> GetAssessmentsAsync(
        string? status,
        CancellationToken ct = default)
    {
        var query = context.OrderRiskAssessments.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<OrderRiskStatus>(status, ignoreCase: true, out var parsed))
        {
            query = query.Where(a => a.Status == parsed);
        }

        var assessments = await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(_options.QueueListLimit <= 0 ? 200 : _options.QueueListLimit)
            .ToListAsync(ct);

        if (assessments.Count == 0)
            return [];

        var orderNumbers = await ReadOrderNumbersAsync(
            assessments.Select(a => a.OrderId.Value).Distinct().ToList(),
            ct);

        return assessments
            .Select(a => RiskMapper.ToDto(
                a,
                orderNumbers.TryGetValue(a.OrderId.Value, out var number) ? number : string.Empty))
            .ToList();
    }

    public async Task<OrderRiskAssessmentDto?> GetAssessmentByIdAsync(
        Guid id,
        CancellationToken ct = default)
    {
        var assessment = await context.OrderRiskAssessments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == Domain.Risk.ValueObjects.OrderRiskAssessmentId.From(id), ct);
        if (assessment is null)
            return null;

        var orderNumbers = await ReadOrderNumbersAsync([assessment.OrderId.Value], ct);

        return RiskMapper.ToDto(
            assessment,
            orderNumbers.TryGetValue(assessment.OrderId.Value, out var number) ? number : string.Empty);
    }

    public async Task<RiskSettingsDto> GetSettingsAsync(CancellationToken ct = default)
    {
        var settings = await context.RiskSettings
            .AsNoTracking()
            .OrderBy(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);

        return RiskMapper.ToDto(settings, _options);
    }

    public async Task<IReadOnlyList<RiskModelDto>> GetModelsAsync(CancellationToken ct = default)
    {
        var models = await context.RiskModels
            .AsNoTracking()
            .OrderByDescending(m => m.VersionNumber)
            .ToListAsync(ct);

        return models.Select(RiskMapper.ToDto).ToList();
    }

    private async Task<Dictionary<Guid, string>> ReadOrderNumbersAsync(
        IReadOnlyCollection<Guid> orderIds,
        CancellationToken ct)
    {
        if (orderIds.Count == 0)
            return [];

        var rows = await context.Orders
            .AsNoTracking()
            .Where(o => orderIds.Contains(o.Id.Value))
            .Select(o => new { o.Id, o.OrderNumber })
            .ToListAsync(ct);

        return rows.ToDictionary(r => r.Id.Value, r => r.OrderNumber.Value);
    }
}
