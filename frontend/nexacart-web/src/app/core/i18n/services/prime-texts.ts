import { effect, inject } from '@angular/core';
import { PrimeNG } from 'primeng/config';
import { I18nService } from './i18n.service';

/** Gives PrimeNG the texts that its components say by themselves, in the current language. */
export function translatePrimeNG(): void {
  const prime = inject(PrimeNG);
  const { t } = inject(I18nService);
  const { aria } = prime.translation;

  effect(() =>
    prime.setTranslation({
      emptyMessage: t('form.noResults'),
      emptyFilterMessage: t('form.noResults'),
      aria: {
        ...aria,
        // PrimeNG fills in the number.
        pageLabel: t('pager.page'),
        prevPageLabel: t('pager.previous'),
        nextPageLabel: t('pager.next'),
        slide: t('productPage.image'),
      },
    }),
  );
}
