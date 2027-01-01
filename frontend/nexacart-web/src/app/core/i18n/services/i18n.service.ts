import { DOCUMENT, Injectable, inject, signal } from '@angular/core';
import { AdminTexts, StoreTexts, TranslationKey } from '../models/translation.models';
import en from '../translations/en.json';

export type Language = 'en' | 'ar';
export type TranslationParams = Readonly<Record<string, string | number>>;

/** Data that the store keeps in both languages. */
export type LocalizedName =
  | { readonly nameEn: string; readonly nameAr: string }
  | {
      /** In English. */
      readonly name: string;
      /** Null until someone translates it. */
      readonly nameAr: string | null;
    };

const STORAGE_KEY = 'language';

/** Dates and prices use the same digits as the rest of the store, in both languages. */
const LOCALES: Readonly<Record<Language, string>> = { en: 'en-GB', ar: 'ar-EG-u-nu-latn' };

const DIRECTIONS: Readonly<Record<Language, 'ltr' | 'rtl'>> = { en: 'ltr', ar: 'rtl' };

/** English is bundled as the fallback; other languages are only downloaded when they are used. */
const LOADERS: Readonly<Record<Language, () => Promise<StoreTexts>>> = {
  en: () => Promise.resolve(en),
  ar: () => import('../translations/ar.json').then((module) => module.default),
};

const ADMIN_LOADERS: Readonly<Record<Language, () => Promise<AdminTexts>>> = {
  en: () => import('../translations/admin.en.json').then((module) => module.default),
  ar: () => import('../translations/admin.ar.json').then((module) => module.default),
};

@Injectable({ providedIn: 'root' })
export class I18nService {
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<{
    language: Language;
    translations: StoreTexts & Partial<AdminTexts>;
    hasAdminTexts: boolean;
  }>({
    language: 'en',
    translations: en,
    hasAdminTexts: false,
  });
  /** The one that was chosen last. It may still be on its way. */
  private wanted: Language = 'en';
  private wantsAdminTexts = false;
  private latestRequest = 0;

  /** Translates a key. Reads a signal, so templates update when the language changes. */
  readonly t = (key: TranslationKey, params: TranslationParams = {}): string =>
    (this.current().translations[key] ?? key).replace(/\{(\w+)\}/g, (placeholder, name: string) =>
      String(params[name] ?? placeholder),
    );

  language(): Language {
    return this.current().language;
  }

  nameOf(item: LocalizedName): string {
    const english = 'nameEn' in item ? item.nameEn : item.name;
    return (this.language() === 'ar' && item.nameAr) || english;
  }

  /** The Arabic text for people who read Arabic, or the English one until someone translates it. */
  textOf(english: string | null, arabic: string | null): string | null {
    return (this.language() === 'ar' && arabic) || english;
  }

  /** For components that write numbers by themselves. */
  locale(): string {
    return LOCALES[this.language()];
  }

  /** In Egyptian pounds. Piasters are only shown when there are some. */
  formatPrice(value: number): string {
    return new Intl.NumberFormat(LOCALES[this.language()], {
      style: 'currency',
      currency: 'EGP',
      minimumFractionDigits: Number.isInteger(value) ? 0 : 2,
    }).format(value);
  }

  formatNumber(value: number): string {
    return new Intl.NumberFormat(LOCALES[this.language()]).format(value);
  }

  /** A share such as 0.124 as +12.4%. */
  formatChange(value: number): string {
    return new Intl.NumberFormat(LOCALES[this.language()], {
      style: 'percent',
      signDisplay: 'exceptZero',
      maximumFractionDigits: 1,
    }).format(value);
  }

  /** Long numbers are shortened, such as 12.5K. */
  formatAmount(value: number): string {
    return new Intl.NumberFormat(LOCALES[this.language()], {
      notation: Math.abs(value) < 10_000 ? 'standard' : 'compact',
      maximumFractionDigits: 1,
    }).format(value);
  }

  formatDateTime(value: string): string {
    return new Intl.DateTimeFormat(LOCALES[this.language()], {
      dateStyle: 'medium',
      timeStyle: 'short',
    }).format(new Date(value));
  }

