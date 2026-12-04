import { Injectable, computed, signal } from '@angular/core';
import { demoUsers } from '../data/mock-data';
import { SignUpRequest, User, UserRole } from '../models';

const legacyStorageKey = 'hcl-polaris-car-ui-user';
const sessionStorageKey = 'hcl-polaris-car-ui-auth-session';
const registeredUsersStorageKey = 'hcl-polaris-car-ui-users';
const tokenIssuer = 'hcl-polaris-car-ui';
const tokenSecret = 'hcl-polaris-car-ui-demo-signature';
const tokenLifetimeInSeconds = 8 * 60 * 60;

interface StoredAuthSession {
  token: string;
}

interface AuthTokenHeader {
  alg: 'HS256';
  typ: 'JWT';
}

interface AuthTokenPayload {
  iss: string;
  sub: string;
  email: string;
  name: string;
  roles: UserRole[];
  plant: string;
  iat: number;
  exp: number;
}

type AuthSuccessResult = { ok: true; user: User; token: string };
type AuthFailureResult = { ok: false; message: string };
type AuthResult = AuthSuccessResult | AuthFailureResult;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly registeredUsersSignal = signal<User[]>(this.readRegisteredUsers());
  private readonly currentUserSignal = signal<User | null>(null);
  private readonly authTokenSignal = signal<string | null>(null);

  readonly currentUser = this.currentUserSignal.asReadonly();
  readonly accessToken = this.authTokenSignal.asReadonly();
  readonly isAuthenticated = computed(() => this.currentUserSignal() !== null && this.authTokenSignal() !== null);
  readonly demoUsers = demoUsers;
  readonly users = computed(() => [...demoUsers, ...this.registeredUsersSignal()]);
  readonly tokenValidation = computed<AuthResult>(() => {
    const token = this.authTokenSignal();
    return token ? this.validateToken(token) : { ok: false, message: 'No active JWT session.' };
  });

  constructor() {
    this.restoreSession();
  }

  signIn(email: string, password: string): AuthResult {
    const normalizedEmail = email.trim().toLowerCase();
    const user = this.users().find((entry) => entry.email.toLowerCase() === normalizedEmail);

    if (!user || user.password !== password) {
      return { ok: false, message: 'Enter a valid email and password.' };
    }

    return this.startSession(user);
  }

  signUp(input: SignUpRequest): AuthResult {
    const trimmedName = input.name.trim();
    const normalizedEmail = input.email.trim().toLowerCase();
    const trimmedPlant = input.plant.trim();

    if (!trimmedName) {
      return { ok: false, message: 'Full name is required.' };
    }

    if (!normalizedEmail) {
      return { ok: false, message: 'Email address is required.' };
    }

    if (!trimmedPlant) {
      return { ok: false, message: 'Plant is required.' };
    }

    if (!this.isUserRole(input.role)) {
      return { ok: false, message: 'Select a valid CAR role.' };
    }

    if (this.users().some((user) => user.email.toLowerCase() === normalizedEmail)) {
      return { ok: false, message: 'An account with this email already exists.' };
    }

    if (input.password.length < 8) {
      return { ok: false, message: 'Password must be at least 8 characters long.' };
    }

    const user: User = {
      id: this.createUserId(),
      name: trimmedName,
      email: normalizedEmail,
      password: input.password,
      roles: [input.role],
      plant: trimmedPlant
    };

    this.registeredUsersSignal.update((users) => [user, ...users]);
    this.persistRegisteredUsers();
    return this.startSession(user);
  }

  validateCurrentSession(): AuthResult {
    const token = this.authTokenSignal();
    if (!token) {
      return { ok: false, message: 'Your session has expired. Please sign in again.' };
    }

    const validation = this.validateToken(token);
    if (!validation.ok) {
      console.error(`JWT validation failed: ${validation.message}`);
      this.clearSession();
      return validation;
    }

    this.currentUserSignal.set(validation.user);
    return validation;
  }

  validateToken(token: string): AuthResult {
    const parts = token.split('.');
    if (parts.length !== 3) {
      return { ok: false, message: 'Session token format is invalid.' };
    }

    const [encodedHeader, encodedPayload, signature] = parts;
    const headerResult = this.decodeHeader(encodedHeader);
    if (!headerResult.ok) {
      return headerResult;
    }

    if (headerResult.header.alg !== 'HS256' || headerResult.header.typ !== 'JWT') {
      return { ok: false, message: 'Session token header is invalid.' };
    }

    const payloadResult = this.decodePayload(encodedPayload);
    if (!payloadResult.ok) {
      return payloadResult;
    }

    const payload = payloadResult.payload;
    if (payload.iss !== tokenIssuer) {
      return { ok: false, message: 'Session token issuer is invalid.' };
    }

    if (payload.exp <= this.getCurrentTimestampInSeconds()) {
      return { ok: false, message: 'Session token has expired.' };
    }

    if (signature !== this.createSignature(encodedHeader, encodedPayload)) {
      return { ok: false, message: 'Session token signature is invalid.' };
    }

    const user = this.users().find((entry) => entry.id === payload.sub);
    if (!user) {
      return { ok: false, message: 'The user for this session token no longer exists.' };
    }

    if (user.email.toLowerCase() !== payload.email.toLowerCase()) {
      return { ok: false, message: 'Session token identity does not match the stored account.' };
    }

    return { ok: true, user, token };
  }

  signOut(): void {
    this.clearSession();
  }

  hasAnyRole(requiredRoles: UserRole[]): boolean {
    const validation = this.validateCurrentSession();
    return validation.ok && requiredRoles.some((role) => validation.user.roles.includes(role));
  }

  private startSession(user: User): AuthSuccessResult {
    const token = this.createToken(user);
    this.authTokenSignal.set(token);
    this.currentUserSignal.set(user);
    this.persistSession({ token });
    return { ok: true, user, token };
  }

  private restoreSession(): void {
    const storedSession = this.readStoredSession();
    if (storedSession) {
      this.authTokenSignal.set(storedSession.token);
      this.validateCurrentSession();
      return;
    }

    const legacyUser = this.readLegacyStoredUser();
    if (legacyUser) {
      this.startSession(legacyUser);
      this.clearLegacyStoredUser();
    }
  }

  private clearSession(): void {
    this.currentUserSignal.set(null);
    this.authTokenSignal.set(null);
    this.clearStoredSession();
    this.clearLegacyStoredUser();
  }

  private createToken(user: User): string {
    const issuedAt = this.getCurrentTimestampInSeconds();
    const header: AuthTokenHeader = { alg: 'HS256', typ: 'JWT' };
    const payload: AuthTokenPayload = {
      iss: tokenIssuer,
      sub: user.id,
      email: user.email,
      name: user.name,
      roles: user.roles,
      plant: user.plant,
      iat: issuedAt,
      exp: issuedAt + tokenLifetimeInSeconds
    };

    const encodedHeader = this.encodeBase64Url(JSON.stringify(header));
    const encodedPayload = this.encodeBase64Url(JSON.stringify(payload));
    const signature = this.createSignature(encodedHeader, encodedPayload);
    return `${encodedHeader}.${encodedPayload}.${signature}`;
  }

  private createSignature(encodedHeader: string, encodedPayload: string): string {
    const signatureSeed = `${encodedHeader}.${encodedPayload}.${tokenSecret}`;
    let hash = 0;

    for (let index = 0; index < signatureSeed.length; index += 1) {
      hash = (hash * 31 + signatureSeed.charCodeAt(index)) >>> 0;
    }

    return this.encodeBase64Url(String(hash));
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

  private persistRegisteredUsers(): void {
    if (typeof window === 'undefined') {
      return;
    }

    window.localStorage.setItem(registeredUsersStorageKey, JSON.stringify(this.registeredUsersSignal()));
  }

  private readRegisteredUsers(): User[] {
    if (typeof window === 'undefined') {
      return [];
    }

    const rawUsers = window.localStorage.getItem(registeredUsersStorageKey);
    if (!rawUsers) {
      return [];
    }

    try {
      const parsedUsers = JSON.parse(rawUsers) as unknown;
      if (!Array.isArray(parsedUsers) || !parsedUsers.every((entry) => this.isUser(entry))) {
        console.error('Stored registered users are malformed.');
        window.localStorage.removeItem(registeredUsersStorageKey);
        return [];
      }

      return parsedUsers;
    } catch (error) {
      console.error('Stored registered users could not be parsed.', error);
      window.localStorage.removeItem(registeredUsersStorageKey);
      return [];
    }
  }

  private readLegacyStoredUser(): User | null {
    if (typeof window === 'undefined') {
      return null;
    }

    const rawUser = window.localStorage.getItem(legacyStorageKey);
    if (!rawUser) {
      return null;
    }

    try {
      const parsedUser = JSON.parse(rawUser) as unknown;
      if (!this.isUser(parsedUser)) {
        console.error('Legacy stored user is malformed.');
        this.clearLegacyStoredUser();
        return null;
      }

      return this.users().find((user) => user.id === parsedUser.id) ?? null;
    } catch (error) {
      console.error('Legacy stored user could not be parsed.', error);
      this.clearLegacyStoredUser();
      return null;
    }
  }

  private clearLegacyStoredUser(): void {
    if (typeof window === 'undefined') {
      return;
    }

    window.localStorage.removeItem(legacyStorageKey);
  }

  private decodeHeader(encodedHeader: string): { ok: true; header: AuthTokenHeader } | AuthFailureResult {
    const decodedHeader = this.decodeBase64Url(encodedHeader);
    if (!decodedHeader.ok) {
      return { ok: false, message: 'Session token header could not be decoded.' };
    }

    try {
      const parsedHeader = JSON.parse(decodedHeader.value) as AuthTokenHeader;
      if (parsedHeader.alg !== 'HS256' || parsedHeader.typ !== 'JWT') {
        return { ok: false, message: 'Session token header is invalid.' };
      }

      return { ok: true, header: parsedHeader };
    } catch (error) {
      console.error('Session token header JSON is invalid.', error);
      return { ok: false, message: 'Session token header is invalid.' };
    }
  }

  private decodePayload(encodedPayload: string): { ok: true; payload: AuthTokenPayload } | AuthFailureResult {
    const decodedPayload = this.decodeBase64Url(encodedPayload);
    if (!decodedPayload.ok) {
      return { ok: false, message: 'Session token payload could not be decoded.' };
    }

    try {
      const parsedPayload = JSON.parse(decodedPayload.value) as AuthTokenPayload;
      if (!this.isAuthTokenPayload(parsedPayload)) {
        return { ok: false, message: 'Session token payload is invalid.' };
      }

      return { ok: true, payload: parsedPayload };
    } catch (error) {
      console.error('Session token payload JSON is invalid.', error);
      return { ok: false, message: 'Session token payload is invalid.' };
    }
  }

  private encodeBase64Url(value: string): string {
    const bytes = new TextEncoder().encode(value);
    let binary = '';

    bytes.forEach((byte) => {
      binary += String.fromCharCode(byte);
    });

    return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/g, '');
  }

  private decodeBase64Url(value: string): { ok: true; value: string } | AuthFailureResult {
    if (!value.trim()) {
      return { ok: false, message: 'Session token content is empty.' };
    }

    const normalizedValue = value.replace(/-/g, '+').replace(/_/g, '/');
    const paddingLength = (4 - (normalizedValue.length % 4)) % 4;
    const paddedValue = normalizedValue + '='.repeat(paddingLength);

    try {
      const binary = atob(paddedValue);
      const bytes = Uint8Array.from(binary, (character) => character.charCodeAt(0));
      return { ok: true, value: new TextDecoder().decode(bytes) };
    } catch (error) {
      console.error('Base64Url decoding failed.', error);
      return { ok: false, message: 'Session token content is invalid.' };
    }
  }

  private isAuthTokenPayload(value: AuthTokenPayload): boolean {
    return (
      typeof value.iss === 'string' &&
      typeof value.sub === 'string' &&
      typeof value.email === 'string' &&
      typeof value.name === 'string' &&
      Array.isArray(value.roles) &&
      value.roles.every((role) => this.isUserRole(role)) &&
      typeof value.plant === 'string' &&
      typeof value.iat === 'number' &&
      typeof value.exp === 'number'
    );
  }

  private isUser(value: unknown): value is User {
    if (!value || typeof value !== 'object') {
      return false;
    }

    const candidate = value as User;
    return (
      typeof candidate.id === 'string' &&
      typeof candidate.name === 'string' &&
      typeof candidate.email === 'string' &&
      typeof candidate.password === 'string' &&
      Array.isArray(candidate.roles) &&
      candidate.roles.every((role) => this.isUserRole(role)) &&
      typeof candidate.plant === 'string'
    );
  }

  private isUserRole(value: unknown): value is UserRole {
    return value === 'CarInitiator' || value === 'CarOwner' || value === 'QualityEngineer' || value === 'Approver';
  }

  private createUserId(): string {
    if (typeof globalThis.crypto !== 'undefined' && typeof globalThis.crypto.randomUUID === 'function') {
      return `u-${globalThis.crypto.randomUUID()}`;
    }

    return `u-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`;
  }

  private getCurrentTimestampInSeconds(): number {
    return Math.floor(Date.now() / 1000);
  }
}
