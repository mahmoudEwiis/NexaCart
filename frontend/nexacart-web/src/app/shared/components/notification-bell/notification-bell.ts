import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Badge } from 'primeng/badge';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { NotificationService } from '../../../core/notifications/notification.service';
import { CountPipe } from '../../pipes/count.pipe';

/** Opens the notifications, and shows how many are unread. */
@Component({
  selector: 'app-notification-bell',
  imports: [Badge, CountPipe, RouterLink],
  templateUrl: './notification-bell.html',
  styleUrl: './notification-bell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationBell {
  protected readonly t = inject(I18nService).t;
  protected readonly unread = inject(NotificationService).unread;
}
