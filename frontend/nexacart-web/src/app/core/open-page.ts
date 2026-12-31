import { DOCUMENT, InjectionToken, inject } from '@angular/core';

/** Leaves the application for a page outside of it. A token, because test browsers can't leave. */
export const OPEN_PAGE = new InjectionToken<(url: string) => void>('OPEN_PAGE', {
  factory: () => {
    const { location } = inject(DOCUMENT);
    return (url) => location.assign(url);
  },
});
