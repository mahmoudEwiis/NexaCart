import { HttpErrorResponse } from '@angular/common/http';
import { TranslationKey } from '../../i18n/models/translation.models';
import en from '../../i18n/translations/en.json';
import { FieldError } from './api.models';

/** A failed request, reduced to what screens need to explain it. */
export class ApiError extends Error {
  override readonly name = 'ApiError';

  constructor(
    /** The HTTP status, or 0 when the server could not be reached. */
    readonly status: number,
    /** The server's stable code, or a general one when the answer didn't come from our API. */
    readonly code: string,
    readonly fields: readonly FieldError[] = [],
    /** Finds the request in the server's log. */
    readonly traceId: string | null = null,
    options?: ErrorOptions,
  ) {
    super(`Request failed: ${code} (${status})`, options);
  }

  static from(response: HttpErrorResponse): ApiError {
    // Proxies and crashed servers may answer with HTML or nothing at all.
    const body = (
      typeof response.error === 'object' && response.error !== null ? response.error : {}
    ) as { code?: string; errors?: FieldError[]; traceId?: string };

    // Our API always sends a code. A server error without one comes from a proxy that can't reach it.
    const unreachable = response.status === 0 || response.status >= 500;

    return new ApiError(
      response.status,
      body.code ?? (unreachable ? 'network_error' : 'unexpected_error'),
      body.errors ?? [],
      body.traceId ?? null,
      { cause: response },
    );
  }
}

/** The text that explains any failure. Codes without a translation get the general one. */
export function errorKey(error: unknown): TranslationKey {
  const key = error instanceof ApiError ? `error.${error.code}` : '';
  return key in en ? (key as TranslationKey) : 'error.unexpected_error';
}
