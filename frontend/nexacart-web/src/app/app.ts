import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { PrimeNG } from 'primeng/config';
import { I18nService } from './core/i18n/services/i18n.service';
import { Toasts } from './shared/components/toasts/toasts';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Toasts],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  constructor() {
    const primeng = inject(PrimeNG);
    const t = inject(I18nService).t;
    // What PrimeNG writes by itself.
    effect(() =>
      primeng.setTranslation({
        emptyMessage: t('form.noMatches'),
        emptyFilterMessage: t('form.noMatches'),
      }),
    );
  }
}
