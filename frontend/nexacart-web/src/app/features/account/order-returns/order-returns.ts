import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../core/api/models/api-error';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Order } from '../../../core/orders/order.models';
import { ReturnRequest } from '../../../core/orders/return.models';
import { ReturnService } from '../../../core/orders/return.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { ReturnLines } from '../../../shared/components/return-lines/return-lines';
import { ReturnStatusBadge } from '../../../shared/components/return-status/return-status';

/** What the customer gave back of a delivered order, and the way to give back more. */
@Component({
  selector: 'app-order-returns',
  imports: [RouterLink, ButtonDirective, ConfirmDialog, LoadError, ReturnLines, ReturnStatusBadge],
  template: `
    @let items = requests.hasValue() ? requests.value().items : [];
    @if (items.length > 0 || order().returnBefore || requests.error()) {
      <section aria-labelledby="returns-heading">
        <h2 id="returns-heading" #heading tabindex="-1">{{ t('return.title') }}</h2>
        @if (requests.error(); as loadError) {
          <app-load-error [error]="loadError" (retry)="requests.reload()" />
        }
        @if (error(); as text) {
          <p class="alert" role="alert">{{ t(text) }}</p>
        }
        @for (request of items; track request.id) {
          <article class="box">
            <header>
              <app-return-status [status]="request.status" />
              <bdi class="soft">{{ i18n.formatDateTime(request.createdAt) }}</bdi>
            </header>
            <p>{{ t(explanation(request)) }}</p>
            <app-return-lines [request]="request" />
            @if (request.canCancel) {
              <div class="buttons">
                <button
                  pButton
                  type="button"
                  severity="secondary"
                  loadingIcon="pi pi-spin pi-spinner"
                  [loading]="busy()"
                  (click)="cancel(request)"
                >
                  {{ t('return.cancel') }}
                </button>
              </div>
            }
          </article>
        }
        @if (order().returnBefore; as returnBefore) {
          <p class="soft">
            {{ t('return.before', { time: i18n.formatDateTime(returnBefore) }) }}
          </p>
          <div class="buttons">
            <a pButton severity="secondary" routerLink="return">{{ t('return.new') }}</a>
          </div>
        }
      </section>
    }
    <app-confirm-dialog heading="return.cancel.ask" action="return.cancel">
      <p>{{ t('return.cancel.text') }}</p>
    </app-confirm-dialog>
  `,
  styleUrls: ['../../../shared/styles/page.scss', '../../../shared/styles/order.scss'],
  styles: `
    :host {
      display: contents;
    }

    article {
      display: grid;
      gap: 0.75rem;
      padding: 1.25rem;
    }

    h2:focus {
      outline: none;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderReturns {
  private readonly returns = inject(ReturnService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly dialog = viewChild.required(ConfirmDialog);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  readonly order = input.required<Order>();
  /** The customer can return other items now. */
  readonly changed = output();

  private readonly orderId = computed(() => this.order().id);
  protected readonly requests = rxResource({
    params: () => this.orderId(),
    stream: ({ params }) => this.returns.find(params),
  });
  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  protected explanation({ status, refundedAmount }: ReturnRequest): TranslationKey {
    return status === 'Received' && refundedAmount > 0
      ? 'return.explain.Refunded'
      : `return.explain.${status}`;
  }

  protected async cancel({ id }: ReturnRequest): Promise<void> {
    if (this.busy() || !(await this.dialog().ask())) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.returns.cancel(id));
      // The button that was pressed is gone.
      this.heading()?.nativeElement.focus();
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
    // After a refusal too: the store may just have received the items.
    this.requests.reload();
    this.changed.emit();
  }
}
