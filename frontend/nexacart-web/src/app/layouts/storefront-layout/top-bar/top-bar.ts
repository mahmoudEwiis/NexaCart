import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { LanguageSwitch } from '../../../shared/components/language-switch/language-switch';

/** The line above the header, where there is room for one. */
@Component({
  selector: 'app-top-bar',
  imports: [RouterLink, LanguageSwitch],
  templateUrl: './top-bar.html',
  styleUrl: './top-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopBar {
  protected readonly t = inject(I18nService).t;
}
