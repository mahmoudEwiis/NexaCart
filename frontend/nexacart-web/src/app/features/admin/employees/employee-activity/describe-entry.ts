import { AuditEntry } from '../../../../core/audit/audit.models';
import { Permission } from '../../../../core/auth/models/auth.models';
import { PERMISSION_GROUPS, roleNameOf } from '../../../../core/employees/permissions';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';

/** What is recorded, as in AuditActions.cs. */
const ICONS = {
  'brand.deleted': 'pi-trash',
  'category.deleted': 'pi-trash',
  'coupon.changed': 'pi-ticket',
  'coupon.created': 'pi-ticket',
  'coupon.deleted': 'pi-trash',
  'customer.activated': 'pi-check-circle',
  'customer.deactivated': 'pi-ban',
  'employee.activated': 'pi-check-circle',
  'employee.created': 'pi-user-plus',
  'employee.deactivated': 'pi-ban',
  'employee.roles-changed': 'pi-id-card',
  'order.cash-collected': 'pi-wallet',
  'order.shipment-changed': 'pi-truck',
  'password.changed': 'pi-key',
  'password.reset': 'pi-key',
  'payment.refunded': 'pi-replay',
  'product.deleted': 'pi-trash',
  'report.exported': 'pi-download',
  'return.approved': 'pi-check',
  'return.received': 'pi-box',
  'return.rejected': 'pi-times',
  'review.approved': 'pi-star',
  'review.rejected': 'pi-times',
  'role.changed': 'pi-shield',
  'role.created': 'pi-shield',
  'role.deleted': 'pi-trash',
  'settings.changed': 'pi-cog',
  'shipping-rates.changed': 'pi-truck',
} as const;
type Action = keyof typeof ICONS;

const REPORTS = ['sales', 'orders', 'products', 'customers', 'coupons', 'inventory'] as const;
const PERMISSIONS = PERMISSION_GROUPS.flatMap((group) => group.permissions);

interface Target {
  readonly text: string;
  /** Null when it is gone, or when the reader may not open it. */
  readonly link: readonly string[] | null;
}

export interface Description {
  readonly icon: string;
  readonly label: string;
  /** What it was done to. */
  readonly target: Target | null;
  /** What exactly was changed, and why. */
  readonly notes: readonly string[];
}

/** Puts a record in words. */
export function describeEntry(
  entry: AuditEntry,
  i18n: I18nService,
  can: (permission: Permission) => boolean,
): Description {
  const action = entry.action as Action;
  const isKnown = Object.hasOwn(ICONS, action);
  return {
    icon: isKnown ? ICONS[action] : 'pi-circle',
    // A newer server may record more than this page knows.
    label: isKnown ? i18n.t(`audit.${action}`) : entry.action,
    target: targetOf(entry, i18n, can),
    notes: notesOf(entry, i18n),
  };
}

