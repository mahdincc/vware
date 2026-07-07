using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using VWare.Dashboard.Models;
using VWare.Dashboard.Services;

namespace VWare.Dashboard.Controllers
{
    [ApiController]
    [Route("api/dashboard/panels")]
    public class PanelsController : ControllerBase
    {
        private readonly PanelSummaryAggregator _aggregator;

        public PanelsController(PanelSummaryAggregator aggregator)
        {
            _aggregator = aggregator;
        }

        [HttpGet]
        public async Task<ActionResult<List<MarketplacePanelSummaryDto>>> GetAll(CancellationToken cancellationToken)
        {
            var results = await _aggregator.GetAllAsync(cancellationToken);
            return Ok(results);
        }

        [HttpGet("snappshop")]
        public Task<ActionResult<MarketplacePanelSummaryDto>> GetSnappShop(CancellationToken cancellationToken)
            => GetPanel("SnappShop", cancellationToken);

        [HttpGet("tapsishop")]
        public Task<ActionResult<MarketplacePanelSummaryDto>> GetTapsiShop(CancellationToken cancellationToken)
            => GetPanel("TapsiShop", cancellationToken);

        [HttpGet("{panelName}")]
        public async Task<ActionResult<MarketplacePanelSummaryDto>> GetPanel(string panelName, CancellationToken cancellationToken)
        {
            var provider = _aggregator.FindProvider(panelName);
            if (provider == null)
                return NotFound();

            var result = await provider.GetSummaryAsync(cancellationToken);
            return Ok(result);
        }
    }
}
