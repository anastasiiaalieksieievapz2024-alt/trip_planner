import { CanActivateFn } from '@angular/router';

// Protected routes stay closed until authentication is wired up.
export const authGuard: CanActivateFn = () => false;
