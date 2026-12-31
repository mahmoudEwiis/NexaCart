import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';

@Component({
  selector: 'app-forbidden',
  imports: [RouterLink, ButtonDirective],
  template: `
    <h1>{{ t('forbidden.title') }}</h1>
    <p>{{ t('forbidden.text') }}</p>
    <a pButton routerLink="/">{{ t('notFound.back') }}</a>
  `,
  styles: `
    :host {
      display: grid;
      justify-items: start;
      gap: 0.75rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Forbidden {
  protected readonly t = inject(I18nService).t;
}
