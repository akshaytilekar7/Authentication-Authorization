using Demo.Api.Auth;
using Demo.Api.Cases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Demo.Api.Controllers;

[ApiController]
[Route("cases")]
public class CasesController(CaseStore store, IAuthorizationService authorization) : ControllerBase
{
    // Scope case.read: list. Admin sees all, everyone else only their own.
    [HttpGet]
    [Authorize(Policy = AuthPolicies.CaseRead)]
    public IActionResult List()
    {
        var all = store.All();
        if (User.HasClaim(AuthClaims.Role, "admin"))
        {
            return Ok(all);
        }

        var userId = User.FindFirst(AuthClaims.UserId)?.Value;
        return Ok(all.Where(c => c.OwnerId == userId));
    }

    // Scope case.read + ownership: 404 if missing, 403 if it belongs to someone else.
    [HttpGet("{id:guid}")]
    [Authorize(Policy = AuthPolicies.CaseRead)]
    public async Task<IActionResult> Get(Guid id)
    {
        var item = store.Find(id);
        if (item is null)
        {
            return NotFound();
        }

        var result = await authorization.AuthorizeAsync(User, item, AuthPolicies.CaseOwner);
        return result.Succeeded ? Ok(item) : Forbid();
    }

    // Scope case.write: the owner is always the caller (never taken from the request body).
    [HttpPost]
    [Authorize(Policy = AuthPolicies.CaseWrite)]
    public IActionResult Create(CreateCaseRequest request)
    {
        var userId = User.FindFirst(AuthClaims.UserId)?.Value;
        if (userId is null)
        {
            return Forbid();
        }

        var item = store.Add(userId, request.Title);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
    }
}
