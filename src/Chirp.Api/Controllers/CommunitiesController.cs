using Chirp.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chirp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/communities")]
public sealed class CommunitiesController : ApiControllerBase
{
    private readonly ICommunityService _communities;

    public CommunitiesController(ICommunityService communities)
    {
        _communities = communities;
    }

    /// <summary>Discovers communities, optionally filtered by ?q=. Joined ones come first.</summary>
    [HttpGet]
    public IActionResult List([FromQuery] string? q)
    {
        return Ok(new { communities = _communities.ListCommunities(q, CurrentUserId) });
    }

    /// <summary>Creates a community; the creator becomes its admin.</summary>
    [HttpPost]
    public IActionResult Create([FromBody] CreateCommunityRequest? request)
    {
        var community = _communities.CreateCommunity(
            CurrentUserId, request?.Name, request?.Purpose, request?.Category, request?.Rules);
        return Ok(community);
    }

    /// <summary>Community detail with its timeline feed.</summary>
    [HttpGet("{id}")]
    public IActionResult Get(string id)
    {
        return Ok(_communities.GetCommunity(id, CurrentUserId));
    }

    /// <summary>Joins a community as a member.</summary>
    [HttpPost("{id}/join")]
    public IActionResult Join(string id)
    {
        return Ok(_communities.JoinCommunity(id, CurrentUserId));
    }

    /// <summary>Leaves a community (the admin cannot leave their own).</summary>
    [HttpPost("{id}/leave")]
    public IActionResult Leave(string id)
    {
        return Ok(_communities.LeaveCommunity(id, CurrentUserId));
    }

    /// <summary>The community timeline, newest first.</summary>
    [HttpGet("{id}/posts")]
    public IActionResult Posts(string id)
    {
        return Ok(new { posts = _communities.GetCommunityPosts(id, CurrentUserId) });
    }

    /// <summary>Posts into the community timeline. Members only.</summary>
    [HttpPost("{id}/posts")]
    public IActionResult CreatePost(string id, [FromBody] CreatePostRequest? request)
    {
        return Ok(_communities.CreateCommunityPost(id, CurrentUserId, request?.Text));
    }

    /// <summary>Promotes a member to moderator. Admin only.</summary>
    [HttpPost("{id}/moderators")]
    public IActionResult PromoteModerator(string id, [FromBody] PromoteModeratorRequest? request)
    {
        return Ok(_communities.PromoteModerator(id, CurrentUserId, request?.Handle));
    }
}
