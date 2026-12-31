import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { AddressService } from '../../../core/shipping/address.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { AddressForm } from '../address-form/address-form';

/** The page around the form, to add an address or change one. */
@Component({
  selector: 'app-address-editor',
  imports: [AddressForm, LoadError],
  template: `
    <h1>{{ t(id() ? 'address.edit' : 'address.add') }}</h1>
    @if (data.error(); as error) {
      <app-load-error [error]="error" (retry)="data.reload()" />
    } @else if (data.hasValue()) {
      <app-address-form
        [address]="data.value().address"
        [governorates]="data.value().governorates"
        (saved)="close()"
        (cancelled)="close()"
      />
    }
  `,
  styleUrl: '../../../shared/styles/page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddressEditor {
  private readonly service = inject(AddressService);
  private readonly router = inject(Router);
  protected readonly t = inject(I18nService).t;

  /** From the route. Missing for a new address. */
  readonly id = input<string>();
  private readonly addressId = computed(() => (this.id() ? Number(this.id()) : null));

  protected readonly data = rxResource({
    params: () => ({ id: this.addressId() }),
    stream: ({ params: { id } }) =>
      forkJoin({
        address: id === null ? of(null) : this.service.get(id),
        governorates: this.service.governorates(),
      }),
  });

  protected close(): void {
    void this.router.navigateByUrl('/account/addresses');
  }
}
