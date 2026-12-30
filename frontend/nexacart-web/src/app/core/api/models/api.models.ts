/** The body of every successful response. */
export interface ApiResponse<T> {
  readonly success: true;
  readonly message: string;
  readonly data: T;
}

/** One field that the server rejected, by its name in the request. */
export interface FieldError {
  readonly field: string;
  readonly code: string;
  readonly message: string;
}
