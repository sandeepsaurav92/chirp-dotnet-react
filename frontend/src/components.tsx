import { useState } from 'react';
import type { Post, User } from './types';

export const MAX_CHARS = 280;

/* ---------- formatting helpers ---------- */

export function formatCount(n: number): string {
  if (n >= 1_000_000) return `${trimZero(n / 1_000_000)}M`;
  if (n >= 1_000) return `${trimZero(n / 1_000)}K`;
  return String(n);
}
function trimZero(v: number): string {
  return v.toFixed(1).replace(/\.0$/, '');
}

export function timeAgo(iso: string): string {
  const then = new Date(iso).getTime();
  if (Number.isNaN(then)) return '';
  const seconds = Math.max(0, Math.floor((Date.now() - then) / 1000));
  if (seconds < 60) return `${seconds}s`;
  const minutes = Math.floor(seconds / 60);
  if (minutes < 60) return `${minutes}m`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours}h`;
  const days = Math.floor(hours / 24);
  if (days < 7) return `${days}d`;
  return new Date(iso).toLocaleDateString(undefined, { month: 'short', day: 'numeric' });
}

/** The API does not return view counts, so derive a stable display number. */
function pseudoViews(post: Post): number {
  const seed = String(post.id).split('').reduce((sum, ch) => sum + ch.charCodeAt(0), 0);
  return (post.likes + post.reposts * 2 + post.replies) * 17 + seed * 13 + 120;
}

/* ---------- icons (inline SVG, stroke icons) ---------- */

const iconProps = {
  viewBox: '0 0 24 24',
  fill: 'none',
  stroke: 'currentColor',
  strokeWidth: 1.8,
  strokeLinecap: 'round' as const,
  strokeLinejoin: 'round' as const,
  'aria-hidden': true,
};

export const BirdMark = ({ size = 30 }: { size?: number }) => (
  <svg width={size} height={size} viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
    <path d="M22.46 6c-.77.35-1.6.58-2.46.69a4.28 4.28 0 0 0 1.88-2.37 8.55 8.55 0 0 1-2.71 1.04 4.27 4.27 0 0 0-7.27 3.9A12.12 12.12 0 0 1 3.1 4.9a4.27 4.27 0 0 0 1.32 5.7 4.24 4.24 0 0 1-1.93-.53v.05a4.27 4.27 0 0 0 3.42 4.19 4.3 4.3 0 0 1-1.93.07 4.27 4.27 0 0 0 3.99 2.96A8.57 8.57 0 0 1 2 18.58a12.07 12.07 0 0 0 6.54 1.92c7.85 0 12.14-6.5 12.14-12.14 0-.18 0-.37-.01-.55A8.67 8.67 0 0 0 22.46 6z" />
  </svg>
);

export const HomeIcon = () => (
  <svg {...iconProps}><path d="M3 10.5 12 3l9 7.5" /><path d="M5 9.5V21h14V9.5" /><path d="M9.5 21v-6h5v6" /></svg>
);
export const SearchIcon = () => (
  <svg {...iconProps}><circle cx="11" cy="11" r="7" /><path d="m20.5 20.5-4.6-4.6" /></svg>
);
export const BellIcon = () => (
  <svg {...iconProps}><path d="M18 16v-5a6 6 0 1 0-12 0v5l-1.5 3h15L18 16z" /><path d="M10 21a2.2 2.2 0 0 0 4 0" /></svg>
);
export const UserIcon = () => (
  <svg {...iconProps}><circle cx="12" cy="8" r="4" /><path d="M4.5 20.5a7.5 7.5 0 0 1 15 0" /></svg>
);
export const CommunityIcon = () => (
  <svg {...iconProps}><circle cx="9" cy="8" r="3.5" /><path d="M2.5 20a6.5 6.5 0 0 1 13 0" /><path d="M16 5.2a3.5 3.5 0 0 1 0 6.1" /><path d="M17.8 14.2A6.5 6.5 0 0 1 21.5 20" /></svg>
);
export const PageIcon = () => (
  <svg {...iconProps}><path d="M5 21V4" /><path d="M5 4h13l-2.5 4L18 12H5" /></svg>
);
export const ReplyIcon = () => (
  <svg {...iconProps}><path d="M21 11.5a8.5 8.5 0 0 1-12.4 7.5L3 21l2-5.6A8.5 8.5 0 1 1 21 11.5z" /></svg>
);
export const RepostIcon = () => (
  <svg {...iconProps}><path d="M17 2.5 21 6.5l-4 4" /><path d="M3 12.5v-1a5 5 0 0 1 5-5h13" /><path d="m7 21.5-4-4 4-4" /><path d="M21 11.5v1a5 5 0 0 1-5 5H3" /></svg>
);
export const HeartIcon = ({ filled }: { filled?: boolean }) => (
  <svg {...iconProps} fill={filled ? 'currentColor' : 'none'}>
    <path d="M12 20.5C7 16.5 3 13.3 3 9.3 3 6.4 5.2 4.5 7.7 4.5c1.7 0 3.4.9 4.3 2.4.9-1.5 2.6-2.4 4.3-2.4 2.5 0 4.7 1.9 4.7 4.8 0 4-4 7.2-9 11.2z" />
  </svg>
);
export const ViewsIcon = () => (
  <svg {...iconProps}><path d="M4 20V10" /><path d="M10 20V4" /><path d="M16 20v-7" /><path d="M22 20H2" /></svg>
);
export const VerifiedBadge = () => (
  <svg className="verified" viewBox="0 0 24 24" fill="currentColor" aria-label="Verified account">
    <path d="M12 1.7 14.5 4l3.3-.5 1 3.2 3 1.5-1.3 3.1 1.3 3.1-3 1.5-1 3.2-3.3-.5L12 22.3 9.5 20l-3.3.5-1-3.2-3-1.5L3.5 12.7 2.2 9.6l3-1.5 1-3.2 3.3.5L12 1.7zm-1.2 14.6 5-5-1.4-1.4-3.6 3.6-1.6-1.6-1.4 1.4 3 3z" />
  </svg>
);

/* ---------- avatar ---------- */

export function Avatar({
  name,
  color,
  avatarUrl,
  size = 40,
  onClick,
}: {
  name: string;
  color: string;
  avatarUrl?: string | null;
  size?: number;
  onClick?: () => void;
}) {
  const [imageFailed, setImageFailed] = useState(false);
  const initial = (name.trim()[0] ?? '?').toUpperCase();
  const showImage = !!avatarUrl && !imageFailed;
  return (
    <span
      className={`avatar${onClick ? ' clickable' : ''}`}
      style={{ background: color || '#1d9bf0', width: size, height: size, fontSize: size * 0.42 }}
      onClick={onClick}
      role={onClick ? 'button' : undefined}
      aria-label={onClick ? `View ${name}'s profile` : undefined}
    >
      {showImage ? (
        <img
          className="avatar-img"
          src={avatarUrl}
          alt=""
          referrerPolicy="no-referrer"
          onError={() => setImageFailed(true)}
        />
      ) : (
        initial
      )}
    </span>
  );
}

