import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../components/empty-state/empty-state';

@Component({
  selector: 'app-forbidden',
  imports: [RouterLink, ButtonDirective, EmptyState],
  templateUrl: './forbidden.html',
  styleUrl: './forbidden.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Forbidden {
  protected readonly t = inject(I18nService).t;
}
