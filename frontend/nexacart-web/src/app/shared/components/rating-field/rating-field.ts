import { ChangeDetectionStrategy, Component, effect, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { MAX_RATING } from '../../../core/reviews/review.models';
import { FormField } from '../form-field/form-field';

/** Chooses from one to five stars. Zero means that nothing was chosen. */
@Component({
  selector: 'app-rating-field',
  imports: [ReactiveFormsModule],
  template: `
    <label [attr.for]="name()">{{ t(label()) }}</label>
    <div class="stars">
      <input
        type="range"
        min="0"
        [max]="max"
        step="1"
        [id]="name()"
        [attr.name]="name()"
        [formControl]="control()"
        [style.--stars]="stars()"
        [attr.aria-valuetext]="stars() ? t('rating.of', { stars: stars() }) : t('rating.none')"
        [attr.aria-invalid]="error() !== null"
        [attr.aria-describedby]="describedBy()"
        (blur)="announceError()"
      />
    </div>
    @if (error(); as text) {
      <p class="error" id="{{ name() }}-error">{{ t(text) }}</p>
    }
  `,
  styleUrls: ['../form-field/form-field.scss', './rating-field.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RatingField extends FormField<number> {
  protected readonly max = MAX_RATING;
  protected readonly stars = signal(0);

  constructor() {
    super();
    effect((onCleanup) => {
      const control = this.control();
      this.stars.set(control.value);
      const subscription = control.valueChanges.subscribe((value) => this.stars.set(value));
      onCleanup(() => subscription.unsubscribe());
    });
  }
}
