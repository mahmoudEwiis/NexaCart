import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  inject,
  input,
} from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReturnRequest } from '../../../core/orders/return.models';

/** What a customer gives back, why, and what the store says. */
@Component({
  selector: 'app-return-lines',
  templateUrl: './return-lines.html',
  styleUrl: './return-lines.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnLines {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly request = input.required<ReturnRequest>();
  readonly forEmployees = input(false, { transform: booleanAttribute });
  protected readonly reason = computed(() => `return.reason.${this.request().reason}` as const);
}
