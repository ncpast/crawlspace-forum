import { apiGet, apiPost } from "./api";
import type {
  Board,
  PostSummary,
  Thread,
  NewPost,
  Reply,
  NewReply,
  ApiResult,
} from "./types";

function err(res: ApiResult<void>): ApiResult<void> {
  if (res.ok) {
    return res;
  }
  if (res.status === 403) {
    return { ok: false, error: "Wrong delete password", status: res.status }
  }
  if (res.status === 404) {
    return { ok: false, error: "This post no longer exists", status: res.status }
  }
  if (res.status === 429) {
    return { ok: false, error: "Too many tries, wait a minute", status: res.status }
  }
  return res;
}

export async function getBoards(): Promise<Board[]> {
  return (await apiGet<Board[]>("/boards")) ?? [];
}

export async function getBoard(
  slug: string | undefined,
): Promise<Board | null> {
  const boards = await getBoards();
  return boards.find((b) => b.slug === slug) ?? null;
}

export function getThreads(slug: string) {
  return apiGet<PostSummary[]>(`/boards/${slug}/posts`);
}

export function getThread(slug: string, publicId: string) {
  return apiGet<Thread>(`/boards/${slug}/posts/${publicId}`);
}

export function createPost(slug: string, post: NewPost) {
  return apiPost<PostSummary>(`/boards/${slug}/posts`, post);
}


export async function deletePost(slug: string, publicId: string, password: string) {
  const res = await apiPost<void>(`/boards/${slug}/posts/${publicId}/delete`, { password });
  return err(res);
}

export function createReply(slug: string, publicId: string, reply: NewReply) {
  return apiPost<Reply>(`/boards/${slug}/posts/${publicId}/replies`, reply);
}

export async function deleteReply(id: string, password: string) {
  const res = await apiPost<void>(`/replies/${id}/delete`, { password });
  return err(res);
}