/* ---------- character counter ring ---------- */

export function CharRing({ length }: { length: number }) {
  const remaining = MAX_CHARS - length;
  const fraction = Math.min(length / MAX_CHARS, 1);
  const radius = 9;
  const circumference = 2 * Math.PI * radius;
  const color = remaining < 0 ? '#f4212e' : remaining <= 20 ? '#ffd400' : '#1d9bf0';
  return (
    <span className="char-ring" title={`${remaining} characters remaining`}>
      <svg width="24" height="24" viewBox="0 0 24 24">
        <circle cx="12" cy="12" r={radius} fill="none" stroke="#2f3336" strokeWidth="2.5" />
        <circle
          cx="12" cy="12" r={radius} fill="none" stroke={color} strokeWidth="2.5"
          strokeDasharray={circumference}
          strokeDashoffset={circumference * (1 - fraction)}
          strokeLinecap="round"
          transform="rotate(-90 12 12)"
        />
      </svg>
      {remaining <= 20 && <span className={`char-count${remaining < 0 ? ' over' : ''}`}>{remaining}</span>}
    </span>
  );
}

/* ---------- compose box ---------- */

export interface AudienceOption {
  value: string;
  label: string;
}

export function ComposeBox({
  me,
  placeholder,
  submitLabel,
  autoFocus,
  onSubmit,
  audiences,
  audience,
  onAudienceChange,
}: {
  me: User;
  placeholder: string;
  submitLabel: string;
  autoFocus?: boolean;
  onSubmit: (text: string) => Promise<void>;
  /** Optional audience selector (Everyone / a joined community). */
  audiences?: AudienceOption[];
  audience?: string;
  onAudienceChange?: (value: string) => void;
}) {
  const [text, setText] = useState('');
  const [busy, setBusy] = useState(false);
  const over = text.length > MAX_CHARS;
  const disabled = busy || text.trim().length === 0 || over;

  async function submit() {
    if (disabled) return;
    setBusy(true);
    try {
      await onSubmit(text.trim());
      setText('');
    } catch {
      // The parent surfaces the error banner; keep the draft so nothing is lost.
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="compose">
      <Avatar name={me.name} color={me.avatarColor} avatarUrl={me.avatarUrl} />
      <div className="compose-main">
        <textarea
          id="compose-input"
          value={text}
          autoFocus={autoFocus}
          placeholder={placeholder}
          rows={2}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if ((e.metaKey || e.ctrlKey) && e.key === 'Enter') void submit();
          }}
        />
        {audiences && audiences.length > 1 && (
          <div className="audience-row">
            <label className="audience-label" htmlFor="audience-select">Post to</label>
            <select
              id="audience-select"
              className="audience-select"
              value={audience ?? audiences[0].value}
              onChange={(e) => onAudienceChange?.(e.target.value)}
            >
              {audiences.map((option) => (
                <option key={option.value} value={option.value}>{option.label}</option>
              ))}
            </select>
          </div>
        )}
        <div className="compose-bar">
          <span className="compose-hint">Ctrl + Enter to post</span>
          <span className="compose-actions">
            {text.length > 0 && <CharRing length={text.length} />}
            <button className="btn-primary" disabled={disabled} onClick={() => void submit()}>
              {busy ? 'Posting...' : submitLabel}
            </button>
          </span>
        </div>
      </div>
    </div>
  );
}

