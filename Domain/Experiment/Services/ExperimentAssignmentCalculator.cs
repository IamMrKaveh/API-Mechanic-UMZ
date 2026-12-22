using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Domain.Experiment.ValueObjects;
using ExperimentEntity = Domain.Experiment.Aggregates.Experiment;

namespace Domain.Experiment.Services;

public static class ExperimentAssignmentCalculator
{
    private const int BucketResolution = 10_000;

    public static string? ResolveVariant(ExperimentEntity experiment, string subjectKey)
    {
        Guard.Against.Null(experiment, nameof(experiment));

        if (string.IsNullOrWhiteSpace(subjectKey))
            return null;

        var (eligibility, selection) = Hash(experiment.Key.Value, subjectKey);

        if (eligibility >= experiment.TrafficAllocation * 100)
            return null;

        var target = selection % 100;
        var cumulative = 0;

        foreach (var variant in experiment.Variants)
        {
            cumulative += variant.Weight;
            if (target < cumulative)
                return variant.Key;
        }

        return experiment.Variants[^1].Key;
    }

    public static string BuildSubjectKey(Guid? userId, string? guestToken)
    {
        if (userId.HasValue && userId.Value != Guid.Empty)
            return $"user:{userId.Value:N}";

        if (!string.IsNullOrWhiteSpace(guestToken))
            return $"guest:{guestToken.Trim()}";

        return string.Empty;
    }

    private static (int Eligibility, int Selection) Hash(string experimentKey, string subjectKey)
    {
        var payload = Encoding.UTF8.GetBytes($"{experimentKey}:{subjectKey}");
        var digest = SHA256.HashData(payload);

        var eligibility = (int)(BinaryPrimitives.ReadUInt64LittleEndian(digest.AsSpan(0, 8)) % BucketResolution);
        var selection = (int)(BinaryPrimitives.ReadUInt64LittleEndian(digest.AsSpan(8, 8)) % BucketResolution);

        return (eligibility, selection);
    }
}
