import {
  ChangeDetectionStrategy,
  Component,
  afterNextRender,
  computed,
  inject,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { MessageService, ToastMessageOptions } from 'primeng/api';
import { ButtonDirective } from 'primeng/button';
import { Toast } from 'primeng/toast';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../core/toast/toast.service';

/** Shows what the ToastService is given. There is one for the whole application. */
@Component({
  selector: 'app-toasts',
  imports: [ButtonDirective, RouterLink, Toast],
  templateUrl: './toasts.html',
  styleUrl: './toasts.scss',
  viewProviders: [{ provide: MessageService, useFactory: () => inject(ToastService).messages }],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Toasts {
  private readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** The corner where lines end. */
  protected readonly position = computed(() =>
    this.i18n.language() === 'ar' ? 'bottom-left' : 'bottom-right',
  );

  constructor() {
    const service = inject(ToastService);
    afterNextRender(() => service.start());
  }

  protected iconOf({ severity }: ToastMessageOptions): string {
    return severity === 'error' ? 'pi-times' : severity === 'info' ? 'pi-info' : 'pi-check';
  }
}
