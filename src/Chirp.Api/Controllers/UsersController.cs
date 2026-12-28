using Chirp.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController : ApiControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>Returns a user's profile and their posts, newest first.</summary>
    [HttpGet("{handle}")]
    public IActionResult GetProfile(string handle)
    {
        var profile = _userService.GetProfile(handle, CurrentUserId);
        return Ok(new { user = profile.User, posts = profile.Posts });
    }

    /// <summary>Toggles whether the authenticated user follows the given user.</summary>
    [HttpPost("{handle}/follow")]
    public IActionResult ToggleFollow(string handle)
    {
        return Ok(_userService.ToggleFollow(handle, CurrentUserId));
    }
}
