using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using VWare.SnappShop.Service.Options;

namespace VWare.SnappShop.Service.Controllers
{
    [ApiController]
    [Route("debug/snappshop")]
    public class DebugSnappshopController : ControllerBase
    {
        private readonly IHttpClientFactory _hcf;
        private readonly IOptions<SnappshopOptions> _opt;
        public DebugSnappshopController(IHttpClientFactory hcf, IOptions<SnappshopOptions> opt)
        {
            _hcf = hcf;
            _opt = opt;
        }

        [HttpGet("vendors")]
        public async Task<IActionResult> Vendors(CancellationToken ct)
        {
            var client = _hcf.CreateClient("Snappshop");

            var auth = Request.Headers["Authorization"].ToString();
            var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth.Substring("Bearer ".Length).Trim()
                : auth?.Trim();

            if (string.IsNullOrWhiteSpace(token))
            {
                token = _opt.Value.Token;
            }

            var ua = Request.Headers.UserAgent.ToString();
            if (string.IsNullOrWhiteSpace(ua))
            {
                ua = _opt.Value.UserAgent;
            }

            using var req = new HttpRequestMessage(HttpMethod.Get, "vendors");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.UserAgent.Clear();
            req.Headers.UserAgent.ParseAdd(ua);

            var resp = await client.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);

            return Ok(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body });
        }
    }
}
