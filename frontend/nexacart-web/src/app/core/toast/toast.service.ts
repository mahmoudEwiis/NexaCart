import { Injectable, inject } from '@angular/core';
import { MessageService, ToastMessageOptions } from 'primeng/api';
import { TranslationKey } from '../i18n/models/translation.models';
import { I18nService, TranslationParams } from '../i18n/services/i18n.service';

/** Opens a page. */
export interface ToastLink {
  readonly label: TranslationKey;
  readonly url: string;
}

/** Does something, such as taking back what was done. The page needs another way to do it, as the message goes away. */
export interface ToastAction {
  readonly label: TranslationKey;
  readonly run: () => void;
}

/** In milliseconds. The page itself also shows what changed, so nothing is lost with the message. */
const LIFE = 6000;

/** Short messages in the corner of the screen, about what was just done. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly t = inject(I18nService).t;

  /** For the component that shows them. PrimeNG only passes on what comes after somebody listens. */
  readonly messages = new MessageService();
  private waiting: ToastMessageOptions[] | null = [];

  success(
    text: TranslationKey,
    params: TranslationParams = {},
    next?: ToastLink | ToastAction,
  ): void {
    this.show({
      severity: 'success',
      summary: this.t(text, params),
      life: LIFE,
      data: next && { ...next, label: this.t(next.label) },
    });
  }

  /** Something that isn't finished. Stays until the user closes it. */
  info(text: TranslationKey): void {
    this.show({ severity: 'info', summary: this.t(text), sticky: true });
  }

  /** Stays until the user closes it. */
  error(text: TranslationKey, params: TranslationParams = {}): void {
    this.show({ severity: 'error', summary: this.t(text, params), sticky: true });
  }

  /** The component is only downloaded after the first page, so there may be messages already. */
  start(): void {
    this.messages.addAll(this.waiting ?? []);
    this.waiting = null;
  }

  private show(message: ToastMessageOptions): void {
    if (this.waiting) {
      this.waiting.push(message);
    } else {
      this.messages.add(message);
    }
  }
}
