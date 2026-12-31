import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';

/** The heading and the links that the pages of the settings share. */
@Component({
  selector: 'app-settings-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, ButtonDirective],
  template: `
    <h1>{{ t('admin.settings') }}</h1>
    <nav class="buttons" [attr.aria-label]="t('admin.settings')">
      @for (link of links; track link.path) {
        <a
          pButton
          [text]="true"
          [routerLink]="link.path"
          routerLinkActive
          [routerLinkActiveOptions]="{ exact: true }"
          ariaCurrentWhenActive="page"
          >{{ t(link.label) }}</a
        >
      }
    </nav>
    <div><router-outlet /></div>
  `,
  styleUrl: '../../../../shared/styles/page.scss',
  styles: `
    nav a[aria-current='page'] {
      background: var(--brand);
      color: #fff;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsLayout {
  protected readonly t = inject(I18nService).t;

  protected readonly links: readonly { path: string; label: TranslationKey }[] = [
    { path: '/admin/settings', label: 'settings.general' },
    { path: '/admin/settings/shipping', label: 'settings.shipping' },
  ];
}
