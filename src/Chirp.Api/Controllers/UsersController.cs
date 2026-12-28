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

    /// <summary>Updates the authenticated user's name, bio, location and website.</summary>
    [HttpPut("me/profile")]
    public IActionResult UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        return Ok(_userService.UpdateProfile(
            CurrentUserId, request.Name ?? string.Empty, request.Bio ?? string.Empty,
            request.Location, request.Website));
    }

    private const long MaxAvatarBytes = 2 * 1024 * 1024;

    /// <summary>
    /// Uploads the authenticated user's profile photo (multipart form field
    /// "file"). JPEG/PNG/WebP up to 2 MB; stored as a base64 data URL in
    /// the database. Returns the updated user.
    /// </summary>
    [HttpPut("me/avatar")]
    [RequestSizeLimit(MaxAvatarBytes + 65536)]
    public async Task<IActionResult> UploadAvatar(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            throw new ChirpValidationException("Choose a photo to upload.");
        }
        if (file.Length > MaxAvatarBytes)
        {
            throw new ChirpValidationException("Profile photo must be 2 MB or smaller.");
        }

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        var bytes = stream.ToArray();
        var contentType = DetectImageType(bytes)
            ?? throw new ChirpValidationException("Profile photo must be a JPEG, PNG or WebP image.");

        var dataUrl = $"data:{contentType};base64,{Convert.ToBase64String(bytes)}";
        return Ok(_userService.UpdateAvatar(CurrentUserId, dataUrl));
    }

    /// <summary>Removes the authenticated user's profile photo.</summary>
    [HttpDelete("me/avatar")]
    public IActionResult RemoveAvatar()
    {
        return Ok(_userService.UpdateAvatar(CurrentUserId, null));
    }

    // Trust the file signature, not the client-supplied content type.
    private static string? DetectImageType(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
        {
            return "image/jpeg";
        }
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47
            && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A)
        {
            return "image/png";
        }
        if (b.Length >= 12
            && b[0] == (byte)'R' && b[1] == (byte)'I' && b[2] == (byte)'F' && b[3] == (byte)'F'
            && b[8] == (byte)'W' && b[9] == (byte)'E' && b[10] == (byte)'B' && b[11] == (byte)'P')
        {
            return "image/webp";
        }
        return null;
    }

    /// <summary>Toggles whether the authenticated user follows the given user.</summary>
    [HttpPost("{handle}/follow")]
    public IActionResult ToggleFollow(string handle)
    {
        return Ok(_userService.ToggleFollow(handle, CurrentUserId));
    }
}
