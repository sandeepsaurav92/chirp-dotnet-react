using Chirp.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/pages")]
public sealed class PagesController : ApiControllerBase
{
    private readonly IPageService _pages;

    public PagesController(IPageService pages)
    {
        _pages = pages;
    }

    /// <summary>Discovers brand/creator pages, optionally filtered by ?q=.</summary>
    [HttpGet]
    public IActionResult List([FromQuery] string? q)
    {
        return Ok(new { pages = _pages.ListPages(q, CurrentUserId) });
    }

    /// <summary>Creates a page; the creator becomes its owner.</summary>
    [HttpPost]
    public IActionResult Create([FromBody] CreatePageRequest? request)
    {
        var page = _pages.CreatePage(
            CurrentUserId, request?.Name, request?.Handle, request?.Category, request?.Bio);
        return Ok(page);
    }

    /// <summary>Page profile with its timeline.</summary>
    [HttpGet("{handle}")]
    public IActionResult Get(string handle)
    {
        return Ok(_pages.GetPage(handle, CurrentUserId));
    }

    /// <summary>Toggles following a page.</summary>
    [HttpPost("{handle}/follow")]
    public IActionResult Follow(string handle)
    {
        return Ok(_pages.ToggleFollowPage(handle, CurrentUserId));
    }

    /// <summary>The page timeline, newest first.</summary>
    [HttpGet("{handle}/posts")]
    public IActionResult Posts(string handle)
    {
        return Ok(new { posts = _pages.GetPagePosts(handle, CurrentUserId) });
    }

    /// <summary>Posts as the page. Owner and admins only.</summary>
    [HttpPost("{handle}/posts")]
    public IActionResult CreatePost(string handle, [FromBody] CreatePostRequest? request)
    {
        return Ok(_pages.CreatePagePost(handle, CurrentUserId, request?.Text));
    }
}
