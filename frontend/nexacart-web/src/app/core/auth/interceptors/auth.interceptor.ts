import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { SessionService } from '../services/session.service';

/** These work without an access token, and a 401 from them is an answer, not an expired token. */
const WITHOUT_TOKEN =
  /^\/api\/v1\/auth\/(login|register|refresh-token|logout|verify-email|forgot-password|reset-password)$/;

/** Sends the access token to our API, and gets a new one when it has expired. */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(SessionService);
  const token = session.accessToken;

  if (token === null || !request.url.startsWith('/api/') || WITHOUT_TOKEN.test(request.url)) {
    return next(request);
  }

  return next(withToken(request, token)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }

      // Another request may have renewed the token while this one was on its way.
      const renewed =
        session.accessToken === token
          ? session.renew()
          : Promise.resolve(session.accessToken !== null);

      return from(renewed).pipe(
        switchMap((signedIn) =>
          signedIn ? next(withToken(request, session.accessToken!)) : throwError(() => error),
        ),
      );
    }),
  );
};

function withToken(request: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
  return request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
}
