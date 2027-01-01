import admin from '../translations/admin.en.json';
import en from '../translations/en.json';

/** The texts of the store, which are also there in the admin area. */
export type StoreTexts = Readonly<Record<keyof typeof en, string>>;
/** What only the admin area says. Customers never download it. */
export type AdminTexts = Readonly<Record<keyof typeof admin, string>>;

/** The English files are the reference: their keys are the only ones the application can use. */
export type TranslationKey = keyof StoreTexts | keyof AdminTexts;
