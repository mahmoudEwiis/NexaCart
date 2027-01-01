import { ChangeDetectionStrategy, Component, input, output, viewChild } from '@angular/core';
import { FileUpload } from 'primeng/fileupload';

/** A place for files from the computer. What it shows goes inside, with a button that calls open() for everybody who can't drag. */
@Component({
  selector: 'app-drop-zone',
  imports: [FileUpload],
  templateUrl: './drop-zone.html',
  styleUrl: './drop-zone.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DropZone {
  private readonly upload = viewChild.required(FileUpload);

  /** The kinds of files, such as "image/png,image/webp". */
  readonly accept = input.required<string>();
  readonly multiple = input(false);
  readonly disabled = input(false);
  readonly chosen = output<readonly File[]>();

  open(): void {
    this.upload().choose();
  }

  protected choose(files: Iterable<File>): void {
    // Clearing also empties the list of the browser.
    const chosen = [...files];
    // Otherwise choosing the same files again would do nothing.
    this.upload().clear();
    if (chosen.length > 0) {
      this.chosen.emit(chosen);
    }
  }
}
