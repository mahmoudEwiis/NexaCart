import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  linkedSignal,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  FormArray,
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
} from '@angular/forms';
import { ButtonDirective, ButtonIcon, ButtonLabel } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../../core/api/models/api-error';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { SettingsAdminService } from '../../../../core/settings/settings-admin.service';
import { ShippingRate } from '../../../../core/settings/settings.models';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';
import { SwitchField } from '../../../../shared/components/switch-field/switch-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { notEmpty, shippingPrice } from '../../../../shared/forms/validators';
import { SettingsPage } from '../settings-page';
import { ZONES } from './zones';

type RateForm = FormGroup<{ delivered: FormControl<boolean>; price: FormControl<string> }>;

/** Where the store delivers, and for how much. The fields are in the order of the zones. */
@Component({
  selector: 'app-shipping-prices',
  imports: [
    ReactiveFormsModule,
    ButtonDirective,
    ButtonIcon,
    ButtonLabel,
    ConfirmDialog,
    LoadError,
    Message,
    PageSkeleton,
    SwitchField,
    TextField,
  ],
  templateUrl: './shipping-prices.html',
  styleUrl: './shipping-prices.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShippingPrices extends SettingsPage {
  private readonly service = inject(SettingsAdminService);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  protected readonly data = rxResource({ stream: () => this.service.shippingRates() });
  /** What the server has, in the order of the zones. */
  protected readonly rates = linkedSignal<readonly ShippingRate[]>(() =>
    this.data.hasValue() ? inZones(this.data.value()) : [],
  );
  protected readonly delivered = computed(
    () => this.rates().filter(({ price }) => price !== null).length,
  );

  protected readonly form = this.fb.group({ rates: new FormArray<RateForm>([]) });
  /** What is in the form. Null where the store doesn't deliver, and NaN for what isn't a price. */
  private readonly prices = signal<readonly (number | null)[]>([]);
  /** The places in the form that differ from what the server has. */
  protected readonly changed = computed(() => {
    const prices = this.prices();
    return new Set(
      this.rates().flatMap(({ price }, index) =>
        index < prices.length && prices[index] !== price ? [index] : [],
      ),
    );
  });

  protected readonly zones = computed(() => {
    const places = this.rates().map((rate, index) => ({ rate, index }));
    return ZONES.map(({ name, governorates }) => ({
      name,
      places: places.filter(({ rate }) => governorates.includes(rate.governorate.id)),
    })).filter((zone) => zone.places.length > 0);
  });
  /** The first price of each zone, which the others can take over. */
  protected readonly zonePrices = computed(() =>
    this.zones().map(
      ({ places }) =>
        places
          .map(({ index }) => this.prices()[index])
          .find((price) => typeof price === 'number' && !Number.isNaN(price)) ?? null,
    ),
  );

  protected readonly submission = formSubmission(
    this.form,
    async () => {
      // The others stay as they are, also when somebody else has just changed them.
      const changed = [...this.changed()];
      try {
        const saved = await firstValueFrom(
          this.service.saveShippingRates(
            changed.map((index) => ({
              governorateId: this.rates()[index].governorate.id,
              price: this.prices()[index],
            })),
          ),
        );
        this.rates.set(inZones(saved));
      } catch (failure) {
        throw withPlaces(failure, changed);
      }
      this.showAgain();
    },
    'settings.saved',
  );

  constructor() {
    super();
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.read());
    effect(() => {
      if (this.data.hasValue()) {
        // Not again after saving, which shows the result itself.
        untracked(() => this.show());
      }
    });
  }

  protected async save(): Promise<void> {
    if (this.changed().size > 0) {
      await this.submission.submit();
    }
  }

  protected discard(): void {
    this.submission.clear();
    this.showAgain();
  }

  /** Gives a whole zone one price. Where the store doesn't deliver stays closed. */
  protected level(zone: number): void {
    const price = this.zonePrices()[zone];
    for (const { index } of this.zones()[zone].places) {
      const { controls } = this.form.controls.rates.at(index);
      if (price !== null && controls.delivered.value) {
        controls.price.setValue(String(price));
      }
    }
  }

  protected override hasChanges(): boolean {
    return this.changed().size > 0;
  }

  /** The bar with its buttons goes away, so the focus needs another place. */
  private showAgain(): void {
    this.show();
    this.heading()?.nativeElement.focus();
  }

  /** Shows what the server has. */
  private show(): void {
    const { rates } = this.form.controls;
    this.rates().forEach(({ price }, index) => {
      if (index === rates.length) {
        rates.push(this.createRate(index));
      }
      rates.at(index).reset({ delivered: price !== null, price: String(price ?? '') });
    });
    this.read();
  }

  private createRate(index: number): RateForm {
    const rate: RateForm = this.fb.group({
      delivered: [false],
      price: ['', [notEmpty, shippingPrice]],
    });
    const { delivered, price } = rate.controls;
    // A closed governorate needs no price, but keeps the one it had in case it is opened again.
    delivered.valueChanges.subscribe((open) => {
      if (!open) {
        price.disable();
        return;
      }
      price.enable();
      const zone = this.zones().findIndex(({ places }) =>
        places.some((place) => place.index === index),
      );
      if (price.value === '') {
        price.setValue(String(this.zonePrices()[zone] ?? ''));
      }
    });
    return rate;
  }

  private read(): void {
    this.prices.set(
      this.form.controls.rates.controls.map(({ controls: { delivered, price } }) =>
        !delivered.value ? null : price.value.trim() === '' ? NaN : Number(price.value),
      ),
    );
  }
}

function inZones(rates: readonly ShippingRate[]): readonly ShippingRate[] {
  return ZONES.flatMap(({ governorates }) =>
    governorates.flatMap((id) => rates.find(({ governorate }) => governorate.id === id) ?? []),
  );
}

/** The server counts only the prices that were sent, so its errors need the places in the form. */
function withPlaces(failure: unknown, sent: readonly number[]): unknown {
  return failure instanceof ApiError
    ? new ApiError(
        failure.status,
        failure.code,
        failure.fields.map((error) => ({
          ...error,
          field: error.field.replace(
            /^rates\[(\d+)\]/,
            (_, index: string) => `rates[${sent[Number(index)]}]`,
          ),
        })),
        failure.traceId,
      )
    : failure;
}