function targetOf(
  { action, entityName, entityId, accountName, userId, details }: AuditEntry,
  { t }: I18nService,
  can: (permission: Permission) => boolean,
): Target | null {
  const isDeleted = action.endsWith('.deleted');
  const open = (text: string | null, permission: Permission, ...link: string[]): Target | null =>
    text === null ? null : { text, link: can(permission) && !isDeleted ? link : null };
  const orOnlyLink = (key: TranslationKey, permission: Permission, ...link: string[]) =>
    can(permission) ? open(t(key), permission, ...link) : null;

  switch (entityName) {
    case 'Brand':
    case 'Category':
    case 'Product': {
      const name = textIn(details, 'name');
      return name === null ? null : { text: name, link: null };
    }
    case 'Coupon':
      return open(
        textIn(details, 'code') ?? textIn(valueIn(details, 'after'), 'code'),
        'coupons.manage',
        '/admin/coupons',
        entityId,
      );
    case 'Order': {
      const number = textIn(details, 'number');
      return open(
        number === null ? null : t('inventory.order', { number }),
        'orders.read',
        '/admin/orders',
        entityId,
      );
    }
    case 'Payment': {
      const orderId = textIn(details, 'orderId');
      return orderId === null
        ? null
        : orOnlyLink('audit.openOrder', 'orders.read', '/admin/orders', orderId);
    }
    case 'ReturnRequest':
      return orOnlyLink('audit.openReturn', 'returns.manage', '/admin/returns', entityId);
    case 'ProductReview': {
      const productId = textIn(details, 'productId');
      return productId === null
        ? null
        : orOnlyLink('audit.openProduct', 'products.read', '/admin/products', productId);
    }
    case 'Role': {
      const name = textIn(details, 'name');
      return open(
        name === null ? null : roleNameOf(name, t),
        'roles.manage',
        '/admin/roles',
        entityId,
      );
    }
    case 'User':
      // Nobody has to read that it was their own password.
      if (entityId === userId) {
        return null;
      }
      return action.startsWith('customer.')
        ? open(accountName, 'customers.read', '/admin/customers', entityId)
        : open(accountName, 'users.read', '/admin/users', entityId);
    case 'Report': {
      const report = REPORTS.find((type) => type === entityId.toLowerCase());
      return report ? { text: t(`reports.${report}`), link: null } : null;
    }
    case 'ShippingRates':
      return orOnlyLink('settings.shipping', 'settings.manage', '/admin/settings/shipping');
    default:
      return null;
  }
}

function notesOf({ action, details }: AuditEntry, i18n: I18nService): readonly string[] {
  const { t } = i18n;
  const list = (key: 'audit.added' | 'audit.removed', names: readonly string[]) =>
    names.length > 0 ? [t(key, { list: i18n.formatList(names) })] : [];
  const price = (name: string) => {
    const amount = valueIn(details, name);
    return typeof amount === 'number' ? [i18n.formatPrice(amount)] : [];
  };
  const text = (name: string) => [textIn(details, name) ?? []].flat();

  switch (action) {
    case 'coupon.changed': {
      const before = valueIn(valueIn(details, 'before'), 'isActive');
      const after = valueIn(valueIn(details, 'after'), 'isActive');
      return before === after ? [] : [t(after ? 'audit.turnedOn' : 'audit.turnedOff')];
    }
    case 'employee.created':
      return list(
        'audit.added',
        textsIn(details, 'roles').map((name) => roleNameOf(name, t)),
      );
    case 'employee.roles-changed':
      return [
        ...list(
          'audit.added',
          textsIn(details, 'added').map((name) => roleNameOf(name, t)),
        ),
        ...list(
          'audit.removed',
          textsIn(details, 'removed').map((name) => roleNameOf(name, t)),
        ),
      ];
    case 'role.changed': {
      const labels = (name: string) =>
        PERMISSIONS.filter((permission) => textsIn(details, name).includes(permission)).map(
          (permission) => t(`permission.${permission}`),
        );
      return [...list('audit.added', labels('added')), ...list('audit.removed', labels('removed'))];
    }
    case 'order.cash-collected':
      return price('grandTotal');
    case 'payment.refunded':
      return [...price('amount'), ...text('reason')];
    case 'report.exported': {
      const [from, to] = ['from', 'to'].map((name) => textIn(details, name));
      return from && to
        ? [t('audit.period', { from: i18n.formatDate(from), to: i18n.formatDate(to) })]
        : [];
    }
    default:
      return [...text('reason'), ...text('answer')];
  }
}

// The server can record anything, so nothing is taken for granted.
function valueIn(details: unknown, name: string): unknown {
  return typeof details === 'object' && details !== null
    ? (details as Record<string, unknown>)[name]
    : undefined;
}

function textIn(details: unknown, name: string): string | null {
  const value = valueIn(details, name);
  return typeof value === 'string' && value !== '' ? value : null;
}

function textsIn(details: unknown, name: string): readonly string[] {
  const value = valueIn(details, name);
  return Array.isArray(value) ? value.filter((item) => typeof item === 'string') : [];
}
