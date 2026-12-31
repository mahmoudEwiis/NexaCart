import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Brand } from '../../../shared/components/brand/brand';
import { STORE_LINKS, StoreLink } from '../store-navigation';

@Component({
  selector: 'app-store-footer',
  imports: [Brand, RouterLink],
  templateUrl: './store-footer.html',
  styleUrl: './store-footer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoreFooter {
  protected readonly t = inject(I18nService).t;
  protected readonly year = new Date().getFullYear();

  protected readonly links: readonly StoreLink[] = [
    STORE_LINKS.products,
    STORE_LINKS.offers,
    STORE_LINKS.categories,
    STORE_LINKS.orders,
  ];
}
