import { TestBed } from '@angular/core/testing';
import adminAr from '../translations/admin.ar.json';
import adminEn from '../translations/admin.en.json';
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

  it('says how long ago something was', async () => {
    const i18n = TestBed.inject(I18nService);
    await i18n.select('en');
    const ago = (moment: string) => i18n.formatAgo(moment, new Date('2027-01-10T12:00:00'));

    expect(ago('2027-01-10T12:00:00')).toBe('now');
    // The clock of the server may be ahead.
    expect(ago('2027-01-10T12:00:30')).toBe('now');
    expect(ago('2027-01-10T11:40:00')).toBe('20 minutes ago');
    expect(ago('2027-01-10T08:30:00')).toBe('3 hours ago');
    expect(ago('2027-01-09T23:30:00')).toBe('yesterday');
    expect(ago('2027-01-07T12:00:00')).toBe('3 days ago');
    expect(ago('2027-01-02T12:00:00')).toBe('2 Jan 2027');
  });

  it('fills in parameters', async () => {
    expect(TestBed.inject(I18nService).t('app.rights', { year: 2027 })).toContain('2027');
  });

  it('only has the texts of the admin area after they were asked for', async () => {
    const i18n = TestBed.inject(I18nService);
    await i18n.select('ar');
    expect(i18n.t('coupon.pause')).toBe('coupon.pause');

    await i18n.loadAdminTexts();
    expect(i18n.t('coupon.pause')).toBe(adminAr['coupon.pause']);
    expect(i18n.t('store.cart')).toBe(ar['store.cart']);

    await i18n.select('en');
    expect(i18n.t('coupon.pause')).toBe(adminEn['coupon.pause']);
  });

  it('keeps a language that is chosen while those texts are on their way', async () => {
    const i18n = TestBed.inject(I18nService);

    await Promise.all([i18n.loadAdminTexts(), i18n.select('ar')]);

    expect(i18n.language()).toBe('ar');
    expect(i18n.t('coupon.pause')).toBe(adminAr['coupon.pause']);
  });

  it('has the same keys and placeholders in both languages', () => {
    const placeholders = (texts: Record<string, string>) =>
      Object.entries(texts)
        .map(([key, text]) => `${key}:${(text.match(/\{\w+\}/g) ?? []).sort().join()}`)
        .sort();

    expect(placeholders(ar)).toEqual(placeholders(en));
    expect(placeholders(adminAr)).toEqual(placeholders(adminEn));
    // Each text has one home.
    expect(Object.keys(adminEn).filter((key) => key in en)).toEqual([]);
  });
});
