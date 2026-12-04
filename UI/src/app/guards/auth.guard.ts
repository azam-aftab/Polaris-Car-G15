import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = (_, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const validation = authService.validateCurrentSession();

  if (!validation.ok) {
    return router.createUrlTree(['/login'], { queryParams: { redirectTo: state.url } });
  }

  if (validation.user.roles.length > 0) {
    return true;
  }

  return router.createUrlTree(['/access-denied']);
};
