import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Params, Router, RouterLink } from '@angular/router';
import { ButtonDirective, ButtonIcon, ButtonLabel } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { Permission } from '../../../../core/auth/models/auth.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  FIRST_REPORT_DAY,
  MAX_REPORT_DAYS,
  MAX_REPORT_ROWS,
  REPORTS,
  Report,
  ReportCell,
  ReportColumn,
  ReportType,
} from '../../../../core/insights/report.models';
import { ReportService } from '../../../../core/insights/report.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { DateField } from '../../../../shared/components/date-field/date-field';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { saveFile } from '../../../../shared/files/save-file';
import { toPeriod } from '../../../../shared/forms/days';
import { StatusTab, StatusTabs } from '../../status-tabs/status-tabs';
import { TableFooter } from '../../table-footer/table-footer';
import { DEFAULT_PERIOD, REPORT_PERIODS, daysOf } from '../periods';
import { SalesFigures } from '../sales-figures/sales-figures';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

const DAY_IN_MILLISECONDS = 86_400_000;

const ICONS: Readonly<Record<ReportType, string>> = {
  sales: 'pi-chart-line',
  orders: 'pi-receipt',
  products: 'pi-box',
  customers: 'pi-users',
  coupons: 'pi-ticket',
  inventory: 'pi-warehouse',
};

/** The page that a row is about, and what it needs. The sales have links of their own. */
const PAGES: Readonly<
  Record<Exclude<ReportType, 'sales'>, { readonly path: string; readonly permission: Permission }>
> = {
  orders: { path: 'orders', permission: 'orders.read' },
  products: { path: 'products', permission: 'products.read' },
  customers: { path: 'customers', permission: 'customers.read' },
  coupons: { path: 'coupons', permission: 'coupons.manage' },
  inventory: { path: 'products', permission: 'products.read' },
};

const PERIOD_TABS: readonly StatusTab[] = REPORT_PERIODS.map((period) => ({
  value: period === DEFAULT_PERIOD ? null : period,
  label: `reports.period.${period}` as const,
  count: null,
}));

