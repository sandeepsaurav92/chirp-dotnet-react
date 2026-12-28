using Chirp.Core;

namespace Chirp.Tests;

public sealed class CommunityPageTests
{
    private const string DemoUserId = "user-1"; // Sandeep, member of community-1/2, owns page-1

    private static (InMemoryChirpStore Store, CommunityService Communities, PageService Pages) Create()
    {
        var store = new InMemoryChirpStore();
        return (store, new CommunityService(store), new PageService(store));
    }

    [Fact]
    public void ListCommunities_ReturnsSeededWithJoinedFirst()
    {
        var (_, communities, _) = Create();

        var list = communities.ListCommunities(null, DemoUserId);

        Assert.Equal(4, list.Count);
        Assert.True(list[0].JoinedByMe);
        Assert.True(list[1].JoinedByMe);
        Assert.Contains(list, c => c.Name == "DotNet Developers" && c.MyRole == "member");
        Assert.Contains(list, c => c.Name == "AI Builders" && c.MyRole is null);
    }

    [Fact]
    public void ListCommunities_SearchFiltersByNamePurposeCategory()
    {
        var (_, communities, _) = Create();

        Assert.Single(communities.ListCommunities("traders", DemoUserId));
        Assert.Equal(2, communities.ListCommunities("Technology", DemoUserId).Count);
        Assert.Empty(communities.ListCommunities("no-such-topic", DemoUserId));
    }

    [Fact]
    public void CreateCommunity_CreatorBecomesAdminAndMember()
    {
        var (_, communities, _) = Create();

        var created = communities.CreateCommunity(
            DemoUserId, "Weekend Hackers", "Ship small things on weekends.", "Technology", "Demo or it did not happen.");

        Assert.Equal("admin", created.MyRole);
        Assert.True(created.JoinedByMe);
        Assert.Equal(1, created.MemberCount);
        Assert.Throws<ChirpConflictException>(() => communities.CreateCommunity(
            DemoUserId, "weekend hackers", "Duplicate name.", null, null));
        Assert.Throws<ChirpValidationException>(() => communities.CreateCommunity(
            DemoUserId, "", "No name.", null, null));
    }

    [Fact]
    public void JoinLeave_UpdatesMembershipAndCount()
    {
        var (_, communities, _) = Create();
        var before = communities.GetCommunity("community-4", DemoUserId).Community;

        var joined = communities.JoinCommunity("community-4", DemoUserId);
        Assert.True(joined.JoinedByMe);
        Assert.Equal("member", joined.MyRole);
        Assert.Equal(before.MemberCount + 1, joined.MemberCount);

        var left = communities.LeaveCommunity("community-4", DemoUserId);
        Assert.False(left.JoinedByMe);
        Assert.Equal(before.MemberCount, left.MemberCount);
    }

    [Fact]
    public void Leave_OwnerCannotLeaveOwnCommunity()
    {
        var (_, communities, _) = Create();
        var created = communities.CreateCommunity(DemoUserId, "Mine", "My space.", null, null);

        Assert.Throws<ChirpValidationException>(
            () => communities.LeaveCommunity(created.Id, DemoUserId));
    }

    [Fact]
    public void CommunityPost_MemberOnlyAndLabelledAndNotInMainTimeline()
    {
        var (store, communities, _) = Create();

        var post = communities.CreateCommunityPost(
            "community-1", DemoUserId, "Hello DotNet Developers!");
        Assert.Equal("DotNet Developers", post.Community?.Name);

        var feed = communities.GetCommunityPosts("community-1", DemoUserId);
        Assert.Equal(post.Id, feed[0].Id);

        var timeline = new PostService(store).GetTimeline(DemoUserId);
        Assert.DoesNotContain(timeline, p => p.Id == post.Id);
        Assert.Equal(18, timeline.Count);

        // Demo user is not a member of AI Builders.
        Assert.Throws<ChirpForbiddenException>(() => communities.CreateCommunityPost(
            "community-4", DemoUserId, "Let me in"));
    }

