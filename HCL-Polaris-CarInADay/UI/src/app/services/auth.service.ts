import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, map, of, tap } from 'rxjs';
import { apiConfig } from '../api.config';
import { LoginRequest, LoginResponse, SignUpApiRequest } from '../api.models';
import { demoUsers } from '../data/mock-data';
import { SignUpRequest, User, UserRole } from '../models';
import { readApiErrorMessage } from './api-error';

const legacyStorageKey = 'hcl-polaris-car-ui-user';
const sessionStorageKey = 'hcl-polaris-car-ui-auth-session';

interface StoredAuthSession {
  token: string;
}

export type AuthSuccessResult = { ok: true; user: User; token: string };
export type AuthFailureResult = { ok: false; message: string };
export type AuthResult = AuthSuccessResult | AuthFailureResult;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly currentUserSignal = signal<User | null>(null);
  private readonly authTokenSignal = signal<string | null>(null);

  readonly currentUser = this.currentUserSignal.asReadonly();
  readonly accessToken = this.authTokenSignal.asReadonly();
  readonly isAuthenticated = computed(() => this.currentUserSignal() !== null && this.authTokenSignal() !== null);
  readonly demoUsers = demoUsers;
  readonly tokenValidation = computed<AuthResult>(() => {
	const token = this.authTokenSignal();
	const user = this.currentUserSignal();

	if (!token || !user) {
	  return { ok: false, message: 'No active JWT session.' };
	}

	return { ok: true, user, token };
  });

  constructor() {
	this.restoreSession();
  }

  signIn(email: string, password: string): Observable<AuthResult> {
	const request: LoginRequest = {
	  email: email.trim(),
	  password
	};

	return this.http.post<LoginResponse>(`${apiConfig.baseUrl}/auth/login`, request).pipe(
	  map((response) => this.startSession(response)),
	  catchError((error: unknown) =>
		of({ ok: false, message: readApiErrorMessage(error, 'Unable to sign in right now.') } satisfies AuthFailureResult)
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
		of({ ok: false, message: readApiErrorMessage(error, 'Unable to create the account right now.') } satisfies AuthFailureResult)
	  )
	);
  }

  validateCurrentSession(): Observable<AuthResult> {
	const token = this.authTokenSignal();
	if (!token) {
	  return of({ ok: false, message: 'Your session has expired. Please sign in again.' });
	}

	return this.http.get<LoginResponse['user']>(`${apiConfig.baseUrl}/auth/me`).pipe(
	  map((user) => {
		const mappedUser = this.mapApiUser(user);
		this.currentUserSignal.set(mappedUser);
		return { ok: true, user: mappedUser, token } satisfies AuthSuccessResult;
	  }),
	  catchError((error: unknown) => {
		const message = readApiErrorMessage(error, 'Your session has expired. Please sign in again.');
		console.error(`JWT validation failed: ${message}`);
		this.clearSession();
		return of({ ok: false, message } satisfies AuthFailureResult);
	  })
	);
  }

  validateCurrentSessionSync(): AuthResult {
	const token = this.authTokenSignal();
	const user = this.currentUserSignal();

	if (!token || !user) {
	  return { ok: false, message: 'Your session has expired. Please sign in again.' };
	}

	return { ok: true, user, token };
  }

  refreshCurrentUser(): Observable<User | null> {
	const token = this.authTokenSignal();
	if (!token) {
	  return of(null);
	}

	return this.http.get<LoginResponse['user']>(`${apiConfig.baseUrl}/auth/me`).pipe(
	  map((user) => this.mapApiUser(user)),
	  tap((user) => this.currentUserSignal.set(user)),
	  catchError((error: unknown) => {
		console.error('Unable to refresh current user.', error);
		this.clearSession();
		return of(null);
	  })
	);
  }

  signOut(): void {
	this.clearSession();
  }

  hasAnyRole(requiredRoles: UserRole[]): boolean {
	const validation = this.validateCurrentSessionSync();
	return validation.ok && requiredRoles.some((role) => validation.user.roles.includes(role));
  }

  private restoreSession(): void {
	const storedSession = this.readStoredSession();
	if (storedSession) {
	  this.authTokenSignal.set(storedSession.token);
	  this.refreshCurrentUser().subscribe();
	  return;
	}

	this.clearLegacyStoredUser();
  }

  private startSession(response: LoginResponse): AuthSuccessResult {
	const user = this.mapApiUser(response.user);
	this.authTokenSignal.set(response.token);
	this.currentUserSignal.set(user);
	this.persistSession({ token: response.token });
	return { ok: true, user, token: response.token };
  }

  private mapApiUser(user: LoginResponse['user']): User {
	return {
	  id: user.id,
	  name: user.name,
	  email: user.email,
	  roles: user.roles.filter((role): role is UserRole => this.isUserRole(role)),
	  plant: user.plant
	};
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

  private clearSession(): void {
	this.currentUserSignal.set(null);
	this.authTokenSignal.set(null);
	this.clearStoredSession();
	this.clearLegacyStoredUser();
  }

  private clearLegacyStoredUser(): void {
	if (typeof window === 'undefined') {
	  return;
	}

	window.localStorage.removeItem(legacyStorageKey);
  }

  private isUserRole(value: unknown): value is UserRole {
	return value === 'CarInitiator' || value === 'CarOwner' || value === 'QualityEngineer' || value === 'Approver';
  }
}