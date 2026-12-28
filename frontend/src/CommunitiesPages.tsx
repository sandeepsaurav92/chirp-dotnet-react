import { useState } from 'react';
import type { Community, PageProfile } from './types';
import { Avatar, CommunityIcon, formatCount, PageIcon, VerifiedBadge } from './components';

export function RoleBadge({ role }: { role?: string | null }) {
  if (!role) return null;
  return <span className={`role-badge role-${role}`}>{role}</span>;
}

export function CommunityCard({
  community,
  busy,
  onOpen,
  onToggleJoin,
}: {
  community: Community;
  busy?: boolean;
  onOpen: (id: string) => void;
  onToggleJoin: (community: Community) => void;
}) {
  const joined = community.joinedByMe;
  return (
    <div className="entity-card" onClick={() => onOpen(community.id)}>
      <span
        className="entity-avatar"
        style={{ background: `linear-gradient(135deg, ${community.avatarColor}, #1d9bf0)` }}
      >
        <CommunityIcon />
      </span>
      <div className="entity-main">
        <div className="entity-name">
          {community.name} <RoleBadge role={community.myRole} />
        </div>
        <div className="muted entity-meta">
          {community.category} · {formatCount(community.memberCount)} members ·{' '}
          {formatCount(community.postCount)} posts
        </div>
        <p className="entity-desc">{community.purpose}</p>
      </div>
      {community.myRole !== 'admin' && (
        <button
          className={`btn-follow${joined ? ' following' : ''}`}
          disabled={busy}
          onClick={(e) => {
            e.stopPropagation();
            onToggleJoin(community);
          }}
        >
          {busy ? '...' : joined ? 'Joined' : 'Join'}
        </button>
      )}
    </div>
  );
}

export function PageCard({
  page,
  isMine,
  busy,
  onOpen,
  onToggleFollow,
}: {
  page: PageProfile;
  isMine: boolean;
  busy?: boolean;
  onOpen: (handle: string) => void;
  onToggleFollow: (page: PageProfile) => void;
}) {
  return (
    <div className="entity-card" onClick={() => onOpen(page.handle)}>
      <Avatar name={page.name} color={page.avatarColor} size={48} />
      <div className="entity-main">
        <div className="entity-name">
          {page.name} {page.verified && <VerifiedBadge />} <RoleBadge role={page.myRole} />
        </div>
        <div className="muted entity-meta">
          @{page.handle} · {page.category} · {formatCount(page.followerCount)} followers
        </div>
        {page.bio && <p className="entity-desc">{page.bio}</p>}
      </div>
      {!isMine && (
        <button
          className={`btn-follow${page.followedByMe ? ' following' : ''}`}
          disabled={busy}
          onClick={(e) => {
            e.stopPropagation();
            onToggleFollow(page);
          }}
        >
          {busy ? '...' : page.followedByMe ? 'Following' : 'Follow'}
        </button>
      )}
    </div>
  );
}

const CATEGORIES = [
  'Technology', 'Finance', 'Local', 'Creator', 'Media', 'Business',
  'Sports', 'Entertainment', 'Education', 'General',
];

export function CreateCommunityForm({
  onCreate,
}: {
  onCreate: (body: { name: string; purpose: string; category: string; rules: string }) => Promise<void>;
}) {
  const [name, setName] = useState('');
  const [purpose, setPurpose] = useState('');
  const [category, setCategory] = useState('Technology');
  const [rules, setRules] = useState('');
  const [busy, setBusy] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (busy || !name.trim() || !purpose.trim()) return;
    setBusy(true);
    try {
      await onCreate({ name: name.trim(), purpose: purpose.trim(), category, rules: rules.trim() });
      setName('');
      setPurpose('');
      setRules('');
    } catch {
      // Parent shows the error banner; keep the draft.
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="entity-form" onSubmit={(e) => void submit(e)}>
      <h2>Create a community</h2>
      <p className="muted">You will be the admin. Members get their own timeline for this topic.</p>
      <label>
        Name
        <input value={name} maxLength={50} placeholder="e.g. Weekend Hackers"
          onChange={(e) => setName(e.target.value)} required />
      </label>
      <label>
        Purpose
        <textarea value={purpose} maxLength={280} rows={2}
          placeholder="What is this community about?"
          onChange={(e) => setPurpose(e.target.value)} required />
      </label>
      <label>
        Category
        <select value={category} onChange={(e) => setCategory(e.target.value)}>
          {CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
        </select>
      </label>
      <label>
        Rules
        <textarea value={rules} maxLength={500} rows={2}
          placeholder="Be kind. No spam."
          onChange={(e) => setRules(e.target.value)} />
      </label>
      <button className="btn-primary" disabled={busy || !name.trim() || !purpose.trim()}>
        {busy ? 'Creating...' : 'Create community'}
      </button>
    </form>
  );
}

export function CreatePageForm({
  onCreate,
}: {
  onCreate: (body: { name: string; handle: string; category: string; bio: string }) => Promise<void>;
}) {
  const [name, setName] = useState('');
  const [handle, setHandle] = useState('');
  const [category, setCategory] = useState('Creator');
  const [bio, setBio] = useState('');
  const [busy, setBusy] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (busy || !name.trim() || !handle.trim()) return;
    setBusy(true);
    try {
      await onCreate({
        name: name.trim(),
        handle: handle.trim().replace(/^@/, ''),
        category,
        bio: bio.trim(),
      });
      setName('');
      setHandle('');
      setBio('');
    } catch {
      // Parent shows the error banner; keep the draft.
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="entity-form" onSubmit={(e) => void submit(e)}>
      <h2>Create a page</h2>
      <p className="muted">
        <PageIcon /> A brand or creator profile with its own handle and timeline.
        You post as the page; people follow it.
      </p>
      <label>
        Page name
        <input value={name} maxLength={50} placeholder="e.g. Sandeep Builds"
          onChange={(e) => setName(e.target.value)} required />
      </label>
      <label>
        Handle
        <span className="input-wrap">
          <span className="input-prefix">@</span>
          <input value={handle} maxLength={15} placeholder="sandeepbuilds"
            onChange={(e) => setHandle(e.target.value)} required />
        </span>
      </label>
      <label>
        Category
        <select value={category} onChange={(e) => setCategory(e.target.value)}>
          {CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
        </select>
      </label>
      <label>
        Bio
        <textarea value={bio} maxLength={280} rows={2}
          placeholder="What does this page publish?"
          onChange={(e) => setBio(e.target.value)} />
      </label>
      <button className="btn-primary" disabled={busy || !name.trim() || !handle.trim()}>
        {busy ? 'Creating...' : 'Create page'}
      </button>
    </form>
  );
}
