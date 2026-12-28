using Chirp.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

/// <summary>Search, trends, who-to-follow suggestions, and notifications.</summary>
[ApiController]
[Authorize]
[Route("api")]
public sealed class DiscoveryController : ApiControllerBase
{
    private readonly IPostService _postService;
    private readonly IUserService _userService;
    private readonly IDiscoveryService _discoveryService;

    public DiscoveryController(
        IPostService postService,
        IUserService userService,
        IDiscoveryService discoveryService)
    {
        _postService = postService;
        _userService = userService;
        _discoveryService = discoveryService;
    }

    /// <summary>Searches users (name, handle, bio) and posts (text). Case-insensitive.</summary>
    [HttpGet("search")]
    public IActionResult Search([FromQuery] string? q)
    {
        var query = q ?? string.Empty;
        return Ok(new
        {
            users = _userService.SearchUsers(query, CurrentUserId),
            posts = _postService.SearchPosts(query, CurrentUserId),
        });
    }

    [HttpGet("trends")]
    public IActionResult GetTrends()
    {
        return Ok(new { trends = _discoveryService.GetTrends() });
    }

    /// <summary>Who to follow: users the authenticated user does not follow yet.</summary>
    [HttpGet("suggestions")]
    public IActionResult GetSuggestions()
    {
        return Ok(new { users = _userService.GetSuggestions(CurrentUserId) });
    }

    [HttpGet("notifications")]
    public IActionResult GetNotifications()
    {
        return Ok(new { notifications = _discoveryService.GetNotifications() });
    }
}
