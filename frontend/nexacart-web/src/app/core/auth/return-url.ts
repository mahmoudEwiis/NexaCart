/** Accepts only addresses inside the application, because the value comes from the address bar. */
export function safeReturnUrl(url: string | null | undefined): string | null {
  return url && /^\/(?![/\\])/.test(url) ? url : null;
}
