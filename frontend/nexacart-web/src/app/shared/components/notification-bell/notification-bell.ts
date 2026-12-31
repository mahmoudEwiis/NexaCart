import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { NotificationService } from '../../../core/notifications/notification.service';

/** Opens the notifications, and shows how many are unread. */
@Component({
  selector: 'app-notification-bell',
  imports: [RouterLink],
  template: `
    <a
      class="icon-button"
      routerLink="/account/notifications"
      [attr.aria-label]="
        unread() ? t('notifications.withCount', { count: unread() }) : t('account.notifications')
      "
      [title]="t('account.notifications')"
    >
      <i class="pi pi-bell" aria-hidden="true"></i>
      @if (unread(); as count) {
        <span class="count" aria-hidden="true">{{ count > 99 ? '99+' : count }}</span>
      }
    </a>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationBell {
  protected readonly t = inject(I18nService).t;
  protected readonly unread = inject(NotificationService).unread;
}
