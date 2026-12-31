import { Page, test as base, expect } from '@playwright/test';
import { Session, applySession, login, registerCustomer } from './auth';
import { customerPassword, uniqueEmail } from './data';
import { mockExternalProviders } from './mocks';
import { e2eEnv } from '../support/env';

type Fixtures = {
  customerSession: Session;
  adminSession: Session;
  customerPage: Page;
  adminPage: Page;
};

export const test = base.extend<Fixtures>({
  customerSession: async ({ request, baseURL }, use) => {
    const email = uniqueEmail();
    await registerCustomer(request, baseURL!, email, customerPassword);
    await use(await login(request, baseURL!, email, customerPassword));
  },

  adminSession: async ({ request, baseURL }, use) => {
    await use(await login(request, baseURL!, e2eEnv.adminEmail, e2eEnv.adminPassword));
  },

  customerPage: async ({ page, customerSession }, use) => {
    await applySession(page, customerSession);
    await mockExternalProviders(page);
    await use(page);
  },

  adminPage: async ({ page, adminSession }, use) => {
    await applySession(page, adminSession);
    await mockExternalProviders(page);
    await use(page);
  },
});

export { expect };
