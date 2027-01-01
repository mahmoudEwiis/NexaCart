import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { Permission, User } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { Employee, EmployeeSummary, Role } from '../../../core/employees/employee.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { loginAs, productManager } from '../../../testing/users';
import { answerQuestion, controlOf, shownToasts } from '../../../testing/controls';

// The list of employees reads it from the address, where it has to look like an id.
const ORDER_MANAGER = '6f9619ff-8b86-4d01-b42d-00cf4fc964f6';

const omar: EmployeeSummary = {
  id: '21',
  fullName: 'Omar Adel',
  email: 'omar@example.com',
  phoneNumber: '+201212345678',
  isActive: true,
  isInvited: false,
  roles: [
    { id: ORDER_MANAGER, name: 'OrderManager' },
    { id: '9', name: 'Packers' },
  ],
  createdAt: '2027-01-01T10:00:00Z',
};

const working: Employee = {
  employee: omar,
  permissions: ['dashboard.read', 'orders.read', 'orders.update-status'],
  lastSeenAt: null,
  canManage: true,
  deactivation: null,
};

const role = (
  id: string,
  name: string,
  permissions: readonly Permission[],
  changes: Partial<Role> = {},
): Role => ({
  id,
  name,
  isBuiltIn: !['9', '10'].includes(id),
  canChange: id !== '1',
  permissions: ['dashboard.read', ...permissions],
  employeeCount: 0,
  version: `v${id}`,
  ...changes,
});

