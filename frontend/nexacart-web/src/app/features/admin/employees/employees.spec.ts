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
import { AuditEntry } from '../../../core/audit/audit.models';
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
  lastSeenAt: null,
  canManage: true,
  createdAt: '2027-01-01T10:00:00Z',
};

const working: Employee = {
  employee: omar,
  permissions: ['dashboard.read', 'orders.read', 'orders.update-status'],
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
  let found: EmployeeSummary[];
  let activity: Partial<AuditEntry>[];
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
    found = [omar];
    activity = [];
    get.mockReset().mockImplementation((path) => {
      if (path[0] === 'auth') {
        return of(user);
      }
      if (path[1] === 'roles') {
        return of(path.length === 3 ? shownRole : [superAdmin, orderManager, packers, settler]);
      }
      if (path[1] === 'audit-logs') {
        return of({ items: activity, page: 1, totalPages: 1, totalCount: activity.length });
      }
      if (path[2] === 'counts') {
        return of({ active: 4, invited: 1, inactive: 2 });
      }
      return of(
        path.length === 3 ? details : { items: found, page: 1, totalPages: 1, totalCount: 1 },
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
      expect([...row!.querySelectorAll('app-word-tags li')].map(textOf)).toEqual([
        'Order manager',
        'Packers',
      ]);
      expect(textOf(row)).toContain('Not yet');
      expect([...page.querySelectorAll('app-status-tabs a')].map(textOf)).toEqual([
        'All 7',
        'Active 4',
        'Invited 1',
        'Deactivated 2',
      ]);
      expect(row?.querySelector('a')?.getAttribute('href')).toBe('/admin/users/21');
      expect(get).toHaveBeenCalledWith(['admin', 'users'], {
        search: undefined,
        roleId: ORDER_MANAGER,
        status: 'Active',
        page: 1,
      });
      expect(field('role')?.value).toBe(ORDER_MANAGER);
    });

    const items = () => [...document.querySelectorAll<HTMLElement>('.p-menu-item a')];
    const openMenu = async () => {
      page.querySelector<HTMLElement>('app-row-menu button')!.click();
      await settle();
    };
    const choose = async (label: string) => {
      await openMenu();
      items()
        .find((item) => textOf(item) === label)!
        .click();
      await settle();
    };

    it('changes roles in a dialog', async () => {
      await open('/admin/users');
      await press('Change the roles');
      expect(checked()).toEqual(['Order manager', 'Packers']);

      box('Order manager').click();
      details = { ...working, employee: { ...omar, roles: [{ id: '9', name: 'Packers' }] } };
      await submit('app-roles-dialog form');

      expect(put).toHaveBeenCalledWith(['admin', 'users', '21', 'roles'], {
        roleIds: ['9'],
        seenRoleIds: [ORDER_MANAGER, '9'],
      });
      expect(shownToasts()).toEqual(['The roles of Omar Adel were changed']);
      expect([...page.querySelectorAll('app-word-tags li')].map(textOf)).toEqual(['Packers']);

      // The next time it starts with what is true now.
      await press('Change the roles');
      expect(checked()).toEqual(['Packers']);
    });

    it('explains that somebody else changed the roles', async () => {
      put.mockReturnValue(throwError(() => new ApiError(409, 'employee_roles_changed')));
      await open('/admin/users');
      await press('Change the roles');
      box('Order manager').click();
      await submit('app-roles-dialog form');

      expect(textOf(page.querySelector('app-roles-dialog p-message'))).toContain(
        'Someone else changed the roles',
      );
    });

    it('invites again, and activates', async () => {
      found = [{ ...omar, isInvited: true }];
      await open('/admin/users');
      await press('Invite again');
      expect(post).toHaveBeenLastCalledWith(['admin', 'users', '21', 'invitation']);
      expect(shownToasts()).toEqual(['The invitation is on its way to Omar Adel']);

      found = [{ ...omar, isActive: false }];
      await TestBed.inject(Router).navigateByUrl('/admin/users?status=inactive');
      await settle();
      patch.mockReturnValue(of(working));
      await press('Activate');
      expect(patch).toHaveBeenLastCalledWith(['admin', 'users', '21', 'status'], {
        isActive: true,
      });
      expect(shownToasts().at(-1)).toBe('The account of Omar Adel is active again');
      expect(labels()).toContain('Change the roles');
    });

    it('deactivates from the menu with a reason', async () => {
      patch.mockReturnValue(of({ ...working, employee: { ...omar, isActive: false } }));
      await open('/admin/users');
      await choose('Deactivate the account');
      fill('reason', 'Left');
      await submit('app-deactivate-dialog form');

      expect(patch).toHaveBeenCalledWith(['admin', 'users', '21', 'status'], {
        isActive: false,
        reason: 'Left',
      });
      expect(labels()).toContain('Activate');
    });

    it('changes nothing about the own account', async () => {
      found = [{ ...omar, id: user.id, canManage: false }];
      await open('/admin/users');

      expect(textOf(page.querySelector('.steps'))).toBe('Your account');
      expect(textOf(page.querySelector('.row'))).toContain('now');
      await openMenu();
      expect(items().map(textOf)).toEqual(['View the employee']);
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

  describe('activity', () => {
    const entry = (changes: Partial<AuditEntry>): Partial<AuditEntry> => ({
      entityId: '5',
      accountName: null,
      details: null,
      userId: '21',
      createdAt: '2027-01-01T10:00:00Z',
      ...changes,
    });
    const rows = () =>
      [...page.querySelectorAll('[role="listitem"]')].map((row) => ({
        text: textOf(row.querySelector('.what')),
        notes: [...row.querySelectorAll('.note')].map(textOf),
        link: row.querySelector('a')?.getAttribute('href') ?? null,
      }));

    it('says what was done to what', async () => {
      user = { ...user, permissions: [...user.permissions, 'audit.read'] };
      activity = [
        entry({
          id: 4,
          action: 'employee.roles-changed',
          entityName: 'User',
          accountName: 'Mona Hassan',
          details: { added: ['OrderManager'], removed: ['Packers'] },
        }),
        entry({
          id: 3,
          action: 'order.cash-collected',
          entityName: 'Order',
          details: { number: '1042', grandTotal: 250 },
        }),
        entry({
          id: 2,
          action: 'coupon.changed',
          entityName: 'Coupon',
          details: { before: { isActive: true }, after: { code: 'EID', isActive: false } },
        }),
        entry({ id: 1, action: 'robot.started', entityName: 'Robot' }),
      ];
      await open('/admin/users/21/activity');

      expect(get).toHaveBeenCalledWith(['admin', 'audit-logs'], { userId: '21', page: 1 });
      expect(textOf(page.querySelector('.back'))).toBe('Omar Adel');
      const [roles, cash, coupon, unknown] = rows();
      expect(roles).toEqual({
        text: 'Changed the roles of an employee · Mona Hassan',
        notes: ['Added: Order manager', 'Removed: Packers'],
        link: '/admin/users/5',
      });
      expect(cash.text).toContain('1042');
      expect(cash.link).toBe('/admin/orders/5');
      expect(cash.notes[0]).toContain('250');
      // Without coupons.manage there is nothing to open.
      expect(coupon).toEqual({
        text: 'Changed a coupon · EID',
        notes: ['Turned off'],
        link: null,
      });
      expect(unknown.text).toBe('robot.started');
    });

    it('needs its permission', async () => {
      await open('/admin/users/21');
      expect(labels()).not.toContain('Activity log');

      await TestBed.inject(Router).navigateByUrl('/admin/users/21/activity');
      await settle();
      expect(page.querySelector('app-employee-activity')).toBeNull();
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

      expect(put).toHaveBeenCalledWith(['admin', 'users', '21', 'roles'], {
        roleIds: ['9'],
        seenRoleIds: [ORDER_MANAGER, '9'],
      });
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
      details = { ...working, employee: { ...omar, id: user.id, canManage: false } };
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
      expect(rows[0]).toContain('Never changes');
      // All about orders has a short name, and a part of it is written out.
      const allowed = (row: number) =>
        [...page.querySelectorAll(`.row:nth-child(${row}) app-word-tags li`)].map(textOf);
      expect(allowed(2)).toEqual(['Orders']);
      expect(allowed(3)).toEqual(['See orders']);
      expect(page.querySelector('.row:nth-child(3) .employees')?.getAttribute('href')).toBe(
        '/admin/users?role=9',
      );
    });

    it('can be copied, without what the user may not do', async () => {
      shownRole = role('10', 'Settlers', ['orders.read', 'settings.manage']);
      await open('/admin/roles/new?from=10');

      expect(field('name')?.value).toBe('Copy of Settlers');
      expect(checked()).toEqual(['See orders']);
      await submit('app-role-editor form:not([method])');
      expect(post).toHaveBeenLastCalledWith(['admin', 'roles'], {
        name: 'Copy of Settlers',
        permissions: ['dashboard.read', 'orders.read'],
      });
    });

    it('can be deleted from the list when nobody has them', async () => {
      user = { ...user, permissions: [...user.permissions, 'settings.manage'] };
      await open('/admin/roles');
      const menus = [...page.querySelectorAll<HTMLElement>('app-row-menu button')];
      const items = () => [...document.querySelectorAll<HTMLElement>('.p-menu-item a')];
      menus[2].click();
      await settle();
      expect(items().map(textOf)).toEqual(['View the employees', 'Make a copy']);
      menus[2].click();
      await settle();

      menus[3].click();
      await settle();
      items().at(-1)!.click();
      await settle();
      await answerQuestion(true);
      await settle();
      expect(remove).toHaveBeenCalledWith(['admin', 'roles', '10']);
      expect(shownToasts().at(-1)).toBe('Deleted.');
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
