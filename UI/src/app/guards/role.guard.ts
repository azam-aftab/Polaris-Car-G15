import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../services/auth.service';
import { UserRole } from '../models';

const readExpectedRoles = (route: ActivatedRouteSnapshot): UserRole[] =>
  (route.data['roles'] as UserRole[] | undefined) ?? [];

export const roleGuard: CanActivateFn = (route, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const expectedRoles = readExpectedRoles(route);

  if (!expectedRoles.length) {
    return true;
  }

  if (authService.hasAnyRole(expectedRoles)) {
    return true;
  }

  return authService.validateOrRestoreSession().pipe(
    map((result) => {
      if (!result.ok) {
        return router.createUrlTree(['/login'], { queryParams: { redirectTo: state.url } });
      }

      return expectedRoles.some((role) => result.user.roles.includes(role))
        ? true
        : router.createUrlTree(['/access-denied']);
    })
  );
};
