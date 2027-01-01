import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  Injector,
  afterNextRender,
  effect,
  inject,
} from '@angular/core';
import { NavigationEnd, NavigationError, Router, RouterOutlet } from '@angular/router';
import { PrimeNG } from 'primeng/config';
import { first } from 'rxjs';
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

    // The page from index.html stays until there is a real one.
    const document = inject(DOCUMENT);
    const injector = inject(Injector);
    inject(Router)
      .events.pipe(
        first((event) => event instanceof NavigationEnd || event instanceof NavigationError, null),
      )
      .subscribe(() =>
        afterNextRender(() => document.getElementById('starting')?.remove(), { injector }),
      );
  }
}
