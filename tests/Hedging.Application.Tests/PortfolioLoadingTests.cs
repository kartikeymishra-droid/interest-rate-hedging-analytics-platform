using FluentAssertions;
using Hedging.Domain.Curves;
using Moq;

namespace Hedging.Application.Tests;

public sealed class PortfolioLoadingTests
{
    private static readonly DateOnly Valuation = new(2025, 1, 2);
    private readonly Mock<ITradeRepository> trades = new(MockBehavior.Strict);
    private readonly Portfolio portfolio = new(Guid.NewGuid(), "Test", [Guid.NewGuid(), Guid.NewGuid()]);
    private readonly MarketDataSnapshot snapshot =
        new(Guid.NewGuid(), "Market", Valuation, 1, [new(CurveInstrument.Deposit, 1, .04)]);

    private Task<PortfolioContext> LoadAsync(params Trade[] stored)
    {
        trades.Setup(repository => repository.GetPortfolioAsync(portfolio.Id, It.IsAny<CancellationToken>())).ReturnsAsync(portfolio);
        trades.Setup(repository => repository.GetManyAsync(portfolio.TradeIds, It.IsAny<CancellationToken>())).ReturnsAsync(stored);
        var curves = new Mock<ICurveRepository>();
        curves.Setup(repository => repository.GetAsync(snapshot.Id, It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);
        var service = new CurveService(curves.Object, Mock.Of<ICurveCache>(), new CurveBootstrapper());
        return new PortfolioAnalytics(trades.Object, service).LoadAsync(portfolio.Id, snapshot.Id);
    }

    private static Trade Swap(Guid id) => new(id, "Swap", TradeType.Swap, 1_000_000, Valuation, new(2030, 1, 2), .04);

    [Fact]
    public async Task TradesAreLoadedInOneQueryAndKeepPortfolioOrder()
    {
        var context = await LoadAsync(Swap(portfolio.TradeIds[1]), Swap(portfolio.TradeIds[0]));

        context.Trades.Select(trade => trade.Id).Should().Equal(portfolio.TradeIds);
        trades.Verify(repository => repository.GetManyAsync(portfolio.TradeIds, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MissingTradeIsAnErrorRatherThanMissingRisk()
    {
        await FluentActions.Awaiting(() => LoadAsync(Swap(portfolio.TradeIds[0])))
            .Should().ThrowAsync<KeyNotFoundException>().WithMessage("*membership changed*");
    }
}
