import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { Params } from '@angular/router';
import { MenuItem } from 'primeng/api';
import { ButtonDirective } from 'primeng/button';
import { Menu } from 'primeng/menu';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Opens a page or an address such as mailto:, or does something. */
export type RowAction = {
  readonly label: TranslationKey;
  readonly icon: string;
} & (
  | { readonly link: readonly string[]; readonly query?: Params }
  | { readonly url: string }
  | {
      readonly run: () => void;
      /** Can't be undone. Comes last, below a line. */
      readonly danger?: boolean;
    }
);

/** The button at the end of a row with everything that isn't needed often. */
@Component({
  selector: 'app-row-menu',
  imports: [ButtonDirective, Menu],
  templateUrl: './row-menu.html',
  styleUrl: './row-menu.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RowMenu {
  protected readonly t = inject(I18nService).t;
  private readonly button = viewChild.required<unknown, ElementRef<HTMLElement>>('button', {
    read: ElementRef,
  });

  readonly actions = input.required<readonly RowAction[]>();
  /** The id of the element that names the row. */
  readonly describedBy = input.required<string>();

  protected readonly open = signal(false);
  protected readonly items = computed(() =>
    this.actions().flatMap((action) => this.toItems(action)),
  );

  private toItems(action: RowAction): MenuItem[] {
    const item = { label: this.t(action.label), icon: `pi ${action.icon}` };
    if ('link' in action) {
      return [{ ...item, routerLink: action.link, queryParams: action.query }];
    }
    if ('url' in action) {
      return [{ ...item, url: action.url }];
    }
    const { run, danger } = action;
    const command = () => {
      // The menu is about to disappear, and dialogs give the focus back to where it was.
      this.button().nativeElement.focus();
      run();
    };
    return danger
      ? [{ separator: true }, { ...item, command, linkClass: 'danger' }]
      : [{ ...item, command }];
  }
}
