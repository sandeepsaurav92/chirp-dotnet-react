using Chirp.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/posts")]
public sealed class PostsController : ApiControllerBase
{
    private readonly IPostService _postService;

    public PostsController(IPostService postService)
    {
        _postService = postService;
    }

    /// <summary>Creates a post as the authenticated user. Maximum 280 characters.</summary>
    [HttpPost]
    public IActionResult CreatePost([FromBody] CreatePostRequest? request)
    {
        var post = _postService.CreatePost(CurrentUserId, request?.Text);
        return Ok(post);
    }

    /// <summary>Toggles the authenticated user's like on a post.</summary>
    [HttpPost("{id}/like")]
    public IActionResult ToggleLike(string id)
    {
        return Ok(_postService.ToggleLike(id, CurrentUserId));
    }

    /// <summary>Toggles the authenticated user's repost of a post.</summary>
    [HttpPost("{id}/repost")]
    public IActionResult ToggleRepost(string id)
    {
        return Ok(_postService.ToggleRepost(id, CurrentUserId));
    }

    /// <summary>Returns replies to a post, oldest first.</summary>
    [HttpGet("{id}/replies")]
    public IActionResult GetReplies(string id)
    {
        return Ok(new { posts = _postService.GetReplies(id, CurrentUserId) });
    }

    /// <summary>Replies to a post. Maximum 280 characters.</summary>
    [HttpPost("{id}/reply")]
    public IActionResult CreateReply(string id, [FromBody] CreatePostRequest? request)
    {
        var reply = _postService.CreateReply(id, CurrentUserId, request?.Text);
        return Ok(reply);
    }
}
