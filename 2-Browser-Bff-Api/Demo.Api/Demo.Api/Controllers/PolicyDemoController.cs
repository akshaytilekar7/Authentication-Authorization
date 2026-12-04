using Demo.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Demo.Api.Controllers;

[ApiController]
public class PolicyDemoController : ControllerBase
{
    // Needs realm role admin (what the user is).
    [HttpGet("admin/ping")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    public IActionResult AdminPing() => Ok(new { Message = "You are admin" });
}
