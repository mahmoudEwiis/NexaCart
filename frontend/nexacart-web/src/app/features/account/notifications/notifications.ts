import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { PagedResult } from '../../../core/api/models/api.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Notification, NotificationType } from '../../../core/notifications/notification.models';
import { NotificationService } from '../../../core/notifications/notification.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { Pager } from '../../../shared/components/pager/pager';
import { Message } from 'primeng/message';
import { Tag } from 'primeng/tag';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../shared/components/list-skeleton/list-skeleton';

const ICONS: Readonly<Record<NotificationType, string>> = {
  OrderConfirmed: 'pi-check',
  OrderProcessing: 'pi-box',
  OrderShipped: 'pi-truck',
  OrderDelivered: 'pi-home',
  OrderCancelled: 'pi-times',
  OrderNotPaid: 'pi-credit-card',
  OrderReturned: 'pi-undo',
};

/** Everything the customer was told. Opening the order marks what is about it as read. */
@Component({
  selector: 'app-notifications',
  imports: [RouterLink, ButtonDirective, LoadError, Pager, Message, Tag, EmptyState, ListSkeleton],
  templateUrl: './notifications.html',
  styleUrl: './notifications.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Notifications {
  private readonly service = inject(NotificationService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly icons = ICONS;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** From the address, where people can write anything. */
  readonly page = input<string>();
  private readonly pageNumber = computed(() => Math.max(1, Math.trunc(Number(this.page())) || 1));

  protected readonly notifications = rxResource({
    params: () => this.pageNumber(),
    stream: ({ params }) => this.service.find(params),
  });
  /** Keeps the last list while the next one is loading, so the page doesn't jump. */
  protected readonly shown = linkedSignal<
    PagedResult<Notification> | undefined,
    PagedResult<Notification> | undefined
  >({
    source: () => (this.notifications.hasValue() ? this.notifications.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });
  /** The newest one, which only the first page has. Null when there is nothing left to read. */
  protected readonly lastId = computed(() => {
    const list = this.shown();
    return list?.page === 1 && this.service.unread() > 0 ? (list.items[0]?.id ?? null) : null;
  });

  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  /** What comes before and after the number of the order, which has to stay in one piece. */
  protected wordsOf(type: NotificationType): readonly string[] {
    return this.t(`notifications.${type}`, { number: '|' }).split('|');
  }

  protected async readAll(lastId: number): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.service.readUntil(lastId);
      // The button that was pressed is about to disappear.
      this.focusHeading();
      this.notifications.reload();
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
  }

  protected focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}
