using Hedging.Domain.Pricing;

namespace Hedging.Application;

/// <summary>The instrument family persisted in a trade blotter.</summary>
public enum TradeType
{
    /// <summary>A fixed versus compounded-SOFR swap.</summary>
    Swap,
    /// <summary>A purchased cap or floor.</summary>
    CapFloor
}

/// <summary>Portable trade terms; rates and normal volatility use decimal units.</summary>
public sealed record Trade(Guid Id, string Name, TradeType Type, double Notional, DateOnly StartDate,
    DateOnly MaturityDate, double FixedRate = 0, double Strike = 0, SwapDirection Direction = SwapDirection.PayFixed,
    bool IsCap = true, double NormalVolatility = .01);

/// <summary>A portfolio's identity and trade membership.</summary>
public sealed record Portfolio(Guid Id, string Name, IReadOnlyList<Guid> TradeIds);

/// <summary>Trade and portfolio persistence boundary.</summary>
public interface ITradeRepository
{
    /// <summary>Lists trades in deterministic order.</summary>
    Task<IReadOnlyList<Trade>> ListAsync(CancellationToken cancellationToken = default);
    /// <summary>Loads one trade, or null if it does not exist.</summary>
    Task<Trade?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Loads the trades that exist among the given identifiers, in one query and no particular order.</summary>
    Task<IReadOnlyList<Trade>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
    /// <summary>Inserts a trade and optionally assigns it to an existing portfolio.</summary>
    Task AddAsync(Trade trade, Guid? portfolioId = null, CancellationToken cancellationToken = default);
    /// <summary>Updates an existing trade; missing trades cause a not-found error.</summary>
    Task UpdateAsync(Trade trade, CancellationToken cancellationToken = default);
    /// <summary>Deletes a trade and its portfolio memberships.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Loads a portfolio's trade identifiers, or null if it does not exist.</summary>
    Task<Portfolio?> GetPortfolioAsync(Guid id, CancellationToken cancellationToken = default);
}
