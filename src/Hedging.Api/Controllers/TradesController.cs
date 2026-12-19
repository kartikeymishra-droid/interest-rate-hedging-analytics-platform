using Hedging.Application;
using Microsoft.AspNetCore.Mvc;

namespace Hedging.Api.Controllers;

[ApiController]
[Route("api/v1/trades")]
public sealed class TradesController(ITradeRepository trades) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Trade>>> List(CancellationToken cancellationToken) => Ok(await trades.ListAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Trade>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await trades.GetAsync(id, cancellationToken) ?? throw new KeyNotFoundException("Trade does not exist."));

    [HttpPost]
    public async Task<ActionResult<Trade>> Create(TradeRequest request, CancellationToken cancellationToken)
    {
        var trade = request.ToTrade(Guid.NewGuid());
        await trades.AddAsync(trade, request.PortfolioId, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = trade.Id }, trade);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, TradeRequest request, CancellationToken cancellationToken)
    {
        await trades.UpdateAsync(request.ToTrade(id), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await trades.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
