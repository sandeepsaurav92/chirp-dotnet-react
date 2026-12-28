using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>The authenticated user's id, taken from the JWT subject claim.</summary>
    protected string CurrentUserId =>
        User.FindFirstValue("sub")
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Authenticated user id claim is missing.");
}
