import { CanDeactivateFn } from '@angular/router';

export interface CanLeave {
  /** Asks the user first when there is something to lose. */
  canLeave(): boolean | Promise<boolean>;
}

export const unsavedChangesGuard: CanDeactivateFn<CanLeave> = (page) => page.canLeave();
