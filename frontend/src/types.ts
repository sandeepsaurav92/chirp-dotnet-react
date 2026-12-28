export interface Author {
  id: number | string;
  name: string;
  handle: string;
  avatarColor: string;
  avatarUrl?: string | null;
  verified?: boolean;
}

export interface User extends Author {
  email?: string;
  bio?: string;
  location?: string | null;
  website?: string | null;
  followers: number;
  following: number;
  followedByMe?: boolean;
  joinedAt?: string;
}

export interface Post {
  id: number | string;
  author: Author;
  text: string;
  createdAt: string;
  likes: number;
  reposts: number;
  replies: number;
  likedByMe: boolean;
  repostedByMe: boolean;
  replyToId?: number | string | null;
  community?: { id: string; name: string } | null;
  page?: {
    id: string; name: string; handle: string; avatarColor: string; verified?: boolean;
  } | null;
}

export interface Community {
  id: string;
  name: string;
  purpose: string;
  rules: string;
  category: string;
  avatarColor: string;
  owner: Author;
  memberCount: number;
  postCount: number;
  joinedByMe: boolean;
  myRole?: 'admin' | 'moderator' | 'member' | null;
  createdAt: string;
}

export interface PageProfile {
  id: string;
  name: string;
  handle: string;
  category: string;
  bio: string;
  avatarColor: string;
  verified?: boolean;
  owner: Author;
  followerCount: number;
  postCount: number;
  followedByMe: boolean;
  myRole?: 'owner' | 'admin' | null;
  createdAt: string;
}

export interface Trend {
  tag: string;
  posts: number;
}

export interface NotificationItem {
  id: number | string;
  text: string;
  createdAt: string;
  actor: { name: string; handle: string; avatarColor: string; avatarUrl?: string | null };
}

export interface LoginResponse {
  token: string;
  user: User;
}
