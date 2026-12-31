import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Textarea } from 'primeng/textarea';
import { FormField } from '../form-field/form-field';

/** For texts of several lines. */
@Component({
  selector: 'app-textarea-field',
  imports: [ReactiveFormsModule, Textarea],
  templateUrl: './textarea-field.html',
  styleUrl: './textarea-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextareaField extends FormField {}
