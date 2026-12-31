import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MenuItem } from 'primeng/api';
import { Menu } from 'primeng/menu';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** A link to sign in for guests, and a menu for signed-in users. */
@Component({
  selector: 'app-account-menu',
  imports: [Menu, NgTemplateOutlet, RouterLink],
  templateUrl: './account-menu.html',
  styleUrl: './account-menu.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountMenu {
  protected readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

  /** With its name below the icon, for the bar at the bottom of phones. */
  readonly labeled = input(false);

  protected readonly items = computed<MenuItem[]>(() => [
    {
      label: this.session.user()?.fullName,
      items: [
        { label: this.t('store.account'), icon: 'pi pi-user', routerLink: '/account/profile' },
        { label: this.t('account.orders'), icon: 'pi pi-box', routerLink: '/account/orders' },
        { label: this.t('store.wishlist'), icon: 'pi pi-heart', routerLink: '/account/wishlist' },
        {
          label: this.t('admin.title'),
          icon: 'pi pi-briefcase',
          routerLink: '/admin',
          visible: this.session.can('dashboard.read'),
        },
        {
          label: this.t('auth.signOut'),
          icon: 'pi pi-sign-out',
          command: () => void this.session.logout(),
        },
      ],
    },
  ]);
}