    [Fact]
    public void PromoteModerator_AdminOnlyAndMemberOnly()
    {
        var (store, communities, _) = Create();
        var created = communities.CreateCommunity(DemoUserId, "Mods", "Moderation test.", null, null);
        var maya = store.FindUserByHandle("mayacodes")!;
        communities.JoinCommunity(created.Id, maya.Id);

        var updated = communities.PromoteModerator(created.Id, DemoUserId, "mayacodes");
        Assert.Equal("admin", updated.MyRole);
        Assert.Equal("moderator",
            communities.ListCommunities("Mods", maya.Id).Single().MyRole);

        Assert.Throws<ChirpForbiddenException>(
            () => communities.PromoteModerator(created.Id, maya.Id, "alexbuilds"));
        Assert.Throws<ChirpValidationException>(
            () => communities.PromoteModerator(created.Id, DemoUserId, "alexbuilds"));
    }

    [Fact]
    public void ListPages_ReturnsSeededWithOwnershipAndFollowState()
    {
        var (_, _, pages) = Create();

        var list = pages.ListPages(null, DemoUserId);

        Assert.Equal(4, list.Count);
        Assert.Equal("sandeepbuilds", list[0].Handle);
        Assert.Equal("owner", list[0].MyRole);
        Assert.Contains(list, p => p.Handle == "dotnetdaily" && p.FollowedByMe);
        Assert.Single(pages.ListPages("frontend", DemoUserId));
    }

    [Fact]
    public void CreatePage_ValidatesHandleAndUniqueness()
    {
        var (_, _, pages) = Create();

        var created = pages.CreatePage(
            DemoUserId, "Chirp Updates", "chirpupdates", "Product", "What is new in Chirp.");
        Assert.Equal("owner", created.MyRole);
        Assert.Equal(0, created.FollowerCount);

        Assert.Throws<ChirpConflictException>(() => pages.CreatePage(
            DemoUserId, "Copy", "dotnetdaily", null, null));
        Assert.Throws<ChirpConflictException>(() => pages.CreatePage(
            DemoUserId, "Copy", "sandeepsaurav92", null, null));
        Assert.Throws<ChirpValidationException>(() => pages.CreatePage(
            DemoUserId, "Bad", "no spaces!", null, null));
    }

    [Fact]
    public void FollowPage_TogglesAndOwnerCannotFollowOwn()
    {
        var (_, _, pages) = Create();
        var before = pages.GetPage("frontendweekly", DemoUserId).Page;

        var followed = pages.ToggleFollowPage("frontendweekly", DemoUserId);
        Assert.True(followed.FollowedByMe);
        Assert.Equal(before.FollowerCount + 1, followed.FollowerCount);

        var unfollowed = pages.ToggleFollowPage("frontendweekly", DemoUserId);
        Assert.False(unfollowed.FollowedByMe);
        Assert.Equal(before.FollowerCount, unfollowed.FollowerCount);

        Assert.Throws<ChirpValidationException>(
            () => pages.ToggleFollowPage("sandeepbuilds", DemoUserId));
    }

    [Fact]
    public void PagePost_OwnerAndAdminOnlyAndLabelledAndNotInMainTimeline()
    {
        var (store, _, pages) = Create();

        var post = pages.CreatePagePost("sandeepbuilds", DemoUserId, "Posting as my page.");
        Assert.Equal("sandeepbuilds", post.Page?.Handle);

        var feed = pages.GetPagePosts("sandeepbuilds", DemoUserId);
        Assert.Equal(post.Id, feed[0].Id);

        var timeline = new PostService(store).GetTimeline(DemoUserId);
        Assert.DoesNotContain(timeline, p => p.Id == post.Id);

        // Demo user neither owns nor admins DotNet Daily.
        Assert.Throws<ChirpForbiddenException>(
            () => pages.CreatePagePost("dotnetdaily", DemoUserId, "Not my page"));

        // Maya is an admin of DotNet Daily and can post as it.
        var maya = store.FindUserByHandle("mayacodes")!;
        var adminPost = pages.CreatePagePost("dotnetdaily", maya.Id, "Admin post.");
        Assert.Equal("dotnetdaily", adminPost.Page?.Handle);
    }

    [Fact]
    public void UnknownCommunityOrPage_ThrowsNotFound()
    {
        var (_, communities, pages) = Create();

        Assert.Throws<ChirpNotFoundException>(
            () => communities.GetCommunity("missing", DemoUserId));
        Assert.Throws<ChirpNotFoundException>(() => pages.GetPage("missing", DemoUserId));
    }
}
