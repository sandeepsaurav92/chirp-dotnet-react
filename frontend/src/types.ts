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
