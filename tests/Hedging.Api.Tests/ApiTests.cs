using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Hedging.Api;
using Hedging.Application;
using Hedging.Domain.Curves;
using Hedging.Domain.Pricing;
using Hedging.Infrastructure;

namespace Hedging.Api.Tests;

[Collection("Platform integration")]
[Trait("Category", "Integration")]
public sealed class ApiTests(PlatformFixture platform)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    [Fact]
    public async Task PreviewCalibratesDraftWithoutUpdatingTheSavedSnapshot()
    {
        var endpoint = $"/api/v1/curves/{SeedMarketDataProvider.SnapshotId}";
        var before = (await platform.Client.GetFromJsonAsync<CurveView>(endpoint, Json))!;
        var inputs = before.Inputs.Select(quote => quote with { Rate = quote.Rate + .0025 }).ToArray();
        var response = await platform.Client.PostAsJsonAsync("/api/v1/curves/preview",
            new CurveBuildRequest(before.SnapshotId, "Unsaved draft", before.ValuationDate, inputs), Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var preview = (await response.Content.ReadFromJsonAsync<CurveView>(Json))!;
        preview.Revision.Should().Be(0);
        preview.Points.Should().HaveCount(before.Points.Count);
        preview.Pillars[0].Quote.Should().BeApproximately(before.Pillars[0].Quote + .0025, 1e-12);
        preview.Points[0].ZeroRate.Should().NotBe(before.Points[0].ZeroRate);
        var after = (await platform.Client.GetFromJsonAsync<CurveView>(endpoint, Json))!;
        after.Revision.Should().Be(before.Revision);
        after.Inputs.Should().BeEquivalentTo(before.Inputs);
        var invalid = await platform.Client.PostAsJsonAsync("/api/v1/curves/preview",
            new CurveBuildRequest(null, "Invalid draft", before.ValuationDate, []), Json);
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    [Fact]
    public async Task HedgeRecommendationsReduceBucketRisk()
    {
        var response = await platform.Client.PostAsJsonAsync($"/api/v1/portfolios/{SeedMarketDataProvider.PortfolioId}/hedge",
            new HedgeRequest([24, 60, 120]), Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var hedge = (await response.Content.ReadFromJsonAsync<PortfolioHedge>(Json))!;
        hedge.Hedges.Should().HaveCount(3);
        hedge.Hedges.Should().OnlyContain(trade => trade.Notional >= 0 && double.IsFinite(trade.Notional));
        hedge.ResidualNorm.Should().BeLessThan(hedge.InitialNorm);
    }

    [Fact]
    public async Task ScenarioReturnsEveryTradeAndZeroShockHasZeroPnl()
    {
        var response = await platform.Client.PostAsJsonAsync($"/api/v1/portfolios/{SeedMarketDataProvider.PortfolioId}/scenario",
            new ScenarioRequest(Hedging.Domain.Risk.ScenarioKind.Parallel, 0), Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var scenario = (await response.Content.ReadFromJsonAsync<PortfolioScenario>(Json))!;
        scenario.Trades.Should().HaveCount(10);
        scenario.Pnl.Should().BeApproximately(0, 1e-8);
        scenario.Trades.Should().OnlyContain(trade => Math.Abs(trade.Pnl) < 1e-8);
    }

    [Fact]
    public async Task SeedCurveAndInterpolationAreAvailableOverHttp()
    {
        var response = await platform.Client.GetAsync($"/api/v1/curves/{SeedMarketDataProvider.SnapshotId}?interpolation=linearZero");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var curve = await response.Content.ReadFromJsonAsync<CurveView>(Json);
        curve!.Interpolation.Should().Be(InterpolationMethod.LinearZero);
        curve.Pillars.Should().HaveCount(12);
        curve.Points.Should().HaveCount(360);
        curve.Points.Should().OnlyContain(point => point.DiscountFactor > 0);
    }

    [Fact]
    public async Task CurveBuildPersistsAnIndependentSnapshot()
    {
        var request = new CurveBuildRequest(null, "HTTP curve", new(2025, 1, 2), [new(CurveInstrument.Deposit, 1, .04)]);
        var response = await platform.Client.PostAsJsonAsync("/api/v1/curves/build", request, Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var curve = await response.Content.ReadFromJsonAsync<CurveView>(Json);
        curve!.SnapshotId.Should().NotBeEmpty();
        (await platform.Client.GetAsync($"/api/v1/curves/{curve.SnapshotId}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TradeCrudIsValidatedAndMissingTradesUseProblemDetails()
    {
        var request = new TradeRequest("HTTP swap", TradeType.Swap, 1_000_000, new(2025, 1, 2), new(2030, 1, 2),
            .04, PortfolioId: SeedMarketDataProvider.PortfolioId);
        var invalid = await platform.Client.PostAsJsonAsync("/api/v1/trades", request with { Notional = -1 }, Json);
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        invalid.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var created = await platform.Client.PostAsJsonAsync("/api/v1/trades", request, Json);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location.Should().NotBeNull();
        var trade = (await created.Content.ReadFromJsonAsync<Trade>(Json))!;
        (await platform.Client.PutAsJsonAsync($"/api/v1/trades/{trade.Id}", request with { Notional = 2_000_000 }, Json))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var loaded = await platform.Client.GetFromJsonAsync<Trade>($"/api/v1/trades/{trade.Id}", Json);
        loaded!.Notional.Should().Be(2_000_000);
        (await platform.Client.DeleteAsync($"/api/v1/trades/{trade.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var missing = await platform.Client.GetAsync($"/api/v1/trades/{trade.Id}");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        missing.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task SwapAndCapFloorResponsesIncludeFiniteRisk()
    {
        var swap = new SwapPricingRequest(SeedMarketDataProvider.SnapshotId,
            new InterestRateSwap(1_000_000, new(2025, 1, 2), new(2030, 1, 2), .04, SwapDirection.ReceiveFixed));
        var response = await platform.Client.PostAsJsonAsync("/api/v1/pricing/swap", swap, Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var swapResult = await response.Content.ReadFromJsonAsync<JsonElement>();
        swapResult.GetProperty("dv01").GetDouble().Should().BePositive();
        swapResult.GetProperty("keyRates").GetArrayLength().Should().Be(12);
        var cap = new CapFloorPricingRequest(SeedMarketDataProvider.SnapshotId,
            new CapFloor(1_000_000, new(2025, 4, 2), new(2030, 1, 2), .04, true));
        var capResponse = await platform.Client.PostAsJsonAsync("/api/v1/pricing/capfloor", cap, Json);
        capResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var capResult = await capResponse.Content.ReadFromJsonAsync<JsonElement>();
        capResult.GetProperty("price").GetDouble().Should().BePositive();
        capResult.GetProperty("vega").GetDouble().Should().BePositive();
        double.IsFinite(capResult.GetProperty("dv01").GetDouble()).Should().BeTrue();
    }

    [Fact]
    public async Task PortfolioRiskAggregatesEveryMemberTrade()
    {
        var response = await platform.Client.GetAsync($"/api/v1/portfolios/{SeedMarketDataProvider.PortfolioId}/risk");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var risk = (await response.Content.ReadFromJsonAsync<PortfolioRisk>(Json))!;
        risk.Trades.Should().HaveCount(10);
        risk.KeyRates.Should().HaveCount(12);
        risk.Trades.Sum(trade => trade.Npv).Should().BeApproximately(risk.Npv, 1e-6);
    }

    [Fact]
    public async Task SwaggerDescribesVersionedPricingEndpoints()
    {
        var response = await platform.Client.GetAsync("/swagger/v1/swagger.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        document.GetProperty("paths").TryGetProperty("/api/v1/pricing/swap", out _).Should().BeTrue();
    }
}
