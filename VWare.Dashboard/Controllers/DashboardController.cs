using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Concurrent;
using System.Linq;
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

        // In-memory thread-safe log store (new)
        private static readonly ConcurrentQueue<string> _logs = new();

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

        // New: GET /api/dashboard/logs
        [HttpGet("logs")]
        public ActionResult<string[]> GetLogs()
        {
            // Return newest first, limit to 100 entries
            var items = _logs.ToArray().Reverse().Take(100).ToArray();
            return Ok(items);
        }

        [HttpPost("run")]
        public ActionResult RunNow()
        {
            if (_runner == null)
                return StatusCode(500, new { error = "Runner not registered" });

            if (_runner.IsRunning)
            {
                _logs.Enqueue($"Run requested but already running at {DateTime.UtcNow:O}");
                return Conflict(new { started = false, reason = "already_running" });
            }

            _logs.Enqueue($"Run requested at {DateTime.UtcNow:O}");

            // Start the runner in background and record start/finish in logs
            _ = Task.Run(async () =>
            {
                try
                {
                    _logs.Enqueue($"Run started at {DateTime.UtcNow:O}");
                    await _runner.RunCalculatorAsync();
                    _logs.Enqueue($"Run completed at {DateTime.UtcNow:O}");
                }
                catch (Exception ex)
                {
                    _logs.Enqueue($"Run failed at {DateTime.UtcNow:O}: {ex.Message}");
                }
            });

            return Accepted(new { started = true, at = DateTime.UtcNow });
        }
    }
}