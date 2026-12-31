import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, TemplateRef, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Tag } from 'primeng/tag';
import { StoreProductSummary } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Price, savingOf } from '../price/price';
import { QuickAdd } from '../quick-add/quick-add';
import { Rating } from '../rating/rating';
import { SaveButton } from '../save-button/save-button';

/** About the first row, which is on the screen right away. */
const FIRST_ROW = 4;

/** Products as cards, each one a link to its page. */
@Component({
  selector: 'app-product-grid',
  imports: [NgTemplateOutlet, RouterLink, Price, QuickAdd, Rating, SaveButton, Tag],
  templateUrl: './product-grid.html',
  styleUrls: ['./grid.scss', './product-grid.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductGrid {
  protected readonly i18n = inject(I18nService);
  protected readonly firstRow = FIRST_ROW;
  protected readonly savingOf = savingOf;

  readonly products = input.required<readonly StoreProductSummary[]>();
  /** The main content of its page, so its first images shouldn't wait. */
  readonly leading = input(false);
  /** Below the heading that the grid belongs to. */
  readonly headingLevel = input<2 | 3>(2);
  /** What can be done with each product, in place of saving it and adding it to the cart. */
  readonly actions = input<TemplateRef<{ $implicit: StoreProductSummary }>>();
}
