import { apiGet, apiPost } from "./api";
import type { User, RecoveryResult, SignupResult } from "./types";

export async function getMe(): Promise<User | null> {
  return await apiGet<User>("/auth/me");
}

export function login(username: string, password: string) {
  return apiPost<User>("/auth/login", { username, password });
}

export function signup(username: string, password: string) {
  return apiPost<SignupResult>("/auth/signup", { username, password });
}

export function recover(
  username: string,
  recoveryCode: string,
  newPassword: string,
) {
  return apiPost<RecoveryResult>("/auth/recover", {
    username,
    recoveryCode,
    newPassword,
  });
}

export function logout() {
  return apiPost<void>("/auth/logout", {});
}
