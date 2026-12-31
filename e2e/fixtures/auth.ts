import { APIRequestContext, Page } from '@playwright/test';

export interface Session {
  token: string;
  user: Record<string, unknown>;
}

export async function login(
  request: APIRequestContext,
  baseURL: string,
  email: string,
  password: string,
): Promise<Session> {
  const response = await request.post(`${baseURL}/api/v1/auth/login`, {
    data: { email, password, keepSignedIn: true },
  });
  if (!response.ok()) {
    throw new Error(`Login failed for ${email}: ${response.status()} ${await response.text()}`);
  }
  return (await response.json()) as Session;
}

export async function registerCustomer(
  request: APIRequestContext,
  baseURL: string,
  email: string,
  password: string,
  fullName = 'E2E Learner',
): Promise<void> {
  const response = await request.post(`${baseURL}/api/v1/auth/register`, {
    data: { fullName, email, password },
  });
  if (!response.ok()) {
    throw new Error(`Customer registration failed for ${email}: ${response.status()} ${await response.text()}`);
  }
}

export async function applySession(page: Page, session: Session): Promise<void> {
  await page.addInitScript(
    ({ token, user }) => {
      try {
        localStorage.setItem('xmarkets_token', token);
        localStorage.setItem('xmarkets_user', JSON.stringify(user));
      } catch {
        // about:blank and opaque origins cannot access localStorage.
      }
    },
    { token: session.token, user: session.user },
  );
}
