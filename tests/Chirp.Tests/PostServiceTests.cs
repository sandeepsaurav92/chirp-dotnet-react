using Chirp.Core;

namespace Chirp.Tests;

public sealed class PostServiceTests
{
    private const string DemoUserId = "user-1";

    private static PostService CreateService() => new(new InMemoryChirpStore());

    [Fact]
    public void CreatePost_RejectsTextOver280Characters()
    {
        var service = CreateService();
        var text = new string('a', PostService.MaxPostLength + 1);

        Assert.Throws<ChirpValidationException>(() => service.CreatePost(DemoUserId, text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void CreatePost_RejectsEmptyText(string? text)
    {
        var service = CreateService();

        Assert.Throws<ChirpValidationException>(() => service.CreatePost(DemoUserId, text));
    }

    [Fact]
    public void CreatePost_AcceptsExactly280Characters()
    {
        var service = CreateService();
        var text = new string('a', PostService.MaxPostLength);

        var post = service.CreatePost(DemoUserId, text);

        Assert.Equal(text, post.Text);
        Assert.Equal("sandeepsaurav92", post.Author.Handle);
        Assert.Null(post.ReplyToId);
    }

    [Fact]
    public void ToggleLike_IncrementsThenDecrements()
    {
        var service = CreateService();
        var before = service.GetTimeline(DemoUserId).First(p => p.Id == "post-1");
        Assert.False(before.LikedByMe);

        var liked = service.ToggleLike("post-1", DemoUserId);
        Assert.True(liked.LikedByMe);
        Assert.Equal(before.Likes + 1, liked.Likes);

        var unliked = service.ToggleLike("post-1", DemoUserId);
        Assert.False(unliked.LikedByMe);
        Assert.Equal(before.Likes, unliked.Likes);
    }

    [Fact]
    public void ToggleRepost_IncrementsThenDecrements()
    {
        var service = CreateService();
        var before = service.GetTimeline(DemoUserId).First(p => p.Id == "post-1");

        var reposted = service.ToggleRepost("post-1", DemoUserId);
        Assert.True(reposted.RepostedByMe);
        Assert.Equal(before.Reposts + 1, reposted.Reposts);

        var undone = service.ToggleRepost("post-1", DemoUserId);
        Assert.False(undone.RepostedByMe);
        Assert.Equal(before.Reposts, undone.Reposts);
    }

    [Fact]
    public void ToggleLike_UnknownPost_ThrowsNotFound()
    {
        var service = CreateService();

        Assert.Throws<ChirpNotFoundException>(() => service.ToggleLike("nope", DemoUserId));
    }

    [Fact]
    public void GetTimeline_IsNewestFirstWithSeededPosts()
    {
        var service = CreateService();

        var timeline = service.GetTimeline(DemoUserId);

        Assert.Equal(18, timeline.Count);
        for (var i = 1; i < timeline.Count; i++)
        {
            Assert.True(timeline[i - 1].CreatedAt >= timeline[i].CreatedAt);
        }
    }

    [Fact]
    public void CreatePost_AppearsFirstInTimeline()
    {
        var service = CreateService();

        var created = service.CreatePost(DemoUserId, "Hello Chirp");
        var timeline = service.GetTimeline(DemoUserId);

        Assert.Equal(created.Id, timeline[0].Id);
    }

    [Fact]
    public void CreateReply_SetsReplyToIdAndIncrementsParentReplies()
    {
        var service = CreateService();
        var parentBefore = service.GetTimeline(DemoUserId).First(p => p.Id == "post-1");

        var reply = service.CreateReply("post-1", DemoUserId, "Great point");

        Assert.Equal("post-1", reply.ReplyToId);
        var parentAfter = service.GetTimeline(DemoUserId).First(p => p.Id == "post-1");
        Assert.Equal(parentBefore.Replies + 1, parentAfter.Replies);

        var replies = service.GetReplies("post-1", DemoUserId);
        Assert.Contains(replies, r => r.Id == reply.Id);
    }

    [Fact]
    public void SearchPosts_FindsTextCaseInsensitively()
    {
        var service = CreateService();

        var results = service.SearchPosts("#dotnet", DemoUserId);

        Assert.NotEmpty(results);
        Assert.All(results, p =>
            Assert.Contains("#DotNet", p.Text, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SearchPosts_EmptyQuery_ReturnsNothing()
    {
        var service = CreateService();

        Assert.Empty(service.SearchPosts("  ", DemoUserId));
    }
}
