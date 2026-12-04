import { HttpErrorResponse } from '@angular/common/http';

export function readApiErrorMessage(error: unknown, fallback: string): string {
  if (error instanceof HttpErrorResponse) {
    const body = error.error as { message?: unknown; title?: unknown } | null;
    if (typeof body?.message === 'string' && body.message.trim()) {
      return body.message;
    }
    if (typeof body?.title === 'string' && body.title.trim()) {
      return body.title;
    }
  }
  return fallback;
}
