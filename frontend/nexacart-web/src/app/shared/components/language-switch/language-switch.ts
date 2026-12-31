import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService, Language } from '../../../core/i18n/services/i18n.service';

/** Each name is written in its own language, so people can find theirs. */
const OTHER: Readonly<Record<Language, { language: Language; name: string }>> = {
  en: { language: 'ar', name: 'العربية' },
  ar: { language: 'en', name: 'English' },
};

@Component({
  selector: 'app-language-switch',
  templateUrl: './language-switch.html',
  styleUrl: './language-switch.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LanguageSwitch {
  private readonly i18n = inject(I18nService);

  /** For the header on phones. */
  readonly iconOnly = input(false);

  protected readonly other = computed(() => OTHER[this.i18n.language()]);

  protected switch(): void {
    void this.i18n.select(this.other().language);
  }
}
