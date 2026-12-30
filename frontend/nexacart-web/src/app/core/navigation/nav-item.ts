import { TranslationKey } from '../i18n/models/translation.models';

export interface NavItem {
  readonly path: string;
  readonly label: TranslationKey;
  readonly icon: string;
}
