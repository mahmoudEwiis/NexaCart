import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MenuItem } from 'primeng/api';
import { Menu } from 'primeng/menu';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** A link to sign in for guests, and a menu for signed-in users. */
@Component({
  selector: 'app-account-menu',
  imports: [Menu, RouterLink],
  template: `
    @if (session.user()) {
      <button
        type="button"
        class="icon-button"
        aria-haspopup="menu"
        [attr.aria-label]="t('store.account')"
        [title]="t('store.account')"
        (click)="menu.toggle($event)"
      >
        <i class="pi pi-user" aria-hidden="true"></i>
      </button>
      <p-menu #menu [model]="items()" [popup]="true" appendTo="body" />
    } @else {
      <a
        class="icon-button"
        routerLink="/login"
        [attr.aria-label]="t('auth.signIn')"
        [title]="t('auth.signIn')"
      >
        <i class="pi pi-user" aria-hidden="true"></i>
      </a>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountMenu {
  protected readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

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
