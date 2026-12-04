import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, map, of } from 'rxjs';
import { apiConfig } from '../api.config';
import { ApiUser, LoginRequest, LoginResponse, SignUpApiRequest } from '../api.models';
import { SignUpRequest, User, UserRole } from '../models';
import { readApiErrorMessage } from './api-error';

const sessionStorageKey = 'hcl-polaris-car-ui-auth-session';

interface StoredAuthSession {
  token: string;
}

type AuthSuccessResult = { ok: true; user: User; token: string };
type AuthFailureResult = { ok: false; message: string };
export type AuthResult = AuthSuccessResult | AuthFailureResult;

const seededDemoUsers: User[] = [
  {
    id: 'seed-ava',
    name: 'Ava Patel',
    email: 'ava@example.com',
    password: 'Password1!',
    roles: ['CarInitiator'],
    plant: 'Plant 1'
  },
  {
    id: 'seed-owen',
    name: 'Owen Reed',
    email: 'owen@example.com',
    password: 'Password1!',
    roles: ['CarOwner'],
    plant: 'Plant 1'
  },
  {
    id: 'seed-quinn',
    name: 'Quinn Brooks',
    email: 'quinn@example.com',
    password: 'Password1!',
    roles: ['QualityEngineer'],
    plant: 'Plant 2'
  },
  {
    id: 'seed-aria',
    name: 'Aria Gomez',
    email: 'aria@example.com',
    password: 'Password1!',
    roles: ['Approver'],
    plant: 'Plant 2'
  },
  {
    id: 'seed-riley',
    name: 'Riley Chen',
    email: 'riley@example.com',
    password: 'Password1!',
    roles: [],
    plant: 'Plant 3'
  }
];

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly currentUserSignal = signal<User | null>(null);
  private readonly authTokenSignal = signal<string | null>(null);
  private readonly tokenValidationSignal = signal<AuthResult>({ ok: false, message: 'No active JWT session.' });

  readonly currentUser = this.currentUserSignal.asReadonly();
  readonly accessToken = this.authTokenSignal.asReadonly();
  readonly tokenValidation = this.tokenValidationSignal.asReadonly();
  readonly demoUsers = seededDemoUsers;
  readonly isAuthenticated = computed(() => {
    const validation = this.tokenValidationSignal();
    return validation.ok && this.currentUserSignal() !== null && this.authTokenSignal() !== null;
  });

  constructor() {
    const storedSession = this.readStoredSession();
    if (!storedSession) {
      return;
    }

    this.authTokenSignal.set(storedSession.token);
    this.tokenValidationSignal.set({ ok: false, message: 'Restoring your session.' });
    this.validateOrRestoreSession().subscribe();
  }

  signIn(email: string, password: string): Observable<AuthResult> {
    const request: LoginRequest = {
      email: email.trim(),
      password
    };

    return this.http.post<LoginResponse>(`${apiConfig.baseUrl}/auth/login`, request).pipe(
      map((response) => this.startSession(response)),
      catchError((error: unknown) =>
        of<AuthResult>({ ok: false, message: readApiErrorMessage(error, 'Enter a valid email and password.') })
      )
    );
  }

  signUp(input: SignUpRequest): Observable<AuthResult> {
    const request: SignUpApiRequest = {
      name: input.name.trim(),
      email: input.email.trim(),
      password: input.password,
      role: input.role,
      plant: input.plant.trim()
    };

    return this.http.post<LoginResponse>(`${apiConfig.baseUrl}/auth/signup`, request).pipe(
      map((response) => this.startSession(response)),
      catchError((error: unknown) =>
        of<AuthResult>({ ok: false, message: readApiErrorMessage(error, 'Unable to create your account.') })
      )
    );
  }

  validateCurrentSession(): AuthResult {
    const token = this.authTokenSignal();
    const user = this.currentUserSignal();

    if (token && user) {
      const result: AuthSuccessResult = { ok: true, user, token };
      this.tokenValidationSignal.set(result);
      return result;
    }

    return {
      ok: false,
      message: token
        ? 'Your session is being restored. Please wait a moment.'
        : 'Your session has expired. Please sign in again.'
    };
  }

  validateOrRestoreSession(): Observable<AuthResult> {
    const validation = this.validateCurrentSession();
    if (validation.ok || !this.authTokenSignal()) {
      return of(validation);
    }

    return this.http.get<ApiUser>(`${apiConfig.baseUrl}/auth/me`).pipe(
      map((apiUser) => {
        const token = this.authTokenSignal();
        if (!token) {
          const missingTokenResult: AuthFailureResult = {
            ok: false,
            message: 'Your session has expired. Please sign in again.'
          };
          this.tokenValidationSignal.set(missingTokenResult);
          return missingTokenResult;
        }

        const user = this.mapApiUser(apiUser);
        const result: AuthSuccessResult = { ok: true, user, token };
        this.currentUserSignal.set(user);
        this.tokenValidationSignal.set(result);
        this.persistSession({ token });
        return result;
      }),
      catchError((error: unknown) => {
        console.error('Session restore failed.', error);
        const result: AuthFailureResult = {
          ok: false,
          message: readApiErrorMessage(error, 'Your session has expired. Please sign in again.')
        };
        this.clearSession();
        this.tokenValidationSignal.set(result);
        return of<AuthResult>(result);
      })
    );
  }

  signOut(): void {
    this.clearSession();
  }

  hasAnyRole(requiredRoles: UserRole[]): boolean {
    const user = this.currentUserSignal();
    return !!user && requiredRoles.some((role) => user.roles.includes(role));
  }

  private startSession(response: LoginResponse): AuthSuccessResult {
    const user = this.mapApiUser(response.user);
    const result: AuthSuccessResult = {
      ok: true,
      user,
      token: response.token
    };

    this.currentUserSignal.set(user);
    this.authTokenSignal.set(response.token);
    this.tokenValidationSignal.set(result);
    this.persistSession({ token: response.token });
    return result;
  }

  private clearSession(): void {
    this.currentUserSignal.set(null);
    this.authTokenSignal.set(null);
    this.tokenValidationSignal.set({ ok: false, message: 'No active JWT session.' });
    this.clearStoredSession();
  }

  private persistSession(session: StoredAuthSession): void {
    if (typeof window === 'undefined') {
      return;
    }

    window.localStorage.setItem(sessionStorageKey, JSON.stringify(session));
  }

  private clearStoredSession(): void {
    if (typeof window === 'undefined') {
      return;
    }

    window.localStorage.removeItem(sessionStorageKey);
  }

  private readStoredSession(): StoredAuthSession | null {
    if (typeof window === 'undefined') {
      return null;
    }

    const rawSession = window.localStorage.getItem(sessionStorageKey);
    if (!rawSession) {
      return null;
    }

    try {
      const parsedSession = JSON.parse(rawSession) as StoredAuthSession;
      if (typeof parsedSession.token !== 'string' || !parsedSession.token.trim()) {
        console.error('Stored auth session is missing a token.');
        this.clearStoredSession();
        return null;
      }

      return parsedSession;
    } catch (error) {
      console.error('Stored auth session could not be parsed.', error);
      this.clearStoredSession();
      return null;
    }
  }

  private mapApiUser(apiUser: ApiUser): User {
    return {
      id: apiUser.id,
      name: apiUser.name,
      email: apiUser.email,
      plant: apiUser.plant,
      roles: apiUser.roles.filter((role): role is UserRole => this.isUserRole(role))
    };
  }

  private isUserRole(value: unknown): value is UserRole {
    return value === 'CarInitiator' || value === 'CarOwner' || value === 'QualityEngineer' || value === 'Approver';
  }
}
