import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../components/empty-state/empty-state';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink, ButtonDirective, EmptyState],
  templateUrl: './not-found.html',
  styleUrl: './not-found.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotFound {
  protected readonly t = inject(I18nService).t;
}
