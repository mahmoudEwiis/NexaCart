import { Route } from '@angular/router';
import { TranslationKey } from '../../../core/i18n/models/translation.models';

/** A route whose page is not built yet. Replace it when the page is added. */
export const comingSoon = (path: string, title: TranslationKey): Route => ({
  path,
  title,
  data: { heading: title },
  loadComponent: () => import('./coming-soon').then((m) => m.ComingSoon),
});