/* ---------- post card ---------- */

export interface PostCardHandlers {
  onLike: (post: Post) => void;
  onRepost: (post: Post) => void;
  onReply: (post: Post) => void;
  onOpenProfile: (handle: string) => void;
  onToggleReplies: (post: Post) => void;
  onOpenCommunity?: (id: string) => void;
  onOpenPage?: (handle: string) => void;
}

export function PostCard({
  post,
  handlers,
  repliesExpanded,
}: {
  post: Post;
  handlers: PostCardHandlers;
  repliesExpanded?: boolean;
}) {
  const stop = (fn: () => void) => (e: React.MouseEvent) => {
    e.stopPropagation();
    fn();
  };
  const page = post.page ?? null;
  const displayName = page ? page.name : post.author.name;
  const displayHandle = page ? page.handle : post.author.handle;
  const openAuthor = () => {
    if (page) handlers.onOpenPage?.(page.handle);
    else handlers.onOpenProfile(post.author.handle);
  };
  return (
    <article className="post" onClick={() => handlers.onToggleReplies(post)}>
      <Avatar
        name={displayName}
        color={page ? page.avatarColor : post.author.avatarColor}
        avatarUrl={page ? (page.handle === 'sandeepbuilds' ? `${import.meta.env.BASE_URL}sandeep-avatar.jpg` : null) : post.author.avatarUrl}
        onClick={openAuthor}
      />
      <div className="post-main">
        {post.community && (
          <button
            className="post-community-label"
            onClick={stop(() => handlers.onOpenCommunity?.(post.community!.id))}
          >
            <CommunityIcon /> {post.community.name}
          </button>
        )}
        <div className="post-head">
          <button className="post-name" onClick={stop(openAuthor)}>
            {displayName}
          </button>
          {(page ? page.verified : post.author.verified) && <VerifiedBadge />}
          <span className="muted">@{displayHandle}</span>
          <span className="muted">·</span>
          <span className="muted">{timeAgo(post.createdAt)}</span>
        </div>
        <p className="post-text">{post.text}</p>
        <div className="post-actions">
          <button
            className={`action reply${repliesExpanded ? ' active' : ''}`}
            title="Reply"
            onClick={stop(() => handlers.onReply(post))}
          >
            <ReplyIcon /> <span>{formatCount(post.replies)}</span>
          </button>
          <button
            className={`action repost${post.repostedByMe ? ' active' : ''}`}
            title="Repost"
            onClick={stop(() => handlers.onRepost(post))}
          >
            <RepostIcon /> <span>{formatCount(post.reposts)}</span>
          </button>
          <button
            className={`action like${post.likedByMe ? ' active' : ''}`}
            title="Like"
            onClick={stop(() => handlers.onLike(post))}
          >
            <HeartIcon filled={post.likedByMe} /> <span>{formatCount(post.likes)}</span>
          </button>
          <span className="action views" title="Views">
            <ViewsIcon /> <span>{formatCount(pseudoViews(post))}</span>
          </span>
        </div>
      </div>
    </article>
  );
}

/* ---------- follow button + user row ---------- */

export function FollowButton({
  user,
  busy,
  onToggle,
}: {
  user: User;
  busy?: boolean;
  onToggle: (user: User) => void;
}) {
  const following = !!user.followedByMe;
  return (
    <button
      className={`btn-follow${following ? ' following' : ''}`}
      disabled={busy}
      onClick={(e) => {
        e.stopPropagation();
        onToggle(user);
      }}
    >
      {busy ? '...' : following ? 'Following' : 'Follow'}
    </button>
  );
}

export function UserRow({
  user,
  isMe,
  followBusy,
  onToggleFollow,
  onOpenProfile,
}: {
  user: User;
  isMe: boolean;
  followBusy?: boolean;
  onToggleFollow: (user: User) => void;
  onOpenProfile: (handle: string) => void;
}) {
  return (
    <div className="user-row" onClick={() => onOpenProfile(user.handle)}>
      <Avatar name={user.name} color={user.avatarColor} avatarUrl={user.avatarUrl} />
      <div className="user-row-main">
        <div className="user-row-name">
          {user.name} {user.verified && <VerifiedBadge />}
        </div>
        <div className="muted">@{user.handle}</div>
        {user.bio && <div className="user-row-bio">{user.bio}</div>}
      </div>
      {!isMe && <FollowButton user={user} busy={followBusy} onToggle={onToggleFollow} />}
    </div>
  );
}

/* ---------- loading / empty states ---------- */

export function Spinner({ label = 'Loading...' }: { label?: string }) {
  return (
    <div className="spinner-wrap" role="status">
      <span className="spinner" />
      <span className="muted">{label}</span>
    </div>
  );
}

export function EmptyState({ title, body }: { title: string; body: string }) {
  return (
    <div className="empty">
      <h2>{title}</h2>
      <p className="muted">{body}</p>
    </div>
  );
}
