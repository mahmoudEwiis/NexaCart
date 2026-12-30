import { TestBed } from '@angular/core/testing';
import ar from '../translations/ar.json';
import en from '../translations/en.json';
import { I18nService } from './i18n.service';

describe('I18nService', () => {
  beforeEach(() => localStorage.clear());

  it('switches the text, language and direction of the page', async () => {
    const i18n = TestBed.inject(I18nService);

    await i18n.select('ar');

    expect(i18n.t('store.cart')).toBe(ar['store.cart']);
    expect(document.documentElement.lang).toBe('ar');
    expect(document.documentElement.dir).toBe('rtl');

    await i18n.select('en');

    expect(document.documentElement.dir).toBe('ltr');
  });

  it('remembers the chosen language', async () => {
    await TestBed.inject(I18nService).select('ar');
    TestBed.resetTestingModule();

    const next = TestBed.inject(I18nService);
    await next.initialize();

    expect(next.language()).toBe('ar');
  });

  it('fills in parameters', async () => {
    expect(TestBed.inject(I18nService).t('app.rights', { year: 2027 })).toContain('2027');
  });

  it('has the same keys and placeholders in both languages', () => {
    const placeholders = (texts: Record<string, string>) =>
      Object.entries(texts)
        .map(([key, text]) => `${key}:${(text.match(/\{\w+\}/g) ?? []).sort().join()}`)
        .sort();

    expect(placeholders(ar)).toEqual(placeholders(en));
  });
});
