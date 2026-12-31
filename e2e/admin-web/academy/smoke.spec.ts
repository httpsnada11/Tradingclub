import { expect, test } from '../../fixtures/test';

test('academy courses module smoke', async ({ adminPage }) => {
  await adminPage.goto('/academy');
  await expect(adminPage).toHaveURL(/\/academy$/);
  await expect(adminPage.locator('app-admin-academy-courses')).toBeVisible();
});

test('academy course editor smoke', async ({ adminPage }) => {
  await adminPage.goto('/academy/courses/new');
  await expect(adminPage).toHaveURL(/\/academy\/courses\/new/);
  await expect(adminPage.locator('app-admin-academy-course-editor')).toBeVisible();
});

test('academy quiz editor smoke', async ({ adminPage }) => {
  await adminPage.goto('/academy/quizzes/new');
  await expect(adminPage).toHaveURL(/\/academy\/quizzes\/new/);
  await expect(adminPage.locator('app-admin-academy-quiz-editor')).toBeVisible();
});
