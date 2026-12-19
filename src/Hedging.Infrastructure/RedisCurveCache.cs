using System.Text.Json;
using Hedging.Application;
using Hedging.Domain.Curves;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Hedging.Infrastructure;

public sealed class RedisCurveCache(IConnectionMultiplexer connection, ILogger<RedisCurveCache> logger) : ICurveCache
{
    private static readonly TimeSpan TimeToLive = TimeSpan.FromMinutes(10);
    private sealed record Payload(DateOnly ValuationDate, InterpolationMethod Interpolation, CurvePillar[] Pillars);
    private static RedisKey Key(Guid id, long revision, InterpolationMethod interpolation) =>
        $"hedging:curve:{id:N}:r{revision}:{(int)interpolation}";

    public async Task<DiscountCurve?> GetAsync(Guid id, long revision, InterpolationMethod interpolation, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await connection.GetDatabase().StringGetAsync(Key(id, revision, interpolation)).WaitAsync(cancellationToken);
            if (json.IsNullOrEmpty) return null;
            var payload = JsonSerializer.Deserialize<Payload>(json.ToString());
            if (payload is null || payload.Interpolation != interpolation) return null;
            return new(payload.ValuationDate, payload.Pillars, payload.Interpolation);
        }
        catch (Exception exception) when (exception is RedisException or JsonException or ArgumentException)
        {
            logger.LogWarning(exception, "Curve cache read failed for snapshot {SnapshotId}, revision {Revision}", id, revision);
            return null;
        }
    }

    public async Task SetAsync(Guid id, long revision, DiscountCurve curve, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(new Payload(curve.ValuationDate, curve.Interpolation, curve.Pillars.ToArray()));
        try
        {
            await connection.GetDatabase().StringSetAsync(Key(id, revision, curve.Interpolation), json, expiry: TimeToLive)
                .WaitAsync(cancellationToken);
        }
        catch (RedisException exception)
        {
            logger.LogWarning(exception, "Curve cache write failed for snapshot {SnapshotId}, revision {Revision}", id, revision);
        }
    }

    public async Task RemoveAsync(Guid id, long revision, CancellationToken cancellationToken = default)
    {
        var keys = Enum.GetValues<InterpolationMethod>().Select(interpolation => Key(id, revision, interpolation)).ToArray();
        try { await connection.GetDatabase().KeyDeleteAsync(keys).WaitAsync(cancellationToken); }
        catch (RedisException exception)
        {
            logger.LogWarning(exception, "Curve cache invalidation failed for snapshot {SnapshotId}, revision {Revision}", id, revision);
        }
    }
}
