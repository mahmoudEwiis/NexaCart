import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';

export interface Breadcrumb {
  readonly label: string;
  readonly path: string;
}

/** Where the page is in the store. The last one is the page itself. */
@Component({
  selector: 'app-breadcrumbs',
  imports: [RouterLink],
  templateUrl: './breadcrumbs.html',
  styleUrl: './breadcrumbs.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Breadcrumbs {
  protected readonly t = inject(I18nService).t;
  readonly items = input.required<readonly Breadcrumb[]>();
}
