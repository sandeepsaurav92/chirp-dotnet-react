import type { Community, LoginResponse, NotificationItem, PageProfile, Post, Trend, User } from './types';

const API_BASE: string = import.meta.env.VITE_API_URL ?? '';
export const TOKEN_KEY = 'chirp_token';
export const USER_KEY = 'chirp_user';

export const WAKE_HINT =
  'The free backend may take about a minute to wake up after being idle. Wait a moment and try again.';

export class ApiError extends Error {
  status: number;
  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

let onUnauthorized: (() => void) | null = null;
export function setUnauthorizedHandler(handler: () => void) {
  onUnauthorized = handler;
}

export function getToken(): string | null {
  return localStorage.getItem(TOKEN_KEY);
}

export function clearSession() {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = getToken();
  let response: Response;
  try {
    response = await fetch(`${API_BASE}${path}`, {
      ...options,
      headers: {
        'Content-Type': 'application/json',
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...(options.headers ?? {}),
      },
    });
  } catch {
    throw new ApiError(`Could not reach the Chirp API. ${WAKE_HINT}`, 0);
  }

  if (response.status === 401) {
    clearSession();
    onUnauthorized?.();
    throw new ApiError('Your session has expired. Please sign in again.', 401);
  }

  if (!response.ok) {
    let message = `Request failed (${response.status}).`;
    try {
      const body = (await response.json()) as { message?: string; error?: string };
      message = body.message ?? body.error ?? message;
    } catch {
      // Non-JSON error body; keep the status-based message.
    }
    if (response.status >= 500) message = `${message} ${WAKE_HINT}`;
    throw new ApiError(message, response.status);
  }

  return (await response.json()) as T;
}

const post = <T>(path: string, body?: unknown) =>
  request<T>(path, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) });

export const api = {
  login: (email: string, password: string) =>
    post<LoginResponse>('/api/auth/login', { email, password }),
  googleLogin: (idToken: string) =>
    post<LoginResponse>('/api/auth/google', { idToken }),
  register: (name: string, handle: string, email: string, password: string) =>
    post<LoginResponse>('/api/auth/register', { name, handle, email, password }),
  forgotPassword: (email: string) =>
    post<{ message?: string }>('/api/auth/forgot', { email }),
  resetPassword: (email: string, token: string, newPassword: string) =>
    post<{ message?: string }>('/api/auth/reset', { email, token, newPassword }),
  timeline: () => request<{ posts: Post[] }>('/api/timeline'),
  createPost: (text: string) => post<Post>('/api/posts', { text }),
  like: (id: Post['id']) => post<Post>(`/api/posts/${id}/like`),
  repost: (id: Post['id']) => post<Post>(`/api/posts/${id}/repost`),
  replies: (id: Post['id']) => request<{ posts: Post[] }>(`/api/posts/${id}/replies`),
  reply: (id: Post['id'], text: string) => post<Post>(`/api/posts/${id}/reply`, { text }),
  user: (handle: string) =>
    request<{ user: User; posts: Post[] }>(`/api/users/${encodeURIComponent(handle)}`),
  uploadAvatar: async (file: Blob): Promise<import('./types').User> => {
    const form = new FormData();
    form.append('file', file, 'avatar.jpg');
    const token = getToken();
    let response: Response;
    try {
      response = await fetch(`${API_BASE}/api/users/me/avatar`, {
        method: 'PUT',
        headers: token ? { Authorization: `Bearer ${token}` } : {},
        body: form,
      });
    } catch {
      throw new ApiError(`Could not reach the Chirp API. ${WAKE_HINT}`, 0);
    }
    if (response.status === 401) {
      clearSession();
      onUnauthorized?.();
      throw new ApiError('Your session has expired. Please sign in again.', 401);
    }
    if (!response.ok) {
      let message = `Upload failed (${response.status}).`;
      try {
        const body = (await response.json()) as { message?: string };
        message = body.message ?? message;
      } catch { /* keep default */ }
      throw new ApiError(message, response.status);
    }
    return (await response.json()) as import('./types').User;
  },
  updateProfile: (body: { name: string; bio: string; location: string; website: string }) =>
    request<import('./types').User>('/api/users/me/profile', {
      method: 'PUT',
      body: JSON.stringify(body),
    }),
  removeAvatar: () =>
    request<import('./types').User>('/api/users/me/avatar', { method: 'DELETE' }),
  follow: (handle: string) =>
    post<{ handle: string; followedByMe: boolean; followers: number }>(
      `/api/users/${encodeURIComponent(handle)}/follow`,
    ),
  search: (q: string) =>
    request<{ users: User[]; posts: Post[] }>(`/api/search?q=${encodeURIComponent(q)}`),
  trends: () => request<{ trends: Trend[] }>('/api/trends'),
  suggestions: () => request<{ users: User[] }>('/api/suggestions'),
  notifications: () => request<{ notifications: NotificationItem[] }>('/api/notifications'),
  communities: (q = '') =>
    request<{ communities: Community[] }>(`/api/communities${q ? `?q=${encodeURIComponent(q)}` : ''}`),
  createCommunity: (body: { name: string; purpose: string; category: string; rules: string }) =>
    post<Community>('/api/communities', body),
  community: (id: string) =>
    request<{ community: Community; posts: Post[] }>(`/api/communities/${encodeURIComponent(id)}`),
  joinCommunity: (id: string) =>
    post<{ id: string; joinedByMe: boolean; memberCount: number; myRole: Community['myRole'] }>(
      `/api/communities/${encodeURIComponent(id)}/join`,
    ),
  leaveCommunity: (id: string) =>
    post<{ id: string; joinedByMe: boolean; memberCount: number; myRole: Community['myRole'] }>(
      `/api/communities/${encodeURIComponent(id)}/leave`,
    ),
  communityPost: (id: string, text: string) =>
    post<Post>(`/api/communities/${encodeURIComponent(id)}/posts`, { text }),
  promoteModerator: (id: string, handle: string) =>
    post<Community>(`/api/communities/${encodeURIComponent(id)}/moderators`, { handle }),
  pages: (q = '') =>
    request<{ pages: PageProfile[] }>(`/api/pages${q ? `?q=${encodeURIComponent(q)}` : ''}`),
  createPage: (body: { name: string; handle: string; category: string; bio: string }) =>
    post<PageProfile>('/api/pages', body),
  page: (handle: string) =>
    request<{ page: PageProfile; posts: Post[] }>(`/api/pages/${encodeURIComponent(handle)}`),
  followPage: (handle: string) =>
    post<{ handle: string; followedByMe: boolean; followerCount: number }>(
      `/api/pages/${encodeURIComponent(handle)}/follow`,
    ),
  pagePost: (handle: string, text: string) =>
    post<Post>(`/api/pages/${encodeURIComponent(handle)}/posts`, { text }),
};
