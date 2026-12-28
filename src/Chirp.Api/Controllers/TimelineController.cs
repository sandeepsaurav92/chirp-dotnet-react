using Chirp.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/timeline")]
public sealed class TimelineController : ApiControllerBase
{
    private readonly IPostService _postService;

    public TimelineController(IPostService postService)
    {
        _postService = postService;
    }

    /// <summary>Returns all posts, newest first.</summary>
    [HttpGet]
    public IActionResult GetTimeline()
    {
        return Ok(new { posts = _postService.GetTimeline(CurrentUserId) });
    }
}