  /** What a calendar calls its months, and the days of the week from Sunday on. */
  calendarNames(): {
    readonly months: string[];
    readonly shortMonths: string[];
    readonly days: string[];
  } {
    const locale = LOCALES[this.language()];
    const names = (
      count: number,
      options: Intl.DateTimeFormatOptions,
      dateOf: (i: number) => number,
    ) => {
      const format = new Intl.DateTimeFormat(locale, { ...options, timeZone: 'UTC' });
      return Array.from({ length: count }, (_, i) => format.format(dateOf(i)));
    };
    const month = (i: number) => Date.UTC(2027, i, 1);
    return {
      months: names(12, { month: 'long' }, month),
      shortMonths: names(12, { month: 'short' }, month),
      // The third of January 2027 is a Sunday. Arabic has no short names, only letters.
      days: names(7, { weekday: this.language() === 'ar' ? 'narrow' : 'short' }, (i) =>
        Date.UTC(2027, 0, 3 + i),
      ),
    };
  }

  /** Such as "Orders and Stock". */
  formatList(items: readonly string[]): string {
    return new Intl.ListFormat(this.language()).format(items);
  }

  /** The day of a moment, without its time. */
  formatDay(value: string): string {
    return new Intl.DateTimeFormat(LOCALES[this.language()], { dateStyle: 'medium' }).format(
      new Date(value),
    );
  }

  /** Such as "20 minutes ago" or "yesterday". After a week it is the day. */
  formatAgo(value: string, now = new Date()): string {
    const moment = new Date(value);
    const format = new Intl.RelativeTimeFormat(LOCALES[this.language()], { numeric: 'auto' });
    const minutes = Math.floor((now.getTime() - moment.getTime()) / 60_000);
    if (minutes < 1) {
      return format.format(0, 'second');
    }
    if (minutes < 60) {
      return format.format(-minutes, 'minute');
    }
    // Rounded, as a day can have 23 or 25 hours.
    const days = Math.round(
      (new Date(now).setHours(0, 0, 0, 0) - new Date(moment).setHours(0, 0, 0, 0)) / 86_400_000,
    );
    if (days === 0) {
      return format.format(-Math.floor(minutes / 60), 'hour');
    }
    return days < 7 ? format.format(-days, 'day') : this.formatDay(value);
  }

  /** A day without a time, such as 2027-01-31. It is the same day everywhere. */
  formatDate(day: string): string {
    return new Intl.DateTimeFormat(LOCALES[this.language()], {
      dateStyle: 'medium',
      timeZone: 'UTC',
    }).format(new Date(day));
  }

  /** Runs before the application renders, so users never see the wrong language first. */
  async initialize(): Promise<void> {
    try {
      await this.use(this.preferred());
    } catch {
      // The dictionary could not be downloaded. English is already in place.
    }
  }

  async select(language: Language): Promise<void> {
    await this.use(language);

    try {
      localStorage.setItem(STORAGE_KEY, language);
    } catch {
      // Storage is blocked: the language still applies until the page is closed.
    }
  }

  /** Runs before the first page of the admin area. Its texts then follow the language, like the others. */
  async loadAdminTexts(): Promise<void> {
    this.wantsAdminTexts = true;
    // Again when another language was chosen meanwhile.
    while (!this.current().hasAdminTexts) {
      await this.use(this.wanted);
    }
  }

  private async use(language: Language): Promise<void> {
    const request = ++this.latestRequest;
    const hasAdminTexts = this.wantsAdminTexts;
    this.wanted = language;
    const [store, admin] = await Promise.all([
      LOADERS[language](),
      hasAdminTexts ? ADMIN_LOADERS[language]() : null,
    ]);

    // A slow download must not replace a language that was chosen after it.
    if (request !== this.latestRequest) {
      return;
    }

    this.document.documentElement.lang = language;
    this.document.documentElement.dir = DIRECTIONS[language];
    this.current.set({ language, translations: { ...store, ...admin }, hasAdminTexts });
  }

  private preferred(): Language {
    let stored: string | null = null;
    try {
      stored = localStorage.getItem(STORAGE_KEY);
    } catch {
      // Storage is blocked: use the browser's languages.
    }

    const candidates = [stored, ...(this.document.defaultView?.navigator.languages ?? [])];
    for (const candidate of candidates) {
      const language = candidate?.split('-')[0].toLowerCase();
      if (language === 'en' || language === 'ar') {
        return language;
      }
    }

    return 'en';
  }
}
