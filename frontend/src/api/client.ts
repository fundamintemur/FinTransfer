import axios, { type AxiosError, type InternalAxiosRequestConfig } from "axios";
import type { AccessTokenResponse, CurrentUser } from "./types.ts";

const baseURL = import.meta.env.VITE_API_BASE_URL ?? "";
const sessionHint = "fintransfer_seen";

export function rememberSession() {
  document.cookie = `${sessionHint}=1; Path=/; SameSite=Lax`;
}

export function forgetSession() {
  document.cookie = `${sessionHint}=; Path=/; Max-Age=0; SameSite=Lax`;
}

export function hasSessionHint() {
  return document.cookie.split(";").some((part) => part.trim().startsWith(`${sessionHint}=`));
}

export const api = axios.create({
  baseURL,
  timeout: 15000,
  withCredentials: true,
});

type RetryConfig = InternalAxiosRequestConfig & { _retry?: boolean };

let accessToken: string | null = null;
let currentUser: CurrentUser | null = null;
let refreshTask: Promise<string | null> | null = null;
let onSessionLost: (() => void) | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
}

export function setCurrentUser(user: CurrentUser | null) {
  currentUser = user;
}

export function getCurrentUser() {
  return currentUser;
}

export function setSessionLostHandler(handler: (() => void) | null) {
  onSessionLost = handler;
}

function applySession(data: AccessTokenResponse) {
  accessToken = data.accessToken;
  currentUser = data.user;
  return data.accessToken;
}

async function requestRefresh(): Promise<string | null> {
  try {
    const response = await axios.post<AccessTokenResponse>(`${baseURL}/api/auth/refresh`, null, {
      withCredentials: true,
      timeout: 15000,
      headers: { "X-FinTransfer-Request": "1" },
    });
    return applySession(response.data);
  } catch {
    accessToken = null;
    currentUser = null;
    forgetSession();
    return null;
  }
}

export function refreshAccessToken(): Promise<string | null> {
  refreshTask ??= requestRefresh().finally(() => {
    refreshTask = null;
  });
  return refreshTask;
}

api.interceptors.request.use((config) => {
  if (accessToken) {
    config.headers.Authorization = `Bearer ${accessToken}`;
  }
  return config;
});

function isAuthEntry(url: string) {
  return url.includes("/api/auth/login") || url.includes("/api/auth/register") || url.includes("/api/auth/refresh");
}

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const original = error.config as RetryConfig | undefined;
    const url = original?.url ?? "";
    if (error.response?.status === 401 && original && !original._retry && !isAuthEntry(url)) {
      original._retry = true;
      const token = await refreshAccessToken();
      if (token) {
        original.headers.Authorization = `Bearer ${token}`;
        return api(original);
      }
      onSessionLost?.();
    }
    return Promise.reject(error);
  },
);
