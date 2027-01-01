import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Tag } from 'primeng/tag';

/** Short words in a cell, such as roles. They take as many lines as they need. */
@Component({
  selector: 'app-word-tags',
  imports: [Tag],
  templateUrl: './word-tags.html',
  styleUrl: './word-tags.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WordTags {
  readonly words = input.required<readonly string[]>();
}
