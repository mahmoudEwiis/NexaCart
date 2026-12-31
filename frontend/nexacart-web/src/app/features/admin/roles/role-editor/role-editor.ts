import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom, of } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { Permission } from '../../../../core/auth/models/auth.models';
import { SessionService } from '../../../../core/auth/services/session.service';
import { ROLE_NAME_MAX_LENGTH, Role } from '../../../../core/employees/employee.models';
import { roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { CanLeave } from '../../../../shared/forms/unsaved-changes.guard';
import { maximumLength, notEmpty } from '../../../../shared/forms/validators';
import { PermissionPicker } from '../permission-picker/permission-picker';

/** Adds a role or changes what it allows. */
@Component({
  selector: 'app-role-editor',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    LoadError,
    PermissionPicker,
    TextField,
  ],
  templateUrl: './role-editor.html',
  styleUrls: ['../../../../shared/styles/page.scss', './role-editor.scss'],
  host: { '(window:beforeunload)': 'warnBeforeClosing($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RoleEditor implements CanLeave {
  private readonly toast = inject(ToastService);
  private readonly service = inject(RoleService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  protected readonly t = inject(I18nService).t;

  private readonly leaving = viewChild.required<ConfirmDialog>('leaving');
  private readonly deletion = viewChild.required<ConfirmDialog>('deletion');

  /** From the route. Missing for a new role. */
  readonly id = input<string>();

  protected readonly data = rxResource({
    params: () => ({ id: this.id() }),
    stream: ({ params: { id } }) => (id ? this.service.get(Number(id)) : of(null)),
  });
  protected readonly role = computed(() => (this.data.hasValue() ? this.data.value() : null));
  protected readonly title = computed(() => {
    const role = this.role();
    return role ? roleNameOf(role.name, this.t) : this.t(this.id() ? 'roles.edit' : 'roles.add');
  });

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [notEmpty, maximumLength(ROLE_NAME_MAX_LENGTH)]],
    permissions: [[] as readonly Permission[]],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    this.deleteError.set(null);
    const { name, permissions } = this.form.getRawValue();
    const saved = await firstValueFrom(
      this.service.save({ name: name.trim(), permissions }, this.role()),
    );
    this.form.markAsPristine();
    if (this.session.user()?.roles.includes(saved.name)) {
      // The menu has to follow what the user may do now.
      await this.session.reloadUser();
    }
    await this.router.navigateByUrl('/admin/roles');
  });
  protected readonly deleteError = signal<TranslationKey | null>(null);

  constructor() {
    effect(() => {
      const role = this.role();
      if (role) {
        this.form.setValue({ name: role.name, permissions: role.permissions });
      }
    });
  }

  canLeave(): boolean | Promise<boolean> {
    return !this.form.dirty || this.leaving().ask();
  }

  protected warnBeforeClosing(event: BeforeUnloadEvent): void {
    if (this.form.dirty) {
      event.preventDefault();
    }
  }

  protected async delete(role: Role): Promise<void> {
    this.deleteError.set(null);
    if (!(await this.deletion().ask())) {
      return;
    }
    try {
      await firstValueFrom(this.service.delete(role.id));
      this.toast.success('form.deleted');
      this.form.markAsPristine();
      await this.router.navigateByUrl('/admin/roles');
    } catch (failure) {
      this.deleteError.set(errorKey(failure));
    }
  }
}
