import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { SettingsAdminService } from '../../../../core/settings/settings-admin.service';
import { StoreSettings } from '../../../../core/settings/settings.models';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import {
  notEmpty,
  paymentWindow,
  price,
  returnWindow,
  taxRate,
} from '../../../../shared/forms/validators';
import { SettingsPage } from '../settings-page';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

@Component({
  selector: 'app-general-settings',
  imports: [
    ReactiveFormsModule,
    ButtonDirective,
    ConfirmDialog,
    LoadError,
    Message,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './general.html',
  styleUrl: './general.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GeneralSettings extends SettingsPage {
  private readonly service = inject(SettingsAdminService);
  protected readonly t = inject(I18nService).t;

  protected readonly data = rxResource({ stream: () => this.service.get() });

  protected readonly form = inject(NonNullableFormBuilder).group({
    taxRate: ['', [notEmpty, taxRate]],
    freeShippingThreshold: ['', price],
    paymentWindowMinutes: ['', [notEmpty, paymentWindow]],
    returnWindowDays: ['', [notEmpty, returnWindow]],
  });

  protected readonly submission = formSubmission(
    this.form,
    async () => {
      const values = this.form.getRawValue();
      this.show(
        await firstValueFrom(
          this.service.save({
            taxRate: Number(values.taxRate),
            freeShippingThreshold: values.freeShippingThreshold
              ? Number(values.freeShippingThreshold)
              : null,
            paymentWindowMinutes: Number(values.paymentWindowMinutes),
            returnWindowDays: Number(values.returnWindowDays),
          }),
        ),
      );
    },
    'settings.saved',
  );

  constructor() {
    super();
    effect(() => {
      if (this.data.hasValue()) {
        this.show(this.data.value());
      }
    });
  }

  private show(settings: StoreSettings): void {
    this.form.setValue({
      taxRate: String(settings.taxRate),
      freeShippingThreshold: String(settings.freeShippingThreshold ?? ''),
      paymentWindowMinutes: String(settings.paymentWindowMinutes),
      returnWindowDays: String(settings.returnWindowDays),
    });
    this.markSaved();
  }
}
