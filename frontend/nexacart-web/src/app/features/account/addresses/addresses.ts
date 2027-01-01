import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Observable, firstValueFrom } from 'rxjs';
import { errorKey } from '../../../core/api/models/api-error';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Address } from '../../../core/shipping/address.models';
import { AddressService } from '../../../core/shipping/address.service';
import { ToastService } from '../../../core/toast/toast.service';
import { AddressLines } from '../../../shared/components/address-lines/address-lines';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { Message } from 'primeng/message';
import { Tag } from 'primeng/tag';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../shared/components/list-skeleton/list-skeleton';

@Component({
  selector: 'app-addresses',
  imports: [
    RouterLink,
    ButtonDirective,
    AddressLines,
    ConfirmDialog,
    LoadError,
    Message,
    Tag,
    EmptyState,
    ListSkeleton,
  ],
  templateUrl: './addresses.html',
  styleUrl: './addresses.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Addresses {
  private readonly toast = inject(ToastService);
  private readonly service = inject(AddressService);
  protected readonly t = inject(I18nService).t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  protected readonly addresses = rxResource({ stream: () => this.service.getAll() });
  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);
  protected readonly toDelete = signal<Address | null>(null);

  protected makeDefault(address: Address): Promise<void> {
    return this.change(this.service.setDefault(address.id), 'orders.saved');
  }

  protected async delete(address: Address): Promise<void> {
    this.toDelete.set(address);
    if (await this.confirmation().ask()) {
      await this.change(this.service.delete(address.id), 'form.deleted');
    }
  }

  private async change(request: Observable<void>, done: TranslationKey): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(request);
      this.toast.success(done);
      // The button that was pressed is about to disappear.
      this.heading().nativeElement.focus();
    } catch (error) {
      this.error.set(errorKey(error));
    } finally {
      this.busy.set(false);
      this.addresses.reload();
    }
  }
}
