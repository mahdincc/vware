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
            return new StatusResponse
            {
                Running = _runner.IsRunning,
                LastRunUtc = _runner.LastRun,
                Environment = _env.EnvironmentName
            };
        }

        [HttpPost("run")]
        public ActionResult RunNow()
        {
            // Start the runner in background if not running
            if (!_runner.IsRunning)
            {
                _ = Task.Run(async () => await _runner.RunCalculatorAsync());
                return Accepted(new { started = true, at = DateTime.UtcNow });
            }
            return Conflict(new { started = false, reason = "already_running" });
        }
    }
}