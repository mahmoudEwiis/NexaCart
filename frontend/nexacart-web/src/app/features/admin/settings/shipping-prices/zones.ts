import { TranslationKey } from '../../../../core/i18n/models/translation.models';

export interface Zone {
  readonly name: TranslationKey;
  /** The IDs of its governorates, which never change. The nearest ones come first. */
  readonly governorates: readonly number[];
}

/** Governorates that usually cost the same. Only this page knows them: every governorate has a price of its own. */
export const ZONES: readonly Zone[] = [
  { name: 'settings.zone.cairo', governorates: [1, 2, 4] },
  { name: 'settings.zone.delta', governorates: [3, 9, 10, 7, 8, 6, 5, 11] },
  { name: 'settings.zone.canal', governorates: [12, 13, 14, 26, 27] },
  { name: 'settings.zone.upperEgypt', governorates: [16, 15, 17, 18, 19, 20, 21, 22] },
  { name: 'settings.zone.borders', governorates: [25, 23, 24] },
];