const superAdmin = role('1', 'SuperAdmin', ['orders.read', 'settings.manage'], {
  employeeCount: 1,
});
const orderManager = role(ORDER_MANAGER, 'OrderManager', ['orders.read', 'orders.update-status']);
const packers = role('9', 'Packers', ['orders.read'], { employeeCount: 2 });
const settler = role('10', 'Settlers', ['settings.manage']);

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('employees and roles', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let user: User;
  let details: Employee;
  let shownRole: Role;
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const put = vi.fn<Call>();
  const patch = vi.fn<Call>();
  const remove = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    user = {
      ...productManager,
      roles: ['Lead'],
      permissions: [
        'dashboard.read',
        'orders.read',
        'orders.update-status',
        'users.read',
        'users.manage',
        'roles.manage',
      ],
    };
    details = working;
    shownRole = packers;
    get.mockReset().mockImplementation((path) => {
      if (path[0] === 'auth') {
        return of(user);
      }
      if (path[1] === 'roles') {
        return of(path.length === 3 ? shownRole : [superAdmin, orderManager, packers, settler]);
      }
      return of(
        path.length === 3 ? details : { items: [omar], page: 1, totalPages: 1, totalCount: 1 },
      );
    });
    post.mockReset().mockImplementation((path) => of(path[0] === 'auth' ? loginAs(user) : details));
    put.mockReset().mockImplementation((path) => of(path[1] === 'roles' ? shownRole : details));
    patch.mockReset();
    remove.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get, post, put, patch, delete: remove } },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url: string): Promise<void> {
    await TestBed.inject(SessionService).login({ email: user.email, password: 'Passw0rd1' });
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const url = () => TestBed.inject(Router).url;
  const textOf = (element: Element | null | undefined) =>
    element?.textContent.replace(/\s+/g, ' ').trim() ?? null;
  const field = (name: string) => controlOf<HTMLInputElement>(page, name);
  const box = (label: string) =>
    [...page.querySelectorAll('label')]
      .find((element) => textOf(element) === label)!
      .querySelector('input')!;
  const checked = () =>
    [...page.querySelectorAll('label:has(:checked)')].map((element) => textOf(element));
  const labels = () => [...page.querySelectorAll('main :is(a, button):not(dialog *)')].map(textOf);

  function fill(name: string, value: string): void {
    const element = field(name)!;
    element.value = value;
    element.dispatchEvent(new Event(element.tagName === 'SELECT' ? 'change' : 'input'));
  }

  async function submit(form: string): Promise<void> {
    page.querySelector(form)!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  }

  async function press(label: string): Promise<void> {
    [...page.querySelectorAll<HTMLElement>('main :is(a, button)')]
      .find((element) => textOf(element) === label)!
      .click();
    await settle();
  }

  describe('list of employees', () => {
    it('shows who does what', async () => {
      await open(`/admin/users?role=${ORDER_MANAGER}&status=active`);

      const row = page.querySelector('.row');
      expect(textOf(row)).toContain('Omar Adel');
      expect(textOf(row)).toContain('Order manager and Packers');
      expect(row?.querySelector('a')?.getAttribute('href')).toBe('/admin/users/21');
      expect(get).toHaveBeenCalledWith(['admin', 'users'], {
        search: undefined,
        roleId: ORDER_MANAGER,
        isActive: true,
        page: 1,
      });
      expect(field('role')?.value).toBe(ORDER_MANAGER);
    });

    it('only lets managers add employees', async () => {
      user = { ...user, permissions: ['dashboard.read', 'users.read'] };
      await open('/admin/users');
      expect(labels()).not.toContain('Add an employee');

      await TestBed.inject(Router).navigateByUrl('/admin/users/new');
      await settle();
      expect(field('email')).toBeNull();
    });
  });

  describe('invitation', () => {
    it('needs a role', async () => {
      await open('/admin/users/new');
      fill('fullName', 'Omar Adel');
      fill('email', 'omar@example.com');
      fill('phoneNumber', '01212345678');
      await submit('app-employee-editor form');

      expect(textOf(page.querySelector('[id="roleIds-error"]'))).toBe('Choose at least one.');
      expect(post).not.toHaveBeenCalledWith(['admin', 'users'], expect.anything());

      box('Order manager').click();
      await submit('app-employee-editor form');

      expect(post).toHaveBeenLastCalledWith(['admin', 'users'], {
        fullName: 'Omar Adel',
        email: 'omar@example.com',
        phoneNumber: '01212345678',
        language: 'en',
        roleIds: [ORDER_MANAGER],
      });
      expect(url()).toBe('/admin/users/21');
    });

    it('offers no role that may do more than the user', async () => {
      await open('/admin/users/new');

      expect(box('Order manager').disabled).toBe(false);
      expect(box('Packers').disabled).toBe(false);
      expect(box('Settlers').disabled).toBe(true);
      expect(box('Super admin').disabled).toBe(true);
    });

    it('offers super admins everything', async () => {
      user = { ...user, roles: ['SuperAdmin'] };
      await open('/admin/users/new');

      expect(box('Super admin').disabled).toBe(false);
    });

    it('can be sent again', async () => {
      details = { ...working, employee: { ...omar, isInvited: true } };
      await open('/admin/users/21');
      await press('Send the invitation again');

      expect(post).toHaveBeenLastCalledWith(['admin', 'users', '21', 'invitation']);
      expect(shownToasts().at(-1)).toBe('The invitation is on its way.');
    });
  });

  describe('page of an employee', () => {
    it('shows what the roles allow and changes them', async () => {
      await open('/admin/users/21');
      expect(textOf(page.querySelector('[aria-labelledby="allowed-heading"]'))).toContain(
        'Change the status of orders',
      );
      expect(checked()).toEqual(['Order manager', 'Packers']);

      box('Order manager').click();
      await submit('app-employee-details section form');

      expect(put).toHaveBeenCalledWith(['admin', 'users', '21', 'roles'], { roleIds: ['9'] });
      expect(shownToasts().at(-1)).toBe('Saved.');
    });

    it('deactivates with a reason and activates again', async () => {
      patch.mockReturnValue(
        of({
          ...working,
          employee: { ...omar, isActive: false },
          deactivation: { reason: 'Left', userName: 'Mona', createdAt: '2027-01-02T10:00:00Z' },
        }),
      );
      await open('/admin/users/21');
      await press('Deactivate the account');
      fill('reason', 'Left');
      await submit('app-deactivate-dialog form');

      expect(patch).toHaveBeenCalledWith(['admin', 'users', '21', 'status'], {
        isActive: false,
        reason: 'Left',
      });
      expect(textOf(page.querySelector('.notice'))).toContain('Left');

      patch.mockReturnValue(of(working));
      await press('Activate the account');
      expect(patch).toHaveBeenLastCalledWith(['admin', 'users', '21', 'status'], {
        isActive: true,
      });
      expect(page.querySelector('.notice')).toBeNull();
    });

    it('explains why nobody changes their own account', async () => {
      details = { ...working, employee: { ...omar, id: user.id }, canManage: false };
      await open(`/admin/users/${user.id}`);

      expect(textOf(page.querySelector('main'))).toContain('This is your own account');
      expect(page.querySelector('app-role-picker')).toBeNull();
      expect(labels()).not.toContain('Deactivate the account');
    });
  });

  describe('roles', () => {
    it('are listed with what they allow', async () => {
      await open('/admin/roles');

      const rows = [...page.querySelectorAll('.row')].map(textOf);
      expect(rows[0]).toContain('Super admin');
      expect(rows[0]).toContain('Can do everything');
      const cells = (row: number) =>
        [...page.querySelectorAll(`.row:nth-child(${row}) td`)].map(textOf);
      expect(cells(2)[0]).toBe('2');
      expect(cells(3)[1]).toBe('2');
    });

    it('choose what a permission needs together with it', async () => {
      await open('/admin/roles/new');
      fill('name', ' Night shift ');
      box('Change the status of orders').click();
      await settle();
      expect(checked()).toEqual(['See orders', 'Change the status of orders']);

      box('See orders').click();
      await settle();
      expect(checked()).toEqual([]);

      box('Change the status of orders').click();
      await submit('app-role-editor form:not([method])');
      expect(post).toHaveBeenLastCalledWith(['admin', 'roles'], {
        name: 'Night shift',
        permissions: ['orders.read', 'orders.update-status'],
      });
      expect(url()).toBe('/admin/roles');
    });

    it('only offer permissions that the user has', async () => {
      await open('/admin/roles/9');

      expect(box('See orders').disabled).toBe(false);
      expect(box('See products').disabled).toBe(true);
    });

    it('send the version, and explain a change of somebody else', async () => {
      put.mockReturnValue(throwError(() => new ApiError(409, 'role_changed')));
      await open('/admin/roles/9');
      box('See orders').click();
      await submit('app-role-editor form:not([method])');

      expect(put).toHaveBeenCalledWith(['admin', 'roles', '9'], {
        name: 'Packers',
        permissions: ['dashboard.read'],
        version: 'v9',
      });
      expect(
        textOf(page.querySelector('p-message[data-pc-severity="error"], .p-message-error')),
      ).toContain('Someone else changed this role');
    });

    it('can be deleted when nobody has them', async () => {
      await open('/admin/roles/9');
      expect(labels()).not.toContain('Delete the role');

      shownRole = settler;
      await TestBed.inject(Router).navigateByUrl('/admin/roles/10');
      await settle();
      await press('Delete the role');
      await answerQuestion(true);
      await settle();

      expect(remove).toHaveBeenCalledWith(['admin', 'roles', '10']);
      expect(url()).toBe('/admin/roles');
    });

    it('of super admins stay as they are', async () => {
      shownRole = superAdmin;
      await open('/admin/roles/1');

      expect(field('name')).toBeNull();
      expect(box('See orders').disabled).toBe(true);
      expect(labels()).not.toContain('Save');
    });
  });
});
