using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using System;
using System.Threading.Tasks;
using VWare.Dashboard.Models;
using VWare.Dashboard.Services;

namespace VWare.Dashboard.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DashboardController : ControllerBase
    {
        private readonly ICalculatorRunner _runner;
        private readonly IHostEnvironment _env;

        public DashboardController(ICalculatorRunner runner, IHostEnvironment env)
        {
            _runner = runner;
            _env = env;
        }

        [HttpGet("status")]
        public ActionResult<StatusResponse> GetStatus()
        {
            return Ok(new StatusResponse
            {
                Running = _runner?.IsRunning ?? false,
                LastRunUtc = _runner?.LastRun,
                Environment = _env.EnvironmentName
            });
        }

        [HttpPost("run")]
        public ActionResult RunNow()
        {
            if (_runner == null)
                return StatusCode(500, new { error = "Runner not registered" });

            if (_runner.IsRunning)
                return Conflict(new { started = false, reason = "already_running" });

            // start in background to avoid blocking the request
            _ = Task.Run(async () =>
            {
                try
                {
                    await _runner.RunCalculatorAsync();
                }
                catch
                {
                    // TODO: log
                }
            });

            return Accepted(new { started = true, at = DateTime.UtcNow });
        }
    }
}