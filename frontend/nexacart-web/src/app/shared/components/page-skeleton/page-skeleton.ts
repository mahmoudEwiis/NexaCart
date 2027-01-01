import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  afterNextRender,
  inject,
  input,
  signal,
} from '@angular/core';
import { Skeleton } from 'primeng/skeleton';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/**
 * Takes the place of what is still loading, in its shape:
 * - table: rows with a picture, a name and some values
 * - form: labels with fields, beside a smaller block
 * - details: blocks about one item, beside smaller ones
 * - dashboard: figures, a chart and bars
 * - comments: people with what they wrote
 * - result: a symbol with a few words, in the middle
 */
@Component({
  selector: 'app-page-skeleton',
  imports: [NgTemplateOutlet, Skeleton],
  templateUrl: './page-skeleton.html',
  styleUrl: './page-skeleton.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PageSkeleton {
  protected readonly t = inject(I18nService).t;

  readonly shape = input.required<
    'table' | 'form' | 'details' | 'dashboard' | 'comments' | 'result'
  >();

  /** Screen readers only read text that changes after it is there. */
  protected readonly announced = signal(false);

  constructor() {
    afterNextRender(() => this.announced.set(true));
  }
}
