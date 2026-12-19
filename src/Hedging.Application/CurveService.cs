using Hedging.Domain.Curves;

namespace Hedging.Application;

/// <summary>An immutable logical market snapshot with an optimistic concurrency revision.</summary>
public sealed record MarketDataSnapshot(Guid Id, string Name, DateOnly ValuationDate, long Revision, IReadOnlyList<CurveQuote> Inputs);

/// <summary>A market snapshot paired with its calibrated discount curve.</summary>
public sealed record BuiltCurve(MarketDataSnapshot Snapshot, DiscountCurve Curve);

/// <summary>Persistence boundary for versioned market snapshots.</summary>
public interface ICurveRepository
{
    /// <summary>Returns the current snapshot, or null when the identifier does not exist.</summary>
    Task<MarketDataSnapshot?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Saves against the expected revision; null means insert a new snapshot.</summary>
    Task SaveAsync(MarketDataSnapshot snapshot, long? expectedRevision, CancellationToken cancellationToken = default);
}

/// <summary>Cache boundary keyed by snapshot identifier, revision, and interpolation method.</summary>
public interface ICurveCache
{
    /// <summary>Returns a cached curve, or null on cache miss.</summary>
    Task<DiscountCurve?> GetAsync(Guid id, long revision, InterpolationMethod interpolation, CancellationToken cancellationToken = default);
    /// <summary>Stores a calibrated curve using the cache implementation's bounded TTL.</summary>
    Task SetAsync(Guid id, long revision, DiscountCurve curve, CancellationToken cancellationToken = default);
    /// <summary>Removes all interpolation variants for one snapshot revision.</summary>
    Task RemoveAsync(Guid id, long revision, CancellationToken cancellationToken = default);
}

/// <summary>Boundary for importing a source market snapshot without coupling Application to network I/O.</summary>
public interface IMarketDataProvider
{
    /// <summary>Returns a source snapshot, with decimal rate quotes and an explicit valuation date.</summary>
    Task<MarketDataSnapshot> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>Signals a market snapshot changed while an update was being prepared.</summary>
public sealed class SnapshotConflictException(string message) : Exception(message);

/// <summary>Coordinates calibration, optimistic snapshot writes, and versioned curve caching.</summary>
public sealed class CurveService(ICurveRepository repository, ICurveCache cache, ICurveBootstrapper bootstrapper)
{
    /// <summary>Loads the latest snapshot revision; a cache hit skips calibration entirely.</summary>
    public async Task<BuiltCurve> GetAsync(Guid id, InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(interpolation)) throw new ArgumentOutOfRangeException(nameof(interpolation));
        var snapshot = await repository.GetAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Market snapshot {id} does not exist.");
        var curve = await cache.GetAsync(id, snapshot.Revision, interpolation, cancellationToken);
        if (curve is null)
        {
            curve = bootstrapper.Build(snapshot.ValuationDate, snapshot.Inputs, interpolation);
            await cache.SetAsync(id, snapshot.Revision, curve, cancellationToken);
        }
        return new(snapshot, curve);
    }

    /// <summary>Validates calibration before persisting, then advances the revision and invalidates old cached curves.</summary>
    public async Task<BuiltCurve> BuildAsync(Guid id, string name, DateOnly valuationDate, IEnumerable<CurveQuote> inputs,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Length > 200)
            throw new ArgumentException("Snapshot requires an identifier and a name of at most 200 characters.");
        ArgumentNullException.ThrowIfNull(inputs);
        var quotes = Array.AsReadOnly(inputs.ToArray());
        var curve = bootstrapper.Build(valuationDate, quotes, interpolation);
        var previous = await repository.GetAsync(id, cancellationToken);
        var snapshot = new MarketDataSnapshot(id, name.Trim(), valuationDate, checked((previous?.Revision ?? 0) + 1), quotes);
        await repository.SaveAsync(snapshot, previous?.Revision, cancellationToken);
        if (previous is not null) await cache.RemoveAsync(id, previous.Revision, cancellationToken);
        await cache.SetAsync(id, snapshot.Revision, curve, cancellationToken);
        return new(snapshot, curve);
    }
}
