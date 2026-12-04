import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { UserRole } from '../models';

const readExpectedRoles = (route: ActivatedRouteSnapshot): UserRole[] =>
  (route.data['roles'] as UserRole[] | undefined) ?? [];

export const roleGuard: CanActivateFn = (route) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const expectedRoles = readExpectedRoles(route);

  if (!expectedRoles.length || authService.hasAnyRole(expectedRoles)) {
    return true;
  }

  return router.createUrlTree(['/access-denied']);
};
