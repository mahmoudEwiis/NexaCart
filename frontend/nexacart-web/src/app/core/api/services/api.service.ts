import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiResponse } from '../models/api.models';

/** The API is on the same origin: the development server and the production host both forward /api to it. */
const API_URL = '/api/v1';

/** In milliseconds. */
const REQUEST_TIMEOUT = 30_000;

/** The parts of a path below the API. Each one is encoded, so an id can never change the path. */
export type ApiPath = readonly [string, ...(string | number)[]];

/** Parameters without a value are left out. */
export type ApiQuery = Readonly<Record<string, string | number | boolean | null | undefined>>;

/** The only way to call our API. Returns the data of the answer; every failure is an ApiError. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  get<T>(path: ApiPath, query?: ApiQuery): Observable<T> {
    return this.request<T>('GET', path, { query });
  }

  post<T>(path: ApiPath, body: unknown = null): Observable<T> {
    return this.request<T>('POST', path, { body });
  }

  put<T>(path: ApiPath, body: unknown = null): Observable<T> {
    return this.request<T>('PUT', path, { body });
  }

  patch<T>(path: ApiPath, body: unknown = null): Observable<T> {
    return this.request<T>('PATCH', path, { body });
  }

  delete<T = void>(path: ApiPath): Observable<T> {
    return this.request<T>('DELETE', path);
  }

  private request<T>(
    method: string,
    path: ApiPath,
    { body, query }: { body?: unknown; query?: ApiQuery } = {},
  ): Observable<T> {
    const url = [API_URL, ...path.map(encodeURIComponent)].join('/');
    return (
      this.http
        .request<ApiResponse<T> | null>(method, url, {
          body,
          params: toParams(query),
          timeout: REQUEST_TIMEOUT,
        })
        // 204 No Content has no body.
        .pipe(map((response) => response?.data as T))
    );
  }
}

function toParams(query: ApiQuery = {}): HttpParams {
  return Object.entries(query).reduce(
    (params, [name, value]) =>
      value === null || value === undefined ? params : params.set(name, value),
    new HttpParams(),
  );
}
