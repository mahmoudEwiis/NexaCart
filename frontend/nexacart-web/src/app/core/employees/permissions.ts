import { Permission, User } from '../auth/models/auth.models';
import { TranslationKey } from '../i18n/models/translation.models';
import { Role } from './employee.models';

export interface PermissionGroup {
  readonly heading: TranslationKey;
  readonly permissions: readonly Permission[];
}

/** Everything that a role can allow, except the dashboard: all employees have it. */
export const PERMISSION_GROUPS: readonly PermissionGroup[] = [
  {
    heading: 'admin.group.catalog',
    permissions: [
      'products.read',
      'products.create',
      'products.update',
      'products.delete',
      'categories.manage',
      'brands.manage',
      'inventory.read',
      'inventory.adjust',
    ],
  },
  {
    heading: 'admin.group.sales',
    permissions: [
      'orders.read',
      'orders.update-status',
      'payments.refund',
      'returns.manage',
      'customers.read',
      'customers.manage',
      'coupons.manage',
      'reviews.manage',
    ],
  },
  {
    heading: 'admin.reports',
    permissions: ['reports.sales', 'reports.products', 'reports.inventory'],
  },
  {
    heading: 'admin.group.management',
    permissions: ['users.read', 'users.manage', 'roles.manage', 'settings.manage', 'audit.read'],
  },
];

/** What a permission is useless without. The same as in Permissions.cs, which adds them again. */
const REQUIRED: Partial<Record<Permission, Permission>> = {
  'products.create': 'products.read',
  'products.update': 'products.read',
  'products.delete': 'products.read',
  'inventory.adjust': 'inventory.read',
  'orders.update-status': 'orders.read',
  'payments.refund': 'orders.read',
  'customers.manage': 'customers.read',
  'users.manage': 'users.read',
};

/** Gives a permission together with what it needs, or takes it away together with what needs it. */
export function togglePermission(
  chosen: readonly Permission[],
  permission: Permission,
): readonly Permission[] {
  if (chosen.includes(permission)) {
    return chosen.filter((other) => other !== permission && REQUIRED[other] !== permission);
  }
  const required = REQUIRED[permission];
  return [...new Set([...chosen, ...(required ? [required] : []), permission])];
}

const SUPER_ADMIN = 'SuperAdmin';

/** Nobody can give a role that allows more than their own. */
export const canGive = (user: User | null, role: Role): boolean =>
  user !== null &&
  (user.roles.includes(SUPER_ADMIN) ||
    (role.name !== SUPER_ADMIN &&
      role.permissions.every((permission) => user.permissions.includes(permission))));

const BUILT_IN = [
  SUPER_ADMIN,
  'StoreManager',
  'ProductManager',
  'OrderManager',
  'InventoryManager',
] as const;

/** Only the roles that came with the store have a translation. */
export function roleNameOf(name: string, t: (key: TranslationKey) => string): string {
  const builtIn = BUILT_IN.find((role) => role === name);
  return builtIn ? t(`role.${builtIn}`) : name;
}
