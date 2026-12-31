import { inject } from '@angular/core';
import { CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { Permission } from '../models/auth.models';
import { safeReturnUrl } from '../return-url';
import { SessionService } from '../services/session.service';

/**
 * Guards only decide what to show; the API protects the data. Routes with signedInGuard also need
 * runGuardsAndResolvers: 'always', so that the page closes when the session ends.
 */
export const signedInGuard: CanActivateFn = async (_route, state) => {
  const session = inject(SessionService);
  const router = inject(Router);
  await session.restore();

  return (
    session.user() !== null ||
    router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } })
  );
};

/** For pages that make no sense after signing in. */
export const guestGuard: CanActivateFn = async (route) => {
  const session = inject(SessionService);
  const router = inject(Router);
  await session.restore();

  return (
    session.user() === null ||
    router.parseUrl(safeReturnUrl(route.queryParamMap.get('returnUrl')) ?? '/')
  );
};

/** Allows users with at least one of the permissions. Use it below a route with signedInGuard. */
export const permissionGuard =
  (...permissions: readonly Permission[]): CanActivateFn =>
  () => {
    const router = inject(Router);
    return (
      inject(SessionService).can(...permissions) ||
      // Keeps the address, so reloading works after the permission is granted.
      new RedirectCommand(router.parseUrl('/forbidden'), { skipLocationChange: true })
    );
  };
