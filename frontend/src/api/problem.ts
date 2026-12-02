import axios from "axios";
import type { ProblemDetails } from "./types.ts";

export function readProblem(error: unknown): string {
  if (!axios.isAxiosError(error)) {
    return "İstek tamamlanamadı. Bağlantıyı kontrol edip yeniden deneyin.";
  }

  const data = error.response?.data as ProblemDetails | undefined;
  const fieldError = data?.errors ? Object.values(data.errors).flat().find(Boolean) : undefined;
  if (fieldError) {
    return fieldError;
  }

  if (data?.detail) {
    return data.detail;
  }

  if (data?.title) {
    return data.title;
  }

  if (error.response?.status === 401) {
    return "Oturum doğrulanamadı.";
  }

  return "İstek tamamlanamadı. Bağlantıyı kontrol edip yeniden deneyin.";
}

export function problemCode(error: unknown): string | undefined {
  if (!axios.isAxiosError(error)) {
    return undefined;
  }

  return (error.response?.data as ProblemDetails | undefined)?.code;
}
