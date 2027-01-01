import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StoreCategory } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Categories as cards, optionally with links to what is below them. */
@Component({
  selector: 'app-category-grid',
  imports: [RouterLink],
  templateUrl: './category-grid.html',
  styleUrls: ['./detailed-grid.scss', './category-grid.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CategoryGrid {
  protected readonly i18n = inject(I18nService);

  readonly categories = input.required<readonly StoreCategory[]>();
  readonly detailed = input(false);
}
