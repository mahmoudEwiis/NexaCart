import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiResponse } from '../models/api.models';

/** The API is on the same origin: the development server and the production host both forward /api to it. */
const API_URL = '/api/v1';

/** In milliseconds. */
const REQUEST_TIMEOUT = 30_000;
const UPLOAD_TIMEOUT = 180_000;

/** The parts of a path below the API. Each one is encoded, so an id can never change the path. */
export type ApiPath = readonly [string, ...(string | number)[]];

/** Only for what belongs to a single request. The interceptors add the rest. */
export type ApiHeaders = Readonly<Record<string, string>>;

type QueryValue = string | number | boolean;

/** Parameters without a value are left out, and lists repeat their name for each value. */
export type ApiQuery = Readonly<
  Record<string, QueryValue | readonly QueryValue[] | null | undefined>
>;

/** The only way to call our API. Returns the data of the answer; every failure is an ApiError. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  get<T>(path: ApiPath, query?: ApiQuery): Observable<T> {
    return this.request<T>('GET', path, { query });
  }

  post<T>(path: ApiPath, body: unknown = null, headers?: ApiHeaders): Observable<T> {
    return this.request<T>('POST', path, { body, headers });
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

  /** Sends a file in a form, and allows for a slow connection. */
  upload<T>(method: 'POST' | 'PUT', path: ApiPath, file: File): Observable<T> {
    const body = new FormData();
    body.append('file', file);
    return this.request<T>(method, path, { body, timeout: UPLOAD_TIMEOUT });
  }

  private request<T>(
    method: string,
    path: ApiPath,
    {
      body,
      query,
      headers,
      timeout = REQUEST_TIMEOUT,
    }: { body?: unknown; query?: ApiQuery; headers?: ApiHeaders; timeout?: number } = {},
  ): Observable<T> {
    const url = [API_URL, ...path.map(encodeURIComponent)].join('/');
    return (
      this.http
        .request<ApiResponse<T> | null>(method, url, {
          body,
          params: toParams(query),
          headers,
          timeout,
        })
        // 204 No Content has no body.
        .pipe(map((response) => response?.data as T))
    );
  }
}

function toParams(query: ApiQuery = {}): HttpParams {
  return Object.entries(query).reduce(
    (params, [name, value]) =>
      value === null || value === undefined
        ? params
        : params.appendAll({ [name]: typeof value === 'object' ? value : [value] }),
    new HttpParams(),
  );
}
