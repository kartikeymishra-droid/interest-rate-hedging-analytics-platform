using FluentAssertions;
using Hedging.Application;
using Hedging.Domain.Curves;
using Moq;

namespace Hedging.Application.Tests;

public class CurveServiceTests
{
    private static readonly Guid SnapshotId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly DateOnly AsOf = new(2025, 1, 2);
    private static readonly CurveQuote[] Quotes = [new(CurveInstrument.Deposit, 1, .04)];
    private static readonly MarketDataSnapshot Snapshot = new(SnapshotId, "Test", AsOf, 1, Quotes);

    [Fact]
    public async Task InvalidSnapshotMetadataDoesNotReachPersistence()
    {
        var repository = new Mock<ICurveRepository>(MockBehavior.Strict);
        var bootstrapper = new Mock<ICurveBootstrapper>(MockBehavior.Strict);
        var service = new CurveService(repository.Object, new Mock<ICurveCache>(MockBehavior.Strict).Object, bootstrapper.Object);
        await FluentActions.Awaiting(() => service.BuildAsync(Guid.Empty, "Name", AsOf, Quotes)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => service.BuildAsync(SnapshotId, " ", AsOf, Quotes)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => service.BuildAsync(SnapshotId, new string('x', 201), AsOf, Quotes)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => service.GetAsync(SnapshotId, (InterpolationMethod)99)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        repository.VerifyNoOtherCalls();
        bootstrapper.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidCalibrationCannotOverwriteSnapshot()
    {
        var repository = new Mock<ICurveRepository>(MockBehavior.Strict);
        var bootstrapper = new Mock<ICurveBootstrapper>();
        bootstrapper.Setup(builder => builder.Build(AsOf, It.IsAny<IEnumerable<CurveQuote>>(), InterpolationMethod.LogLinearDiscount))
            .Throws(new ArgumentException("Invalid market quotes."));
        var service = new CurveService(repository.Object, new Mock<ICurveCache>(MockBehavior.Strict).Object, bootstrapper.Object);
        await FluentActions.Awaiting(() => service.BuildAsync(SnapshotId, "Name", AsOf, Quotes)).Should().ThrowAsync<ArgumentException>();
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CacheHitSkipsBootstrap()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var repository = new Mock<ICurveRepository>(MockBehavior.Strict);
        var cache = new Mock<ICurveCache>(MockBehavior.Strict);
        var bootstrapper = new Mock<ICurveBootstrapper>(MockBehavior.Strict);
        repository.Setup(repo => repo.GetAsync(SnapshotId, It.IsAny<CancellationToken>())).ReturnsAsync(Snapshot);
        cache.Setup(store => store.GetAsync(SnapshotId, 1, InterpolationMethod.LogLinearDiscount, It.IsAny<CancellationToken>())).ReturnsAsync(curve);
        var result = await new CurveService(repository.Object, cache.Object, bootstrapper.Object).GetAsync(SnapshotId);
        result.Curve.Should().BeSameAs(curve);
        bootstrapper.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CacheMissBuildsAndCachesTheCurve()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var repository = new Mock<ICurveRepository>();
        var cache = new Mock<ICurveCache>();
        var bootstrapper = new Mock<ICurveBootstrapper>();
        repository.Setup(repo => repo.GetAsync(SnapshotId, It.IsAny<CancellationToken>())).ReturnsAsync(Snapshot);
        bootstrapper.Setup(builder => builder.Build(AsOf, It.IsAny<IEnumerable<CurveQuote>>(), InterpolationMethod.LinearZero)).Returns(curve);
        var result = await new CurveService(repository.Object, cache.Object, bootstrapper.Object).GetAsync(SnapshotId, InterpolationMethod.LinearZero);
        result.Snapshot.Should().Be(Snapshot);
        cache.Verify(store => store.SetAsync(SnapshotId, 1, curve, It.IsAny<CancellationToken>()), Times.Once);
        bootstrapper.Verify(builder => builder.Build(AsOf, It.IsAny<IEnumerable<CurveQuote>>(), InterpolationMethod.LinearZero), Times.Once);
    }

    [Fact]
    public async Task MissingSnapshotThrowsBeforeCacheAccess()
    {
        var repository = new Mock<ICurveRepository>();
        var cache = new Mock<ICurveCache>(MockBehavior.Strict);
        var service = new CurveService(repository.Object, cache.Object, new Mock<ICurveBootstrapper>(MockBehavior.Strict).Object);
        await FluentActions.Awaiting(() => service.GetAsync(SnapshotId)).Should().ThrowAsync<KeyNotFoundException>();
        cache.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SnapshotUpdateAdvancesRevisionAndInvalidatesOldCurves()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var repository = new Mock<ICurveRepository>();
        var cache = new Mock<ICurveCache>();
        var bootstrapper = new Mock<ICurveBootstrapper>();
        repository.Setup(repo => repo.GetAsync(SnapshotId, It.IsAny<CancellationToken>())).ReturnsAsync(Snapshot);
        bootstrapper.Setup(builder => builder.Build(AsOf, It.IsAny<IEnumerable<CurveQuote>>(), InterpolationMethod.LogLinearDiscount)).Returns(curve);
        var result = await new CurveService(repository.Object, cache.Object, bootstrapper.Object)
            .BuildAsync(SnapshotId, "Updated", AsOf, Quotes);
        result.Snapshot.Revision.Should().Be(2);
        repository.Verify(repo => repo.SaveAsync(It.Is<MarketDataSnapshot>(snapshot => snapshot.Revision == 2), 1, It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(store => store.RemoveAsync(SnapshotId, 1, It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(store => store.SetAsync(SnapshotId, 2, curve, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NewSnapshotStartsAtRevisionOne()
    {
        var curve = new CurveBootstrapper().Build(AsOf, Quotes);
        var repository = new Mock<ICurveRepository>();
        var cache = new Mock<ICurveCache>();
        var bootstrapper = new Mock<ICurveBootstrapper>();
        bootstrapper.Setup(builder => builder.Build(AsOf, It.IsAny<IEnumerable<CurveQuote>>(), InterpolationMethod.LogLinearDiscount)).Returns(curve);
        var result = await new CurveService(repository.Object, cache.Object, bootstrapper.Object)
            .BuildAsync(SnapshotId, "New", AsOf, Quotes);
        result.Snapshot.Revision.Should().Be(1);
        repository.Verify(repo => repo.SaveAsync(It.IsAny<MarketDataSnapshot>(), null, It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(store => store.RemoveAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