/** The reports that the employee may see, and their Excel files. The choices are in the address. */
@Component({
  selector: 'app-reports',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ButtonIcon,
    ButtonLabel,
    DateField,
    EmptyState,
    LoadError,
    SalesFigures,
    StatusTabs,
    TableFooter,
    TableModule,
    PageSkeleton,
  ],
  templateUrl: './reports.html',
  styleUrl: './reports.scss',
  // The orders have too many columns for a narrow sheet.
  host: { '[class.wide]': "shownType() === 'orders'" },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Reports {
  private readonly service = inject(ReportService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly document = inject(DOCUMENT);
  private readonly injector = inject(Injector);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly maxDays = MAX_REPORT_DAYS;
  protected readonly icons = ICONS;
  protected readonly periodTabs = PERIOD_TABS;
  /** The days in the address, which are left out when a ready period is chosen. */
  protected readonly withoutDays: Params = { from: null, to: null };

  // From the query of the address, where people can write anything.
  readonly type = input<string>();
  readonly period = input<string>();
  readonly from = input<string>();
  readonly to = input<string>();
  readonly page = input<string>();

  protected readonly types = computed(() =>
    (Object.keys(REPORTS) as ReportType[]).filter((type) =>
      REPORTS[type].every((permission) => this.session.can(permission)),
    ),
  );
  /** Nothing only while the employee is being signed out. */
  protected readonly shownType = computed<ReportType | undefined>(
    () => this.types().find((type) => type === this.type()) ?? this.types()[0],
  );
  /** Days that somebody chose. Nothing when the API doesn't accept them. */
  private readonly chosenDays = computed(() => {
    const { from, to } = toPeriod(this.from(), this.to());
    return isAccepted(from, to) ? { from, to } : null;
  });
  private readonly readyPeriod = computed(
    () => REPORT_PERIODS.find((period) => period === this.period()) ?? DEFAULT_PERIOD,
  );
  /** The tab, or what no tab is called. */
  protected readonly selectedPeriod = computed(() =>
    this.chosenDays()
      ? 'chosen'
      : this.readyPeriod() === DEFAULT_PERIOD
        ? null
        : this.readyPeriod(),
  );
  /** The fields for other days are open from the start when such days are shown. */
  protected readonly choosing = linkedSignal(() => this.chosenDays() !== null);
  private readonly filter = computed(() => ({
    ...(this.chosenDays() ?? daysOf(this.readyPeriod(), new Date())),
    language: this.i18n.language(),
  }));

  protected readonly report = rxResource({
    params: () => {
      const type = this.shownType();
      return (
        type && {
          type,
          filter: {
            ...this.filter(),
            page: Math.max(1, Math.trunc(Number(this.page())) || 1),
          },
        }
      );
    },
    stream: ({ params: { type, filter } }) => this.service.get(type, filter),
  });
  /** Keeps the old rows while others are on their way, so the page doesn't jump. */
  protected readonly shown = linkedSignal<Report | null, Report | null>({
    source: () => (this.report.hasValue() ? this.report.value() : null),
    computation: (report, previous) => report ?? previous?.value ?? null,
  });
  /** All rows, while they are being printed. */
  private readonly printed = signal<Report | null>(null);
  protected readonly visible = computed(() => this.printed() ?? this.shown());
  /** The days on which orders were placed, so that no link leads to an empty list. */
  private readonly busyDays = computed(
    () =>
      new Set(
        this.visible()
          ?.sales?.days.filter((day) => day.orders > 0)
          .map(({ day }) => day),
      ),
  );
  protected readonly linksDays = computed(
    () => !!this.visible()?.sales && this.session.can('orders.read'),
  );

  protected readonly form = inject(NonNullableFormBuilder).group({
    from: ['', Validators.required],
    to: ['', Validators.required],
  });
  protected readonly periodError = signal(false);

  protected readonly exporting = signal(false);
  protected readonly printing = signal(false);

  constructor() {
    effect(() => {
      const shown = this.shown();
      // Fields that open later start with these days too.
      if (shown?.from && shown.to) {
        this.form.reset({ from: shown.from, to: shown.to });
        this.periodError.set(false);
      }
    });
  }

  protected apply(): void {
    this.periodError.set(false);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { from, to } = toPeriod(this.form.value.from, this.form.value.to);
    if (!isAccepted(from, to)) {
      this.periodError.set(true);
      return;
    }
    // Without a page, because the old one may not exist in the new report.
    void this.router.navigate([], { queryParams: { type: this.shownType(), from, to } });
  }

  protected async export(): Promise<void> {
    const type = this.shownType();
    if (!type || this.exporting()) {
      return;
    }
    this.exporting.set(true);
    try {
      const file = await firstValueFrom(this.service.export(type, this.filter()));
      saveFile(this.document, file.content, file.name ?? `${type}.xlsx`);
    } catch (failure) {
      this.toast.error(errorKey(failure));
    } finally {
      this.exporting.set(false);
    }
  }

  /** Prints all rows, not only those of this page. */
  protected async print(): Promise<void> {
    const type = this.shownType();
    const shown = this.shown();
    if (!type || !shown || this.printing()) {
      return;
    }
    if (shown.rows.totalCount > MAX_REPORT_ROWS) {
      this.toast.error('reports.print.tooLong', {
        count: this.i18n.formatNumber(MAX_REPORT_ROWS),
      });
      return;
    }
    this.printing.set(true);
    try {
      const report =
        shown.rows.totalPages > 1
          ? await firstValueFrom(
              this.service.get(type, { ...this.filter(), page: 1, pageSize: MAX_REPORT_ROWS }),
            )
          : shown;
      this.printed.set(report);
      await new Promise<void>((resolve) =>
        afterNextRender({ read: () => resolve() }, { injector: this.injector }),
      );
      // Some browsers go on while the paper is still being chosen.
      const window = this.document.defaultView!;
      window.addEventListener('afterprint', () => this.printed.set(null), { once: true });
      window.print();
    } catch (failure) {
      this.toast.error(errorKey(failure));
    } finally {
      this.printing.set(false);
    }
  }

  /** The page with what a row is about, for employees who may open it. */
  protected linkOf(key: string | null): readonly string[] | null {
    const type = this.shownType();
    if (!key || !type || type === 'sales') {
      return null;
    }
    const { path, permission } = PAGES[type];
    return this.session.can(permission) ? ['/admin', path, key] : null;
  }

  protected hasOrders(day: string | null): boolean {
    return day !== null && this.busyDays().has(day);
  }

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(rows: Report['rows']['items']): ReportCell[][] {
    return rows as unknown as ReportCell[][];
  }

  protected format(cell: ReportCell, { type }: ReportColumn): string {
    if (cell === null) {
      return '';
    }
    switch (type) {
      case 'Day':
        return this.i18n.formatDate(String(cell));
      case 'Number':
        return this.i18n.formatNumber(Number(cell));
      case 'Money':
        return this.i18n.formatPrice(Number(cell));
      default:
        return String(cell);
    }
  }
}

function isAccepted(from: string | undefined, to: string | undefined): boolean {
  return (
    !!from &&
    !!to &&
    from >= FIRST_REPORT_DAY &&
    (Date.parse(to) - Date.parse(from)) / DAY_IN_MILLISECONDS < MAX_REPORT_DAYS
  );
}
