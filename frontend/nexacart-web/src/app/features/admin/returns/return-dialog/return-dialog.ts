import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReturnService } from '../../../../core/orders/admin-return.service';
import { ANSWER_MAX_LENGTH, AdminReturn, ReturnItem } from '../../../../core/orders/return.models';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../../shared/forms/validators';

export type ReturnAction = 'approve' | 'reject' | 'receive';

/** Asks what an action needs to know, and does it. */
@Component({
  selector: 'app-return-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextareaField],
  template: `
    <dialog #dialog aria-labelledby="return-dialog-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="return-dialog-heading">{{ t(heading()) }}</h1>
        <p>{{ t(explanation()) }}</p>
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        @if (action() === 'receive') {
          <fieldset>
            <legend>{{ t('returns.restock') }}</legend>
            @for (item of details()?.return?.items; track item.id) {
              @if (controlOf(item); as control) {
                <div class="item">
                  <label [attr.for]="'restock.' + item.id">
                    <bdi>{{ i18n.textOf(item.productName, item.productNameAr) }}</bdi>
                    <bdi class="soft">{{ item.sku }}</bdi>
                  </label>
                  <select
                    [id]="'restock.' + item.id"
                    [attr.name]="'restock.' + item.id"
                    [formControl]="control"
                  >
                    @for (count of choicesOf(item); track count) {
                      <option [ngValue]="count">{{ count }}</option>
                    }
                  </select>
                </div>
              }
            }
          </fieldset>
        } @else {
          <app-textarea-field
            name="answer"
            [label]="action() === 'reject' ? 'field.rejection' : 'field.answer'"
            [hint]="action() === 'reject' ? 'field.rejection.hint' : 'field.answer.hint'"
            [required]="action() === 'reject'"
            [control]="form.controls.answer"
          />
        }
        <div class="buttons">
          <button pButton type="button" severity="secondary" (click)="dialog.close()">
            {{ t('orders.back') }}
          </button>
          <button
            pButton
            type="submit"
            [severity]="action() === 'reject' ? 'danger' : 'primary'"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t(heading()) }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrls: [
    '../../../../shared/components/confirm-dialog/confirm-dialog.scss',
    '../../../account/return-page/return-page.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnDialog {
  private readonly service = inject(AdminReturnService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly details = signal<AdminReturn | null>(null);
  protected readonly action = signal<ReturnAction>('approve');
  private saved: AdminReturn | null = null;

  protected readonly heading = computed(() => `returns.do.${this.action()}` as const);
  protected readonly explanation = computed(() => `returns.explain.${this.action()}` as const);

  private readonly fb = inject(NonNullableFormBuilder);
  /** By the id of the item. */
  private readonly restock = this.fb.record<number>({});
  protected readonly form = this.fb.group({
    answer: [''],
    restock: this.restock,
  });

  protected readonly submission = formSubmission(this.form, async () => {
    this.saved = await firstValueFrom(this.send(this.details()!));
    this.dialog().nativeElement.close();
  });

  /** Resolves to the changed return, or to null when nothing was changed. */
  open(action: ReturnAction, details: AdminReturn): Promise<AdminReturn | null> {
    this.saved = null;
    this.submission.clear();

    const { answer } = this.form.controls;
    const restock = this.restock;
    answer.setValidators([
      ...(action === 'reject' ? [notEmpty] : []),
      maximumLength(ANSWER_MAX_LENGTH),
    ]);
    answer.reset();
    for (const id of Object.keys(restock.controls)) {
      restock.removeControl(id);
    }
    for (const { id, quantity } of details.return.items) {
      // What came back damaged is rarely good enough.
      const usable = details.return.reason === 'Damaged' ? 0 : quantity;
      restock.addControl(String(id), this.fb.control(usable));
    }
    this.action.set(action);
    this.details.set(details);

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.saved), { once: true }),
    );
  }

  protected controlOf(item: ReturnItem): FormControl<number> | null {
    return this.restock.controls[item.id] ?? null;
  }

  protected choicesOf({ quantity }: ReturnItem): number[] {
    return Array.from({ length: quantity + 1 }, (_, count) => count);
  }

  private send({ return: { id }, version }: AdminReturn) {
    const { answer, restock } = this.form.getRawValue();
    switch (this.action()) {
      case 'approve':
        return this.service.approve(id, version, answer.trim() || null);
      case 'reject':
        return this.service.reject(id, version, answer.trim());
      case 'receive':
        return this.service.receive(
          id,
          version,
          Object.entries(restock).map(([item, quantity]) => ({ id: Number(item), quantity })),
        );
    }
  }
}
