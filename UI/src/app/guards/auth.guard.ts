import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = (_, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const validation = authService.validateCurrentSession();

  if (validation.ok) {
    return validation.user.roles.length > 0 ? true : router.createUrlTree(['/access-denied']);
  }

  return authService.validateOrRestoreSession().pipe(
    map((result) => {
      if (!result.ok) {
        return router.createUrlTree(['/login'], { queryParams: { redirectTo: state.url } });
      }

      return result.user.roles.length > 0 ? true : router.createUrlTree(['/access-denied']);
    })
  );
};

