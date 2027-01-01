import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Badge } from 'primeng/badge';
import { SessionService } from '../../core/auth/services/session.service';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { ADMIN_NAVIGATION } from '../../core/navigation/admin-navigation';
import { AdminQueuesService } from '../../core/navigation/admin-queues.service';
import { AccountMenu } from '../../shared/components/account-menu/account-menu';
import { Brand } from '../../shared/components/brand/brand';
import { LanguageSwitch } from '../../shared/components/language-switch/language-switch';
import { NavDrawer } from '../../shared/components/nav-drawer/nav-drawer';
import { CountPipe } from '../../shared/pipes/count.pipe';
import { ApiStatus } from './api-status/api-status';

@Component({
  selector: 'app-admin-layout',
  imports: [
    NgTemplateOutlet,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    AccountMenu,
    ApiStatus,
    Badge,
    Brand,
    CountPipe,
    LanguageSwitch,
    NavDrawer,
  ],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.scss',
  providers: [AdminQueuesService],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLayout {
  private readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

  protected readonly waiting = inject(AdminQueuesService).counts;

  /** Only the pages that the user can open. */
  protected readonly groups = computed(() =>
    ADMIN_NAVIGATION.map(({ heading, items }) => ({
      heading,
      items: items.filter((item) => this.session.can(...item.permissions)),
    })).filter((group) => group.items.length > 0),
  );
}
