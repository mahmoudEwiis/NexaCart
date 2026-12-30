import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink, ButtonDirective],
  template: `
    <h1>{{ t('notFound.title') }}</h1>
    <p>{{ t('notFound.text') }}</p>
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
export class NotFound {
  protected readonly t = inject(I18nService).t;
}
