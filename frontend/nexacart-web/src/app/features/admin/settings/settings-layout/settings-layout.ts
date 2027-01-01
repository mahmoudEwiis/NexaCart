import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';

/** The heading and the links that the pages of the settings share. */
@Component({
  selector: 'app-settings-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './settings-layout.html',
  styleUrl: './settings-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsLayout {
  protected readonly t = inject(I18nService).t;

  protected readonly links: readonly { path: string; label: TranslationKey }[] = [
    { path: '/admin/settings', label: 'settings.general' },
    { path: '/admin/settings/shipping', label: 'settings.shipping' },
  ];
}
