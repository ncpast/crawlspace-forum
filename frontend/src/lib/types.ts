export interface Board {
  id: number;
  slug: string;
  name: string;
  description: string;
}

export interface PostSummary {
  id: number;
  publicId: string;
  title: string;
  content: string;
  author: string;
  createdAt: string;
  bumpedAt: string;
  replyCount: number;
  isDeleted: boolean;
}

export interface NewPost {
  title: string;
  content: string;
  author?: string;
  deletePassword: string;
}

export interface Reply {
  id: number;
  content: string;
  author: string;
  createdAt: string;
  isDeleted: boolean;
}

export interface NewReply {
  content: string;
  author?: string;
  deletePassword: string;
}

export interface Thread extends Omit<PostSummary, "replyCount"> {
  replies: Reply[];
}

export type ApiResult<T> = { ok: true; data: T } | { ok: false; error: string; status?: number };

export interface User {
  username: string;
  role: "User" | "Mod" | "Admin";
}

export interface SignupResult extends User {
  recoveryCode: string;
}

export interface RecoveryResult {
  recoveryCode: string;
}
