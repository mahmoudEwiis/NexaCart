import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { NavItem } from '../../../core/navigation/nav-item';
import { Avatar } from 'primeng/avatar';

@Component({
  selector: 'app-account-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, Avatar],
  templateUrl: './account-layout.html',
  styleUrl: './account-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountLayout {
  protected readonly t = inject(I18nService).t;
  protected readonly user = inject(SessionService).user;

  protected readonly links: readonly NavItem[] = [
    { path: '/account/profile', label: 'account.profile', icon: 'pi-user' },
    { path: '/account/orders', label: 'account.orders', icon: 'pi-box' },
    { path: '/account/notifications', label: 'account.notifications', icon: 'pi-bell' },
    { path: '/account/addresses', label: 'account.addresses', icon: 'pi-map-marker' },
    { path: '/account/wishlist', label: 'store.wishlist', icon: 'pi-heart' },
    { path: '/account/security', label: 'account.security', icon: 'pi-lock' },
  ];

  protected initialOf(name: string): string {
    return [...name.trim()][0]?.toUpperCase() ?? '';
  }
}
