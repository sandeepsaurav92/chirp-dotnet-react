using Chirp.Core;

namespace Chirp.Tests;

public sealed class UserServiceTests
{
    private const string DemoUserId = "user-1";

    private static UserService CreateService() => new(new InMemoryChirpStore());

    [Fact]
    public void ToggleFollow_FollowsThenUnfollows()
    {
        var service = CreateService();
        var profileBefore = service.GetProfile("alexbuilds", DemoUserId);
        Assert.False(profileBefore.User.FollowedByMe);

        var followed = service.ToggleFollow("alexbuilds", DemoUserId);
        Assert.True(followed.FollowedByMe);
        Assert.Equal("alexbuilds", followed.Handle);
        Assert.Equal(profileBefore.User.Followers + 1, followed.Followers);

        var unfollowed = service.ToggleFollow("alexbuilds", DemoUserId);
        Assert.False(unfollowed.FollowedByMe);
        Assert.Equal(profileBefore.User.Followers, unfollowed.Followers);
    }

    [Fact]
    public void ToggleFollow_Self_ThrowsValidation()
    {
        var service = CreateService();

        Assert.Throws<ChirpValidationException>(
            () => service.ToggleFollow("sandeepsaurav92", DemoUserId));
    }

    [Fact]
    public void ToggleFollow_UnknownUser_ThrowsNotFound()
    {
        var service = CreateService();

        Assert.Throws<ChirpNotFoundException>(
            () => service.ToggleFollow("ghostuser", DemoUserId));
    }

    [Fact]
    public void GetProfile_ReturnsUserAndTheirPosts()
    {
        var service = CreateService();

        var profile = service.GetProfile("@mayacodes", DemoUserId);

        Assert.Equal("Maya Chen", profile.User.Name);
        Assert.True(profile.User.FollowedByMe);
        Assert.NotEmpty(profile.Posts);
        Assert.All(profile.Posts, p => Assert.Equal("mayacodes", p.Author.Handle));
    }

    [Fact]
    public void GetSuggestions_ExcludesSelfAndAlreadyFollowed()
    {
        var service = CreateService();

        var suggestions = service.GetSuggestions(DemoUserId);

        Assert.NotEmpty(suggestions);
        Assert.DoesNotContain(suggestions, u => u.Handle == "sandeepsaurav92");
        Assert.DoesNotContain(suggestions, u => u.Handle == "mayacodes");
        Assert.DoesNotContain(suggestions, u => u.Handle == "ananyacodes");
        Assert.DoesNotContain(suggestions, u => u.Handle == "sarahships");
        Assert.All(suggestions, u => Assert.False(u.FollowedByMe));
    }

    [Fact]
    public void SearchUsers_FindsByNameAndHandleCaseInsensitively()
    {
        var service = CreateService();

        var byName = service.SearchUsers("maya", DemoUserId);
        Assert.Contains(byName, u => u.Handle == "mayacodes");

        var byHandle = service.SearchUsers("SANDEEP", DemoUserId);
        Assert.Contains(byHandle, u => u.Handle == "sandeepsaurav92");
    }

    [Fact]
    public void SearchUsers_EmptyQuery_ReturnsNothing()
    {
        var service = CreateService();

        Assert.Empty(service.SearchUsers("", DemoUserId));
    }

    [Fact]
    public void UpdateAvatar_SetsAndClearsPhoto()
    {
        var service = CreateService();
        var dataUrl = "data:image/jpeg;base64," + new string('A', 5000);

        var updated = service.UpdateAvatar(DemoUserId, dataUrl);
        Assert.Equal(dataUrl, updated.AvatarUrl);
        Assert.Equal(dataUrl, service.GetProfile("sandeepsaurav92", DemoUserId).User.AvatarUrl);

        var cleared = service.UpdateAvatar(DemoUserId, null);
        Assert.Null(cleared.AvatarUrl);
    }

    [Fact]
    public void UpdateAvatar_UnknownUser_ThrowsNotFound()
    {
        var service = CreateService();
        Assert.Throws<ChirpNotFoundException>(() => service.UpdateAvatar("no-such-user", "data:image/png;base64,AAAA"));
    }

    [Fact]
    public void UpdateProfile_SavesFieldsAndNormalizesWebsite()
    {
        var service = CreateService();
        var updated = service.UpdateProfile(
            DemoUserId, "Sandeep Kumar", "Building Chirp.", "Bengaluru, India", "sandeepsaurav92.github.io");
        Assert.Equal("Sandeep Kumar", updated.Name);
        Assert.Equal("Bengaluru, India", updated.Location);
        Assert.Equal("https://sandeepsaurav92.github.io", updated.Website);
        var profile = service.GetProfile("sandeepsaurav92", DemoUserId).User;
        Assert.Equal("Building Chirp.", profile.Bio);
        Assert.Equal("Bengaluru, India", profile.Location);
    }

    [Theory]
    [InlineData("", "bio", null, null)]
    [InlineData("Name", "bio", null, "not a url")]
    [InlineData("Name", "bio", null, "https://nodot")]
    public void UpdateProfile_InvalidInput_Throws(string name, string bio, string? location, string? website)
    {
        var service = CreateService();
        Assert.Throws<ChirpValidationException>(
            () => service.UpdateProfile(DemoUserId, name, bio, location, website));
    }
}
