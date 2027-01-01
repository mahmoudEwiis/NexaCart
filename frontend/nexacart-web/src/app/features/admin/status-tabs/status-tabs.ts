import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { Params, RouterLink } from '@angular/router';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

export interface StatusTab {
  /** What the address says, or null for the whole list. */
  readonly value: string | null;
  readonly label: TranslationKey;
  /** Null until it is known. */
  readonly count: number | null;
  /** Somebody has to do something about these. */
  readonly hot?: boolean;
}

/** Keeps the chosen tab out of the faded edge, in pixels. */
const MARGIN = 40;

/** The states of a list with how much is in each. They are links, so every one has its address. */
@Component({
  selector: 'app-status-tabs',
  imports: [RouterLink],
  templateUrl: './status-tabs.html',
  styleUrl: './status-tabs.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusTabs {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly tabs = input.required<readonly StatusTab[]>();
  readonly selected = input.required<string | null>();
  /** Its name in the address. */
  readonly param = input.required<string>();
  /** What the tabs are, for screen readers. */
  readonly label = input<TranslationKey>('product.status');
  /** What else changes in the address. */
  readonly also = input<Params>({});

  private readonly row = viewChild.required<ElementRef<HTMLElement>>('row');

  constructor() {
    // On phones the chosen tab may be outside of what the row shows.
    afterRenderEffect(() => {
      this.tabs();
      this.selected();
      const row = this.row().nativeElement;
      const tab = row.querySelector('[aria-current]');
      if (tab) {
        const { left, right } = row.getBoundingClientRect();
        const { left: start, right: end } = tab.getBoundingClientRect();
        // Only the row moves, never the page.
        row.scrollLeft += Math.min(0, start - left - MARGIN) + Math.max(0, end - right + MARGIN);
      }
    });
  }

  /** Without a page, because the old one may not exist in the other list. */
  protected queryOf(value: string | null) {
    return { ...this.also(), [this.param()]: value, page: null };
  }
}
