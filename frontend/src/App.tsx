import { useCallback, useEffect, useRef, useState } from 'react';
import { api, ApiError, clearSession, getToken, setUnauthorizedHandler, TOKEN_KEY, USER_KEY } from './api';
import LoginPage from './LoginPage';
import type { NotificationItem, Post, Trend, User } from './types';
import {
  Avatar, BellIcon, BirdMark, ComposeBox, EmptyState, FollowButton, formatCount,
  HomeIcon, PostCard, SearchIcon, Spinner, timeAgo, UserIcon, UserRow, VerifiedBadge,
  type PostCardHandlers,
} from './components';

type View =
  | { name: 'home' }
  | { name: 'explore' }
  | { name: 'notifications' }
  | { name: 'profile'; handle: string };

function loadStoredUser(): User | null {
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as User) : null;
  } catch {
    return null;
  }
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

  const [replyTarget, setReplyTarget] = useState<Post | null>(null);
  const [expandedReplies, setExpandedReplies] = useState<Record<string, Post[]>>({});
  const [repliesLoading, setRepliesLoading] = useState<string | null>(null);
  const [followBusy, setFollowBusy] = useState<string | null>(null);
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

  useEffect(() => {
    if (me) {
      void loadTimeline();
      void loadSidebar();
    }
  }, [me, loadTimeline, loadSidebar]);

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

  /* ----- post mutations (shared across every list on screen) ----- */

  const replacePost = useCallback((updated: Post) => {
    const swap = (list: Post[]) => list.map((p) => (p.id === updated.id ? updated : p));
    setTimeline(swap);
    setProfilePosts(swap);
    setSearchPosts(swap);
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
              icon={<UserIcon />} label="Profile"
              active={view.name === 'profile' && view.handle === me.handle}
              onClick={() => void openProfile(me.handle)}
            />
          </nav>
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
              onSubmit={async (text) => {
                try {
                  const created = await api.createPost(text);
                  setTimeline((list) => [created, ...list]);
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
                    <Avatar name={profileUser.name} color={profileUser.avatarColor} avatarUrl={profileUser.avatarUrl} size={96} />
                  </span>
                  {profileUser.handle !== me.handle ? (
                    <FollowButton
                      user={profileUser} busy={followBusy === profileUser.handle}
                      onToggle={(u) => void toggleFollow(u)}
                    />
                  ) : (
                    <button className="btn-signout btn-signout-profile" onClick={signOut}>
                      Sign out
                    </button>
                  )}
                </div>
                <div className="profile-info">
                  <h2>
                    {profileUser.name} {profileUser.verified && <VerifiedBadge />}
                  </h2>
                  <div className="muted">@{profileUser.handle}</div>
                  {profileUser.bio && <p className="profile-bio">{profileUser.bio}</p>}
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

