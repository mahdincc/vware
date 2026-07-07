using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using VWare.Dashboard.Models;
using VWare.Dashboard.Services;

namespace VWare.Dashboard.Controllers
{
    [ApiController]
    [Route("api/dashboard/services")]
    public class ServicesController : ControllerBase
    {
        private readonly ServiceStatusAggregator _aggregator;

        public ServicesController(ServiceStatusAggregator aggregator)
        {
            _aggregator = aggregator;
        }

        [HttpGet]
        public async Task<ActionResult<List<ServiceStatusDto>>> GetAll(CancellationToken cancellationToken)
        {
            var results = await _aggregator.GetAllAsync(cancellationToken);
            return Ok(results);
        }

        [HttpGet("{serviceName}")]
        public async Task<ActionResult<ServiceStatusDto>> Get(string serviceName, CancellationToken cancellationToken)
        {
            var provider = _aggregator.FindProvider(serviceName);
            if (provider == null)
                return NotFound();

            var result = await provider.GetStatusAsync(cancellationToken);
            return Ok(result);
        }

        [HttpPost("{serviceName}/run")]
        public async Task<ActionResult> Run(string serviceName, CancellationToken cancellationToken)
        {
            var provider = _aggregator.FindProvider(serviceName);
            if (provider == null)
                return NotFound();

            var started = await provider.TryRunAsync(cancellationToken);
            if (!started)
                return StatusCode(503, new { started = false, reason = "unsupported_or_failed" });

            return Accepted(new { started = true });
        }
    }
}
