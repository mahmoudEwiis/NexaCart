import { effect, inject } from '@angular/core';
import { PrimeNG } from 'primeng/config';
import { I18nService } from './i18n.service';

/** Gives PrimeNG the texts that its components say by themselves, in the current language. */
export function translatePrimeNG(): void {
  const prime = inject(PrimeNG);
  const i18n = inject(I18nService);
  const { t } = i18n;
  const { aria } = prime.translation;

  effect(() => {
    const { months, shortMonths, days } = i18n.calendarNames();
    prime.setTranslation({
      emptyMessage: t('form.noResults'),
      emptyFilterMessage: t('form.noResults'),
      monthNames: months,
      monthNamesShort: shortMonths,
      dayNamesMin: days,
      // Weeks in Egypt start on Saturday.
      firstDayOfWeek: 6,
      chooseDate: t('date.choose'),
      prevMonth: t('date.previousMonth'),
      nextMonth: t('date.nextMonth'),
      prevYear: t('date.previousYear'),
      nextYear: t('date.nextYear'),
      prevDecade: t('date.previousYears'),
      nextDecade: t('date.nextYears'),
      aria: {
        ...aria,
        // PrimeNG fills in the number.
        pageLabel: t('pager.page'),
        prevPageLabel: t('pager.previous'),
        nextPageLabel: t('pager.next'),
        slide: t('productPage.image'),
      },
    });
  });
}
