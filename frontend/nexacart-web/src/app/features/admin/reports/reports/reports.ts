import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective, ButtonIcon, ButtonLabel } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  FIRST_REPORT_DAY,
  MAX_REPORT_DAYS,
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
import { TableFooter } from '../../table-footer/table-footer';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

const DAY_IN_MILLISECONDS = 86_400_000;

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
    TableFooter,
    TableModule,
    PageSkeleton,
  ],
  templateUrl: './reports.html',
  styleUrl: './reports.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Reports {
  private readonly service = inject(ReportService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly document = inject(DOCUMENT);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly maxDays = MAX_REPORT_DAYS;

  // From the query of the address, where people can write anything.
  readonly type = input<string>();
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
  /** Days that the API doesn't accept are left out, which gives the last 30 days. */
  protected readonly period = computed(() => {
    const { from, to } = toPeriod(this.from(), this.to());
    return isAccepted(from, to) ? { from, to } : {};
  });
  private readonly filter = computed(() => ({
    ...this.period(),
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

  protected readonly form = inject(NonNullableFormBuilder).group({
    from: ['', Validators.required],
    to: ['', Validators.required],
  });
  protected readonly periodError = signal(false);

  protected readonly exporting = signal(false);

  constructor() {
    effect(() => {
      const shown = this.shown();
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
