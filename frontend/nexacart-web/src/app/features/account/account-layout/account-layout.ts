import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { NavItem } from '../../../core/navigation/nav-item';

@Component({
  selector: 'app-account-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <nav [attr.aria-label]="t('store.account')">
      <ul>
        @for (link of links; track link.path) {
          <li>
            <a [routerLink]="link.path" routerLinkActive="active" ariaCurrentWhenActive="page">
              <i class="pi {{ link.icon }}" aria-hidden="true"></i>
              {{ t(link.label) }}
            </a>
          </li>
        }
      </ul>
    </nav>
    <div class="page">
      <router-outlet />
    </div>
  `,
  styleUrl: './account-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountLayout {
  protected readonly t = inject(I18nService).t;

  protected readonly links: readonly NavItem[] = [
    { path: '/account/profile', label: 'account.profile', icon: 'pi-user' },
    { path: '/account/orders', label: 'account.orders', icon: 'pi-box' },
    { path: '/account/notifications', label: 'account.notifications', icon: 'pi-bell' },
    { path: '/account/addresses', label: 'account.addresses', icon: 'pi-map-marker' },
    { path: '/account/wishlist', label: 'store.wishlist', icon: 'pi-heart' },
    { path: '/account/security', label: 'account.security', icon: 'pi-lock' },
  ];
}
