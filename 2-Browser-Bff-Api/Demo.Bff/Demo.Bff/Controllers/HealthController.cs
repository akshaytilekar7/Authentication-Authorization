using Microsoft.AspNetCore.Mvc;

namespace Demo.Bff.Controllers
{
    [ApiController]
    [Route("bff/health")]
    public class HealthController : ControllerBase
    {
        [HttpGet]
        public IActionResult Get() => Ok(new { status = "ok", service = "Demo.Bff" });
    }
}
