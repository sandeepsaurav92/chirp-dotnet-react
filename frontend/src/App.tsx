import { useCallback, useEffect, useRef, useState } from 'react';
import { api, ApiError, clearSession, getToken, setUnauthorizedHandler, TOKEN_KEY, USER_KEY } from './api';
import LoginPage from './LoginPage';
import type { Community, NotificationItem, PageProfile, Post, Trend, User } from './types';
import {
  Avatar, BellIcon, BirdMark, CommunityIcon, ComposeBox, EmptyState, FollowButton, formatCount,
  HomeIcon, PageIcon, PostCard, SearchIcon, Spinner, timeAgo, UserIcon, UserRow, VerifiedBadge,
  type PostCardHandlers,
} from './components';
import {
  CommunityCard, CreateCommunityForm, CreatePageForm, PageCard, RoleBadge,
} from './CommunitiesPages';

type View =
  | { name: 'home' }
  | { name: 'explore' }
  | { name: 'notifications' }
  | { name: 'profile'; handle: string }
  | { name: 'communities' }
  | { name: 'community'; id: string }
  | { name: 'pages' }
  | { name: 'page'; handle: string };

function loadStoredUser(): User | null {
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as User) : null;
  } catch {
    return null;
  }
}

/** Downscale an image file to at most 512px and re-encode as JPEG. */
async function resizeImage(file: File): Promise<Blob> {
  const bitmap = await createImageBitmap(file);
  const scale = Math.min(1, 512 / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  const ctx = canvas.getContext('2d');
  if (!ctx) throw new Error('Could not process that image.');
  ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  return new Promise((resolve, reject) =>
    canvas.toBlob(
      (blob) => (blob ? resolve(blob) : reject(new Error('Could not process that image.'))),
      'image/jpeg',
      0.85,
    ),
  );
}

export default function App() {
  const [me, setMe] = useState<User | null>(() => (getToken() ? loadStoredUser() : null));
  const [view, setView] = useState<View>({ name: 'home' });
  const [error, setError] = useState<string | null>(null);

  const [timeline, setTimeline] = useState<Post[]>([]);
  const [timelineLoading, setTimelineLoading] = useState(false);
  const [homeTab, setHomeTab] = useState<'for-you' | 'following'>('for-you');

  const [trends, setTrends] = useState<Trend[]>([]);
  const [suggestions, setSuggestions] = useState<User[]>([]);

  const [searchQuery, setSearchQuery] = useState('');
  const [searchUsers, setSearchUsers] = useState<User[]>([]);
  const [searchPosts, setSearchPosts] = useState<Post[]>([]);
  const [searchLoading, setSearchLoading] = useState(false);
  const [searchDone, setSearchDone] = useState(false);

  const [notifications, setNotifications] = useState<NotificationItem[]>([]);
  const [notificationsLoading, setNotificationsLoading] = useState(false);

  const [profileUser, setProfileUser] = useState<User | null>(null);
  const [profilePosts, setProfilePosts] = useState<Post[]>([]);
  const [profileLoading, setProfileLoading] = useState(false);
  const [avatarBusy, setAvatarBusy] = useState(false);
  const [avatarPreview, setAvatarPreview] = useState<string | null>(null);
  const avatarInputRef = useRef<HTMLInputElement>(null);
  const [editProfileOpen, setEditProfileOpen] = useState(false);
  const [profileForm, setProfileForm] = useState({ name: '', bio: '', location: '', website: '' });
  const [profileSaving, setProfileSaving] = useState(false);

  const [replyTarget, setReplyTarget] = useState<Post | null>(null);
  const [expandedReplies, setExpandedReplies] = useState<Record<string, Post[]>>({});
  const [repliesLoading, setRepliesLoading] = useState<string | null>(null);
  const [followBusy, setFollowBusy] = useState<string | null>(null);

  const [communities, setCommunities] = useState<Community[]>([]);
  const [communitiesLoading, setCommunitiesLoading] = useState(false);
  const [communityQuery, setCommunityQuery] = useState('');
  const [activeCommunity, setActiveCommunity] = useState<Community | null>(null);
  const [communityPosts, setCommunityPosts] = useState<Post[]>([]);
  const [communityLoading, setCommunityLoading] = useState(false);
  const [communityBusy, setCommunityBusy] = useState<string | null>(null);
  const [moderatorHandle, setModeratorHandle] = useState('');
  const [audience, setAudience] = useState('everyone');

  const [pages, setPages] = useState<PageProfile[]>([]);
  const [pagesLoading, setPagesLoading] = useState(false);
  const [pageQuery, setPageQuery] = useState('');
  const [activePage, setActivePage] = useState<PageProfile | null>(null);
  const [pagePosts, setPagePosts] = useState<Post[]>([]);
  const [pageLoading, setPageLoading] = useState(false);
  const [pageBusy, setPageBusy] = useState<string | null>(null);
  const [accountMenuOpen, setAccountMenuOpen] = useState(false);

  const reportError = useCallback((err: unknown) => {
    if (err instanceof ApiError && err.status === 401) return; // handled by sign-out
    setError(err instanceof Error ? err.message : 'Something went wrong. Please try again.');
  }, []);

  const signOut = useCallback(() => {
    setAccountMenuOpen(false);
    clearSession();
    setMe(null);
    setView({ name: 'home' });
    setTimeline([]);
    setProfileUser(null);
  }, []);

  useEffect(() => {
    setUnauthorizedHandler(() => {
      setMe(null);
      setView({ name: 'home' });
    });
  }, []);

  /* ----- data loading ----- */

  const loadTimeline = useCallback(async () => {
    setTimelineLoading(true);
    try {
      const { posts } = await api.timeline();
      setTimeline(posts);
    } catch (err) {
      reportError(err);
    } finally {
      setTimelineLoading(false);
    }
  }, [reportError]);

  const loadSidebar = useCallback(async () => {
    try {
      const [trendRes, suggestionRes] = await Promise.all([api.trends(), api.suggestions()]);
      setTrends(trendRes.trends);
      setSuggestions(suggestionRes.users);
    } catch (err) {
      reportError(err);
    }
  }, [reportError]);

  const loadCommunities = useCallback(async (q = '') => {
    setCommunitiesLoading(true);
    try {
      const { communities: list } = await api.communities(q);
      setCommunities(list);
    } catch (err) {
      reportError(err);
    } finally {
      setCommunitiesLoading(false);
    }
  }, [reportError]);

  const loadPages = useCallback(async (q = '') => {
    setPagesLoading(true);
    try {
      const { pages: list } = await api.pages(q);
      setPages(list);
    } catch (err) {
      reportError(err);
    } finally {
      setPagesLoading(false);
    }
  }, [reportError]);

  useEffect(() => {
    if (me) {
      void loadTimeline();
      void loadSidebar();
      void loadCommunities();
    }
  }, [me, loadTimeline, loadSidebar, loadCommunities]);

  const runSearch = useCallback(
    async (q: string) => {
      const query = q.trim();
      setSearchQuery(q);
      setView({ name: 'explore' });
      if (!query) {
        setSearchUsers([]);
        setSearchPosts([]);
        setSearchDone(false);
        return;
      }
      setSearchLoading(true);
      try {
        const result = await api.search(query);
        setSearchUsers(result.users);
        setSearchPosts(result.posts);
        setSearchDone(true);
      } catch (err) {
        reportError(err);
      } finally {
        setSearchLoading(false);
      }
    },
    [reportError],
  );

  const openProfile = useCallback(
    async (handle: string) => {
      setView({ name: 'profile', handle });
      setProfileLoading(true);
      setProfileUser(null);
      setProfilePosts([]);
      try {
        const result = await api.user(handle);
        setProfileUser(result.user);
        setProfilePosts(result.posts);
      } catch (err) {
        reportError(err);
      } finally {
        setProfileLoading(false);
      }
    },
    [reportError],
  );

  const openNotifications = useCallback(async () => {
    setView({ name: 'notifications' });
    setNotificationsLoading(true);
    try {
      const result = await api.notifications();
      setNotifications(result.notifications);
    } catch (err) {
      reportError(err);
    } finally {
      setNotificationsLoading(false);
    }
  }, [reportError]);

  const openCommunity = useCallback(
    async (id: string) => {
      setView({ name: 'community', id });
      setCommunityLoading(true);
      setActiveCommunity(null);
      setCommunityPosts([]);
      try {
        const result = await api.community(id);
        setActiveCommunity(result.community);
        setCommunityPosts(result.posts);
        setCommunities((list) =>
          list.map((c) => (c.id === result.community.id ? result.community : c)));
      } catch (err) {
        reportError(err);
      } finally {
        setCommunityLoading(false);
      }
    },
    [reportError],
  );

  const toggleJoinCommunity = useCallback(
    async (community: Community) => {
      setCommunityBusy(community.id);
      try {
        const result = community.joinedByMe
          ? await api.leaveCommunity(community.id)
          : await api.joinCommunity(community.id);
        const apply = (c: Community): Community =>
          c.id === result.id
            ? { ...c, joinedByMe: result.joinedByMe, memberCount: result.memberCount, myRole: result.myRole }
            : c;
        setCommunities((list) => list.map(apply));
        setActiveCommunity((c) => (c ? apply(c) : c));
        if (!result.joinedByMe && audience === community.id) setAudience('everyone');
      } catch (err) {
        reportError(err);
      } finally {
        setCommunityBusy(null);
      }
    },
    [audience, reportError],
  );

  const openPage = useCallback(
    async (handle: string) => {
      setView({ name: 'page', handle });
      setPageLoading(true);
      setActivePage(null);
      setPagePosts([]);
      try {
        const result = await api.page(handle);
        setActivePage(result.page);
        setPagePosts(result.posts);
        setPages((list) => list.map((pg) => (pg.handle === result.page.handle ? result.page : pg)));
      } catch (err) {
        reportError(err);
      } finally {
        setPageLoading(false);
      }
    },
    [reportError],
  );

  const toggleFollowPage = useCallback(
    async (page: PageProfile) => {
      setPageBusy(page.handle);
      try {
        const result = await api.followPage(page.handle);
        const apply = (pg: PageProfile): PageProfile =>
          pg.handle === result.handle
            ? { ...pg, followedByMe: result.followedByMe, followerCount: result.followerCount }
            : pg;
        setPages((list) => list.map(apply));
        setActivePage((pg) => (pg ? apply(pg) : pg));
      } catch (err) {
        reportError(err);
      } finally {
        setPageBusy(null);
      }
    },
    [reportError],
  );

  /* ----- post mutations (shared across every list on screen) ----- */

  const replacePost = useCallback((updated: Post) => {
    const swap = (list: Post[]) => list.map((p) => (p.id === updated.id ? updated : p));
    setTimeline(swap);
    setProfilePosts(swap);
    setSearchPosts(swap);
    setCommunityPosts(swap);
    setPagePosts(swap);
    setExpandedReplies((prev) => {
      const next: Record<string, Post[]> = {};
      for (const [key, list] of Object.entries(prev)) next[key] = swap(list);
      return next;
    });
  }, []);

  const toggleLike = useCallback(
    async (post: Post) => {
      try {
        replacePost(await api.like(post.id));
      } catch (err) {
        reportError(err);
      }
    },
    [replacePost, reportError],
  );

  const toggleRepost = useCallback(
    async (post: Post) => {
      try {
        replacePost(await api.repost(post.id));
      } catch (err) {
        reportError(err);
      }
    },
    [replacePost, reportError],
  );

  const toggleReplies = useCallback(
    async (post: Post) => {
      const key = String(post.id);
      if (expandedReplies[key]) {
        setExpandedReplies((prev) => {
          const next = { ...prev };
          delete next[key];
          return next;
        });
        return;
      }
      setRepliesLoading(key);
      try {
        const { posts } = await api.replies(post.id);
        setExpandedReplies((prev) => ({ ...prev, [key]: posts }));
      } catch (err) {
        reportError(err);
      } finally {
        setRepliesLoading(null);
      }
    },
    [expandedReplies, reportError],
  );

  const submitReply = useCallback(
    async (text: string) => {
      if (!replyTarget) return;
      const reply = await api.reply(replyTarget.id, text);
      const parent = { ...replyTarget, replies: replyTarget.replies + 1 };
      replacePost(parent);
      setExpandedReplies((prev) => {
        const key = String(replyTarget.id);
        return prev[key] ? { ...prev, [key]: [...prev[key], reply] } : prev;
      });
      setReplyTarget(null);
    },
    [replyTarget, replacePost],
  );

  const handlers: PostCardHandlers = {
    onLike: (post) => void toggleLike(post),
    onRepost: (post) => void toggleRepost(post),
    onReply: (post) => setReplyTarget(post),
    onOpenProfile: (handle) => void openProfile(handle),
    onToggleReplies: (post) => void toggleReplies(post),
    onOpenCommunity: (id) => void openCommunity(id),
    onOpenPage: (handle) => void openPage(handle),
  };

  /* ----- follow / unfollow (who-to-follow, profile, search) ----- */

  const toggleFollow = useCallback(
    async (user: User) => {
      setFollowBusy(user.handle);
      try {
        const result = await api.follow(user.handle);
        const apply = (u: User): User =>
          u.handle === result.handle
            ? { ...u, followedByMe: result.followedByMe, followers: result.followers }
            : u;
        setSuggestions((list) => list.map(apply));
        setSearchUsers((list) => list.map(apply));
        setProfileUser((u) => (u ? apply(u) : u));
      } catch (err) {
        reportError(err);
      } finally {
        setFollowBusy(null);
      }
    },
    [reportError],
  );

  /* ----- profile photo ----- */

  const applyAvatar = useCallback((updated: User) => {
    setMe((prev) => {
      if (!prev) return prev;
      const next = { ...prev, avatarUrl: updated.avatarUrl ?? null };
      localStorage.setItem(USER_KEY, JSON.stringify(next));
      return next;
    });
    setProfileUser((u) => (u && u.handle === updated.handle ? { ...u, avatarUrl: updated.avatarUrl ?? null } : u));
    const patchPost = (post: Post): Post =>
      post.author.handle === updated.handle
        ? { ...post, author: { ...post.author, avatarUrl: updated.avatarUrl ?? null } }
        : post;
    setTimeline((list) => list.map(patchPost));
    setProfilePosts((list) => list.map(patchPost));
    setSearchPosts((list) => list.map(patchPost));
  }, []);

  const onAvatarFile = useCallback(
    async (file: File | undefined) => {
      if (!file) return;
      if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
        setError('Profile photo must be a JPEG, PNG or WebP image.');
        return;
      }
      setAvatarBusy(true);
      setError(null);
      try {
        const resized = await resizeImage(file);
        setAvatarPreview(URL.createObjectURL(resized));
        const updated = await api.uploadAvatar(resized);
        applyAvatar(updated);
      } catch (err) {
        reportError(err);
      } finally {
        setAvatarPreview(null);
        setAvatarBusy(false);
        if (avatarInputRef.current) avatarInputRef.current.value = '';
      }
    },
    [applyAvatar, reportError],
  );

  const onRemoveAvatar = useCallback(async () => {
    setAvatarBusy(true);
    try {
      applyAvatar(await api.removeAvatar());
    } catch (err) {
      reportError(err);
    } finally {
      setAvatarBusy(false);
    }
  }, [applyAvatar, reportError]);

  const openEditProfile = useCallback(() => {
    setProfileForm({
      name: me?.name ?? '',
      bio: me?.bio ?? '',
      location: me?.location ?? '',
      website: me?.website ?? '',
    });
    setEditProfileOpen(true);
  }, [me]);

  const saveProfile = useCallback(async () => {
    setProfileSaving(true);
    setError(null);
    try {
      const updated = await api.updateProfile(profileForm);
      setMe((prev) => {
        if (!prev) return prev;
        const next = { ...prev, ...updated };
        localStorage.setItem(USER_KEY, JSON.stringify(next));
        return next;
      });
      setProfileUser((u) => (u && u.handle === updated.handle ? { ...u, ...updated } : u));
      const patchPost = (post: Post): Post =>
        post.author.handle === updated.handle
          ? { ...post, author: { ...post.author, name: updated.name } }
          : post;
      setTimeline((list) => list.map(patchPost));
      setProfilePosts((list) => list.map(patchPost));
      setEditProfileOpen(false);
    } catch (err) {
      reportError(err);
    } finally {
      setProfileSaving(false);
    }
  }, [profileForm, reportError]);


  if (!me) {
    return (
      <LoginPage
        onSignedIn={(user, token) => {
          localStorage.setItem(TOKEN_KEY, token);
          localStorage.setItem(USER_KEY, JSON.stringify(user));
          setMe(user);
          setView({ name: 'home' });
        }}
      />
    );
  }

  const renderPostWithReplies = (post: Post) => {
    const key = String(post.id);
    const replies = expandedReplies[key];
    return (
      <div key={key} className="post-block">
        <PostCard post={post} handlers={handlers} repliesExpanded={!!replies} />
        {repliesLoading === key && <Spinner label="Loading replies..." />}
        {replies && (
          <div className="replies">
            {replies.length === 0 ? (
              <p className="muted replies-empty">No replies yet. Be the first to reply.</p>
            ) : (
              replies.map((reply) => <PostCard key={String(reply.id)} post={reply} handlers={handlers} />)
            )}
          </div>
        )}
      </div>
    );
  };

  return (
    <div className="layout">
      {/* ---------- left sidebar ---------- */}
      <header className="sidebar">
        <div className="sidebar-inner">
          <button className="logo" onClick={() => setView({ name: 'home' })} aria-label="Chirp home">
            <BirdMark />
            <span className="logo-text">Chirp</span>
          </button>
          <nav>
            <NavItem
              icon={<HomeIcon />} label="Home" active={view.name === 'home'}
              onClick={() => setView({ name: 'home' })}
            />
            <NavItem
              icon={<SearchIcon />} label="Explore" active={view.name === 'explore'}
              onClick={() => setView({ name: 'explore' })}
            />
            <NavItem
              icon={<BellIcon />} label="Notifications" active={view.name === 'notifications'}
              onClick={() => void openNotifications()}
            />
            <NavItem
              icon={<CommunityIcon />} label="Communities"
              active={view.name === 'communities' || view.name === 'community'}
              onClick={() => { setView({ name: 'communities' }); void loadCommunities(communityQuery); }}
            />
            <NavItem
              icon={<PageIcon />} label="Pages"
              active={view.name === 'pages' || view.name === 'page'}
              onClick={() => { setView({ name: 'pages' }); void loadPages(pageQuery); }}
            />
            <NavItem
              icon={<UserIcon />} label="Profile"
              active={view.name === 'profile' && view.handle === me.handle}
              onClick={() => void openProfile(me.handle)}
            />
          </nav>
          {communities.some((c) => c.joinedByMe) && (
            <div className="pinned-communities">
              <div className="pinned-title">Your communities</div>
              {communities.filter((c) => c.joinedByMe).map((c) => (
                <button
                  key={c.id}
                  className={`pinned-item${view.name === 'community' && view.id === c.id ? ' active' : ''}`}
                  onClick={() => void openCommunity(c.id)}
                >
                  <span className="pinned-dot" style={{ background: c.avatarColor }} />
                  <span className="pinned-name">{c.name}</span>
                </button>
              ))}
            </div>
          )}
          <button
            className="btn-post"
            onClick={() => {
              setView({ name: 'home' });
              window.setTimeout(() => document.getElementById('compose-input')?.focus(), 50);
            }}
          >
            Post
          </button>
          <div className="user-chip-wrap">
            {accountMenuOpen && (
              <div className="account-menu" role="menu" aria-label="Account menu">
                <div className="account-menu-head">
                  <Avatar name={me.name} color={me.avatarColor} avatarUrl={me.avatarUrl} />
                  <span className="user-chip-text">
                    <span className="user-chip-name">{me.name}</span>
                    <span className="muted">@{me.handle}</span>
                  </span>
                </div>
                <button
                  className="account-menu-item" role="menuitem"
                  onClick={() => { setAccountMenuOpen(false); void openProfile(me.handle); }}
                >
                  Profile
                </button>
                <button className="account-menu-item danger" role="menuitem" onClick={signOut}>
                  Log out @{me.handle}
                </button>
              </div>
            )}
            <div className="user-chip">
              <button
                className="user-chip-main" aria-haspopup="menu" aria-expanded={accountMenuOpen}
                aria-label="Account menu"
                onClick={() => setAccountMenuOpen((open) => !open)}
              >
                <Avatar name={me.name} color={me.avatarColor} avatarUrl={me.avatarUrl} />
                <span className="user-chip-text">
                  <span className="user-chip-name">{me.name}</span>
                  <span className="muted">@{me.handle}</span>
                </span>
                <span className="user-chip-dots" aria-hidden="true">•••</span>
              </button>
              <button className="btn-signout" onClick={signOut}>Sign out</button>
            </div>
          </div>
        </div>
      </header>

      {/* ---------- center column ---------- */}
      <main className="center">
        {error && (
          <div className="error-banner" role="alert">
            <span>{error}</span>
            <button aria-label="Dismiss" onClick={() => setError(null)}>×</button>
          </div>
        )}

        {view.name === 'home' && (
          <>
            <div className="tabs" role="tablist">
              <button
                role="tab" aria-selected={homeTab === 'for-you'}
                className={homeTab === 'for-you' ? 'tab active' : 'tab'}
                onClick={() => setHomeTab('for-you')}
              >
                For you
              </button>
              <button
                role="tab" aria-selected={homeTab === 'following'}
                className={homeTab === 'following' ? 'tab active' : 'tab'}
                onClick={() => setHomeTab('following')}
              >
                Following
              </button>
            </div>
            <ComposeBox
              me={me}
              placeholder="What is happening?!"
              submitLabel="Post"
              audiences={[
                { value: 'everyone', label: 'Everyone' },
                ...communities
                  .filter((c) => c.joinedByMe)
                  .map((c) => ({ value: c.id, label: c.name })),
              ]}
              audience={audience}
              onAudienceChange={setAudience}
              onSubmit={async (text) => {
                try {
                  if (audience === 'everyone') {
                    const created = await api.createPost(text);
                    setTimeline((list) => [created, ...list]);
                  } else {
                    await api.communityPost(audience, text);
                    await openCommunity(audience);
                  }
                } catch (err) {
                  reportError(err);
                  throw err;
                }
              }}
            />
            {timelineLoading ? (
              <Spinner label="Loading your timeline..." />
            ) : timeline.length === 0 ? (
              <EmptyState title="Nothing here yet" body="Posts from people you follow will show up here. Write the first one above." />
            ) : (
              timeline.map(renderPostWithReplies)
            )}
          </>
        )}

        {view.name === 'explore' && (
          <>
            <div className="page-head">
              <SearchBox initial={searchQuery} onSearch={(q) => void runSearch(q)} autoFocus />
            </div>
            {searchLoading ? (
              <Spinner label="Searching..." />
            ) : !searchDone ? (
              <EmptyState title="Explore Chirp" body="Search for people or posts, or tap a trending topic on the right." />
            ) : searchUsers.length === 0 && searchPosts.length === 0 ? (
              <EmptyState title={`No results for "${searchQuery}"`} body="Try searching for something else." />
            ) : (
              <>
                {searchUsers.length > 0 && (
                  <section>
                    <h2 className="section-title">People</h2>
                    {searchUsers.map((user) => (
                      <UserRow
                        key={user.handle} user={user} isMe={user.handle === me.handle}
                        followBusy={followBusy === user.handle}
                        onToggleFollow={(u) => void toggleFollow(u)}
                        onOpenProfile={(h) => void openProfile(h)}
                      />
                    ))}
                  </section>
                )}
                {searchPosts.length > 0 && (
                  <section>
                    <h2 className="section-title">Posts</h2>
                    {searchPosts.map(renderPostWithReplies)}
                  </section>
                )}
              </>
            )}
          </>
        )}

        {view.name === 'notifications' && (
          <>
            <div className="page-head"><h1>Notifications</h1></div>
            {notificationsLoading ? (
              <Spinner label="Loading notifications..." />
            ) : notifications.length === 0 ? (
              <EmptyState title="No notifications yet" body="When people like, repost or follow you, it will show up here." />
            ) : (
              notifications.map((item) => (
                <div key={String(item.id)} className="notification">
                  <Avatar
                    name={item.actor.name} color={item.actor.avatarColor} avatarUrl={item.actor.avatarUrl}
                    onClick={() => void openProfile(item.actor.handle)}
                  />
                  <div>
                    <p>
                      <button className="post-name" onClick={() => void openProfile(item.actor.handle)}>
                        {item.actor.name}
                      </button>{' '}
                      <span className="muted">@{item.actor.handle} · {timeAgo(item.createdAt)}</span>
                    </p>
                    <p>{item.text}</p>
                  </div>
                </div>
              ))
            )}
          </>
        )}


        {view.name === 'communities' && (
          <>
            <div className="page-head"><h1>Communities</h1></div>
            <div className="entity-search">
              <form
                className="search-box"
                onSubmit={(e) => { e.preventDefault(); void loadCommunities(communityQuery); }}
              >
                <SearchIcon />
                <input
                  value={communityQuery}
                  placeholder="Search communities"
                  aria-label="Search communities"
                  onChange={(e) => {
                    setCommunityQuery(e.target.value);
                    void loadCommunities(e.target.value);
                  }}
                />
              </form>
            </div>
            <CreateCommunityForm
              onCreate={async (body) => {
                try {
                  const created = await api.createCommunity(body);
                  setCommunities((list) => [created, ...list]);
                  await openCommunity(created.id);
                } catch (err) {
                  reportError(err);
                  throw err;
                }
              }}
            />
            <h2 className="section-title">Discover communities</h2>
            {communitiesLoading ? (
              <Spinner label="Loading communities..." />
            ) : communities.length === 0 ? (
              <EmptyState title="No communities found" body="Try another search, or create the first one above." />
            ) : (
              communities.map((community) => (
                <CommunityCard
                  key={community.id} community={community}
                  busy={communityBusy === community.id}
                  onOpen={(id) => void openCommunity(id)}
                  onToggleJoin={(c) => void toggleJoinCommunity(c)}
                />
              ))
            )}
          </>
        )}

        {view.name === 'community' && (
          <>
            <div className="page-head">
              <button className="btn-back" onClick={() => setView({ name: 'communities' })} aria-label="Back">←</button>
              <div>
                <h1>{activeCommunity?.name ?? 'Community'}</h1>
                {activeCommunity && (
                  <span className="muted">{formatCount(activeCommunity.memberCount)} members</span>
                )}
              </div>
            </div>
            {communityLoading ? (
              <Spinner label="Loading community..." />
            ) : !activeCommunity ? (
              <EmptyState title="Community unavailable" body="We could not load this community. Check the error above and try again." />
            ) : (
              <>
                <div
                  className="profile-banner"
                  style={{ background: `linear-gradient(120deg, ${activeCommunity.avatarColor}, #1d9bf0 60%, #7856ff)` }}
                />
                <div className="profile-head">
                  <span className="profile-avatar">
                    <span
                      className="entity-avatar entity-avatar-large"
                      style={{ background: `linear-gradient(135deg, ${activeCommunity.avatarColor}, #1d9bf0)` }}
                    >
                      <CommunityIcon />
                    </span>
                  </span>
                  {activeCommunity.myRole !== 'admin' && (
                    <button
                      className={`btn-follow${activeCommunity.joinedByMe ? ' following' : ''}`}
                      disabled={communityBusy === activeCommunity.id}
                      onClick={() => void toggleJoinCommunity(activeCommunity)}
                    >
                      {communityBusy === activeCommunity.id
                        ? '...'
                        : activeCommunity.joinedByMe ? 'Joined' : 'Join'}
                    </button>
                  )}
                </div>
                <div className="profile-info">
                  <h2>{activeCommunity.name} <RoleBadge role={activeCommunity.myRole} /></h2>
                  <div className="muted">
                    {activeCommunity.category} · {formatCount(activeCommunity.memberCount)} members ·{' '}
                    {formatCount(activeCommunity.postCount)} posts
                  </div>
                  <p className="profile-bio">{activeCommunity.purpose}</p>
                  <div className="rules-box">
                    <strong>Community rules</strong>
                    <p className="muted">{activeCommunity.rules}</p>
                  </div>
                  <div className="muted">
                    Admin{' '}
                    <button className="post-name" onClick={() => void openProfile(activeCommunity.owner.handle)}>
                      {activeCommunity.owner.name}
                    </button>{' '}
                    @{activeCommunity.owner.handle}
                  </div>
                </div>
                {activeCommunity.myRole === 'admin' && (
                  <form
                    className="moderator-form"
                    onSubmit={(e) => {
                      e.preventDefault();
                      const handle = moderatorHandle.trim().replace(/^@/, '');
                      if (!handle) return;
                      void (async () => {
                        try {
                          const updated = await api.promoteModerator(activeCommunity.id, handle);
                          setActiveCommunity(updated);
                          setModeratorHandle('');
                        } catch (err) {
                          reportError(err);
                        }
                      })();
                    }}
                  >
                    <label>
                      Add moderator (member handle)
                      <span className="input-wrap">
                        <span className="input-prefix">@</span>
                        <input
                          value={moderatorHandle}
                          placeholder="handle"
                          onChange={(e) => setModeratorHandle(e.target.value)}
                        />
                      </span>
                    </label>
                    <button className="btn-primary" disabled={!moderatorHandle.trim()}>Promote</button>
                  </form>
                )}
                {activeCommunity.joinedByMe ? (
                  <ComposeBox
                    me={me}
                    placeholder={`Post to ${activeCommunity.name}`}
                    submitLabel="Post"
                    onSubmit={async (text) => {
                      try {
                        const created = await api.communityPost(activeCommunity.id, text);
                        setCommunityPosts((list) => [created, ...list]);
                      } catch (err) {
                        reportError(err);
                        throw err;
                      }
                    }}
                  />
                ) : (
                  <EmptyState
                    title="Join to post"
                    body="Anyone can read this community timeline. Join to post and take part."
                  />
                )}
                {communityPosts.length === 0 ? (
                  <EmptyState title="No posts yet" body="The first community post will show up here." />
                ) : (
                  communityPosts.map(renderPostWithReplies)
                )}
              </>
            )}
          </>
        )}

        {view.name === 'pages' && (
          <>
            <div className="page-head"><h1>Pages</h1></div>
            <div className="entity-search">
              <form
                className="search-box"
                onSubmit={(e) => { e.preventDefault(); void loadPages(pageQuery); }}
              >
                <SearchIcon />
                <input
                  value={pageQuery}
                  placeholder="Search pages"
                  aria-label="Search pages"
                  onChange={(e) => {
                    setPageQuery(e.target.value);
                    void loadPages(e.target.value);
                  }}
                />
              </form>
            </div>
            <CreatePageForm
              onCreate={async (body) => {
                try {
                  const created = await api.createPage(body);
                  setPages((list) => [created, ...list]);
                  await openPage(created.handle);
                } catch (err) {
                  reportError(err);
                  throw err;
                }
              }}
            />
            <h2 className="section-title">Discover pages</h2>
            {pagesLoading ? (
              <Spinner label="Loading pages..." />
            ) : pages.length === 0 ? (
              <EmptyState title="No pages found" body="Try another search, or create the first one above." />
            ) : (
              pages.map((page) => (
                <PageCard
                  key={page.id} page={page} isMine={page.myRole === 'owner'}
                  busy={pageBusy === page.handle}
                  onOpen={(handle) => void openPage(handle)}
                  onToggleFollow={(pg) => void toggleFollowPage(pg)}
                />
              ))
            )}
          </>
        )}

        {view.name === 'page' && (
          <>
            <div className="page-head">
              <button className="btn-back" onClick={() => setView({ name: 'pages' })} aria-label="Back">←</button>
              <div>
                <h1>{activePage?.name ?? view.handle}</h1>
                {activePage && <span className="muted">{activePage.postCount} posts</span>}
              </div>
            </div>
            {pageLoading ? (
              <Spinner label="Loading page..." />
            ) : !activePage ? (
              <EmptyState title="Page unavailable" body="We could not load this page. Check the error above and try again." />
            ) : (
              <>
                <div
                  className="profile-banner"
                  style={{ background: `linear-gradient(120deg, ${activePage.avatarColor}, #1d9bf0 60%, #7856ff)` }}
                />
                <div className="profile-head">
                  <span className="profile-avatar">
                    <Avatar name={activePage.name} color={activePage.avatarColor} size={96} avatarUrl={activePage.handle === 'sandeepbuilds' ? `${import.meta.env.BASE_URL}sandeep-avatar.jpg` : null} />
                  </span>
                  {activePage.myRole !== 'owner' && (
                    <button
                      className={`btn-follow${activePage.followedByMe ? ' following' : ''}`}
                      disabled={pageBusy === activePage.handle}
                      onClick={() => void toggleFollowPage(activePage)}
                    >
                      {pageBusy === activePage.handle
                        ? '...'
                        : activePage.followedByMe ? 'Following' : 'Follow'}
                    </button>
                  )}
                </div>
                <div className="profile-info">
                  <h2>
                    {activePage.name} {activePage.verified && <VerifiedBadge />}{' '}
                    <RoleBadge role={activePage.myRole} />
                  </h2>
                  <div className="muted">@{activePage.handle} · {activePage.category}</div>
                  {activePage.bio && <p className="profile-bio">{activePage.bio}</p>}
                  <div className="profile-stats">
                    <span>
                      <strong>{formatCount(activePage.followerCount)}</strong>{' '}
                      <span className="muted">Followers</span>
                    </span>
                    <span className="muted">
                      Owner{' '}
                      <button className="post-name" onClick={() => void openProfile(activePage.owner.handle)}>
                        {activePage.owner.name}
                      </button>
                    </span>
                  </div>
                </div>
                {(activePage.myRole === 'owner' || activePage.myRole === 'admin') && (
                  <ComposeBox
                    me={me}
                    placeholder={`Post as ${activePage.name}`}
                    submitLabel="Post"
                    onSubmit={async (text) => {
                      try {
                        const created = await api.pagePost(activePage.handle, text);
                        setPagePosts((list) => [created, ...list]);
                      } catch (err) {
                        reportError(err);
                        throw err;
                      }
                    }}
                  />
                )}
                <h2 className="section-title">Posts</h2>
                {pagePosts.length === 0 ? (
                  <EmptyState title="No posts yet" body="When this page posts, it will show up here." />
                ) : (
                  pagePosts.map(renderPostWithReplies)
                )}
              </>
            )}
          </>
        )}

        {view.name === 'profile' && (
          <>
            <div className="page-head">
              <button className="btn-back" onClick={() => setView({ name: 'home' })} aria-label="Back">←</button>
              <div>
                <h1>{profileUser?.name ?? view.handle}</h1>
                <span className="muted">{profilePosts.length} posts</span>
              </div>
            </div>
            {profileLoading ? (
              <Spinner label="Loading profile..." />
            ) : !profileUser ? (
              <EmptyState title="Profile unavailable" body="We could not load this profile. Check the error above and try again." />
            ) : (
              <>
                <div
                  className="profile-banner"
                  style={{ background: `linear-gradient(120deg, ${profileUser.avatarColor}, #1d9bf0 60%, #7856ff)` }}
                />
                <div className="profile-head">
                  <span className="profile-avatar">
                    <Avatar name={profileUser.name} color={profileUser.avatarColor} avatarUrl={avatarPreview ?? profileUser.avatarUrl} size={96} />
                  </span>
                  {profileUser.handle !== me.handle ? (
                    <FollowButton
                      user={profileUser} busy={followBusy === profileUser.handle}
                      onToggle={(u) => void toggleFollow(u)}
                    />
                  ) : (
                    <span className="profile-actions">
                      <input
                        ref={avatarInputRef}
                        type="file"
                        accept="image/jpeg,image/png,image/webp"
                        hidden
                        onChange={(e) => void onAvatarFile(e.target.files?.[0])}
                      />
                      <button
                        className="btn-signout btn-signout-profile"
                        onClick={openEditProfile}
                      >
                        Edit profile
                      </button>
                      <button
                        className="btn-signout btn-signout-profile"
                        disabled={avatarBusy}
                        onClick={() => avatarInputRef.current?.click()}
                      >
                        {avatarBusy ? 'Saving photo...' : 'Edit profile photo'}
                      </button>
                      {profileUser.avatarUrl && (
                        <button
                          className="btn-signout btn-signout-profile"
                          disabled={avatarBusy}
                          onClick={() => void onRemoveAvatar()}
                        >
                          Remove photo
                        </button>
                      )}
                      <button className="btn-signout btn-signout-profile" onClick={signOut}>
                        Sign out
                      </button>
                    </span>
                  )}
                </div>
                <div className="profile-info">
                  <h2>
                    {profileUser.name} {profileUser.verified && <VerifiedBadge />}
                  </h2>
                  <div className="muted">@{profileUser.handle}</div>
                  {profileUser.bio && <p className="profile-bio">{profileUser.bio}</p>}
                  {(profileUser.location || profileUser.website) && (
                    <div className="muted profile-meta">
                      {profileUser.location && <span>📍 {profileUser.location}</span>}
                      {profileUser.website && (
                        <a href={profileUser.website} target="_blank" rel="noreferrer">
                          🔗 {profileUser.website.replace(/^https?:\/\//, '')}
                        </a>
                      )}
                    </div>
                  )}
                  {profileUser.joinedAt && (
                    <div className="muted">
                      Joined {new Date(profileUser.joinedAt).toLocaleDateString(undefined, { month: 'long', year: 'numeric' })}
                    </div>
                  )}
                  <div className="profile-stats">
                    <span><strong>{formatCount(profileUser.following)}</strong> <span className="muted">Following</span></span>
                    <span><strong>{formatCount(profileUser.followers)}</strong> <span className="muted">Followers</span></span>
                  </div>
                </div>
                <h2 className="section-title">Posts</h2>
                {profilePosts.length === 0 ? (
                  <EmptyState title="No posts yet" body="When this account posts, it will show up here." />
                ) : (
                  profilePosts.map(renderPostWithReplies)
                )}
              </>
            )}
          </>
        )}
      </main>

      {/* ---------- right column ---------- */}
      <aside className="right">
        <div className="right-inner">
          <SearchBox initial="" onSearch={(q) => void runSearch(q)} />
          <section className="panel">
            <h2>What&apos;s happening</h2>
            {trends.length === 0 ? (
              <p className="muted panel-empty">Trends will appear here once the API responds.</p>
            ) : (
              trends.map((trend) => (
                <button key={trend.tag} className="trend" onClick={() => void runSearch(trend.tag)}>
                  <span className="muted trend-meta">Trending</span>
                  <span className="trend-tag">{trend.tag}</span>
                  <span className="muted trend-meta">{formatCount(trend.posts)} posts</span>
                </button>
              ))
            )}
          </section>
          <section className="panel">
            <h2>Who to follow</h2>
            {suggestions.length === 0 ? (
              <p className="muted panel-empty">Suggestions will appear here once the API responds.</p>
            ) : (
              suggestions
                .filter((user) => user.handle !== me.handle)
                .map((user) => (
                  <UserRow
                    key={user.handle} user={user} isMe={false}
                    followBusy={followBusy === user.handle}
                    onToggleFollow={(u) => void toggleFollow(u)}
                    onOpenProfile={(h) => void openProfile(h)}
                  />
                ))
            )}
          </section>
          <p className="right-foot muted">
            Chirp is a social app built with React, TypeScript and ASP.NET Core.
          </p>
        </div>
      </aside>

      {/* ---------- edit profile modal ---------- */}
      {editProfileOpen && (
        <div className="modal-backdrop" onClick={() => setEditProfileOpen(false)}>
          <div className="modal" role="dialog" aria-modal="true" aria-label="Edit profile" onClick={(e) => e.stopPropagation()}>
            <button className="modal-close" aria-label="Close" onClick={() => setEditProfileOpen(false)}>×</button>
            <h2 className="section-title">Edit profile</h2>
            <div className="entity-form">
              <label>
                Name
                <input maxLength={100} value={profileForm.name}
                  onChange={(e) => setProfileForm({ ...profileForm, name: e.target.value })} />
              </label>
              <label>
                Bio
                <textarea maxLength={300} rows={3} value={profileForm.bio}
                  onChange={(e) => setProfileForm({ ...profileForm, bio: e.target.value })} />
              </label>
              <label>
                Location
                <input maxLength={100} placeholder="City, Country" value={profileForm.location}
                  onChange={(e) => setProfileForm({ ...profileForm, location: e.target.value })} />
              </label>
              <label>
                Website
                <input maxLength={200} placeholder="https://example.com" value={profileForm.website}
                  onChange={(e) => setProfileForm({ ...profileForm, website: e.target.value })} />
              </label>
              <button className="btn-post" disabled={profileSaving || !profileForm.name.trim()}
                onClick={() => void saveProfile()}>
                {profileSaving ? 'Saving...' : 'Save'}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* ---------- reply modal ---------- */}
      {replyTarget && (
        <div className="modal-backdrop" onClick={() => setReplyTarget(null)}>
          <div className="modal" role="dialog" aria-modal="true" aria-label="Reply" onClick={(e) => e.stopPropagation()}>
            <button className="modal-close" aria-label="Close" onClick={() => setReplyTarget(null)}>×</button>
            <div className="reply-context">
              <Avatar name={replyTarget.author.name} color={replyTarget.author.avatarColor} avatarUrl={replyTarget.author.avatarUrl} />
              <div>
                <div>
                  <strong>{replyTarget.author.name}</strong>{' '}
                  <span className="muted">@{replyTarget.author.handle} · {timeAgo(replyTarget.createdAt)}</span>
                </div>
                <p>{replyTarget.text}</p>
                <p className="muted">Replying to <span className="accent">@{replyTarget.author.handle}</span></p>
              </div>
            </div>
            <ComposeBox
              me={me}
              placeholder="Post your reply"
              submitLabel="Reply"
              autoFocus
              onSubmit={async (text) => {
                try {
                  await submitReply(text);
                } catch (err) {
                  reportError(err);
                  throw err;
                }
              }}
            />
          </div>
        </div>
      )}
    </div>
  );
}

function NavItem({
  icon, label, active, onClick,
}: {
  icon: React.ReactNode;
  label: string;
  active: boolean;
  onClick: () => void;
}) {
  return (
    <button className={`nav-item${active ? ' active' : ''}`} onClick={onClick}>
      <span className="nav-icon">{icon}</span>
      <span className="nav-label">{label}</span>
    </button>
  );
}

function SearchBox({
  initial, onSearch, autoFocus,
}: {
  initial: string;
  onSearch: (q: string) => void;
  autoFocus?: boolean;
}) {
  const [value, setValue] = useState(initial);
  const timer = useRef<number | null>(null);

  useEffect(() => setValue(initial), [initial]);

  return (
    <form
      className="search-box"
      onSubmit={(e) => {
        e.preventDefault();
        onSearch(value);
      }}
    >
      <SearchIcon />
      <input
        value={value}
        autoFocus={autoFocus}
        placeholder="Search Chirp"
        aria-label="Search Chirp"
        onChange={(e) => {
          const next = e.target.value;
          setValue(next);
          if (timer.current) window.clearTimeout(timer.current);
          timer.current = window.setTimeout(() => onSearch(next), 450);
        }}
      />
    </form>
  );
}

