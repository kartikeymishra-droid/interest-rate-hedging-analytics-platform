using FluentAssertions;
using Hedging.Application;
using Hedging.Domain.Curves;
using Hedging.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Hedging.Api.Tests;

[Collection("Platform integration")]
[Trait("Category", "Integration")]
public sealed class PersistenceTests(PlatformFixture platform)
{
    [Fact]
    public async Task MigrationsSeedTenTradesAndPortfolioMemberships()
    {
        await using var scope = platform.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<HedgingDbContext>();
        (await database.Database.GetAppliedMigrationsAsync()).Should().ContainSingle();
        (await database.Trades.CountAsync()).Should().Be(10);
        (await database.PortfolioTrades.CountAsync()).Should().Be(10);
        (await database.CurveInputs.CountAsync(input => input.SnapshotId == SeedMarketDataProvider.SnapshotId)).Should().Be(12);
        await SeedData.InitializeAsync(database, new SeedMarketDataProvider());
        (await database.Trades.CountAsync()).Should().Be(10);
    }

    [Fact]
    public async Task CurveRoundTripsThroughRedisWithTtlAndBothInterpolationMethods()
    {
        await using var scope = platform.Factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<CurveService>();
        var cache = scope.ServiceProvider.GetRequiredService<ICurveCache>();
        var id = SeedMarketDataProvider.SnapshotId;
        foreach (var method in Enum.GetValues<InterpolationMethod>())
        {
            var built = await service.GetAsync(id, method);
            var cached = await cache.GetAsync(id, built.Snapshot.Revision, method);
            cached.Should().NotBeNull();
            cached!.Pillars.Should().BeEquivalentTo(built.Curve.Pillars, options => options.WithStrictOrdering());
            var database = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
            var ttl = await database.KeyTimeToLiveAsync($"hedging:curve:{id:N}:r{built.Snapshot.Revision}:{(int)method}");
            ttl.Should().NotBeNull();
            ttl!.Value.Should().BeGreaterThan(TimeSpan.Zero).And.BeLessThanOrEqualTo(TimeSpan.FromMinutes(10));
        }
    }

    [Fact]
    public async Task SnapshotUpdatesInvalidateOldRevisionsAndRejectLostUpdates()
    {
        var id = Guid.NewGuid();
        CurveQuote[] inputs = [new(CurveInstrument.Deposit, 1, .04)];
        await using (var scope = platform.Factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<CurveService>();
            await service.BuildAsync(id, "Concurrency test", new(2025, 1, 2), inputs);
            await service.GetAsync(id, InterpolationMethod.LinearZero);
        }
        MarketDataSnapshot updated;
        await using (var scope = platform.Factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<CurveService>();
            updated = (await service.BuildAsync(id, "Updated", new(2025, 1, 2), [inputs[0] with { Rate = .041 }])).Snapshot;
            updated.Revision.Should().Be(2);
            var cache = scope.ServiceProvider.GetRequiredService<ICurveCache>();
            (await cache.GetAsync(id, 1, InterpolationMethod.LogLinearDiscount)).Should().BeNull();
            (await cache.GetAsync(id, 1, InterpolationMethod.LinearZero)).Should().BeNull();
        }
        await using (var scope = platform.Factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ICurveRepository>();
            await FluentActions.Awaiting(() => repository.SaveAsync(updated with { Revision = 3 }, 1))
                .Should().ThrowAsync<SnapshotConflictException>();
        }
    }

    [Fact]
    public async Task TradeCrudPersistsAndDeletingCascadesMembership()
    {
        var trade = new Trade(Guid.NewGuid(), "Round-trip test", TradeType.Swap, 1_000_000, new(2025, 1, 2), new(2030, 1, 2), .04);
        await using var scope = platform.Factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ITradeRepository>();
        await repository.AddAsync(trade, SeedMarketDataProvider.PortfolioId);
        (await repository.GetAsync(trade.Id)).Should().Be(trade);
        await repository.UpdateAsync(trade with { Notional = 2_000_000 });
        (await repository.GetAsync(trade.Id))!.Notional.Should().Be(2_000_000);
        await repository.DeleteAsync(trade.Id);
        (await repository.GetAsync(trade.Id)).Should().BeNull();
        (await repository.GetPortfolioAsync(SeedMarketDataProvider.PortfolioId))!.TradeIds.Should().NotContain(trade.Id);
    }
}
