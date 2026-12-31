import fs from 'node:fs';
import path from 'node:path';
import { expect, test } from '../../fixtures/test';
import { applySession, login, registerCustomer, Session } from '../../fixtures/auth';
import { customerPassword, uniqueEmail } from '../../fixtures/data';
import { mockExternalProviders } from '../../fixtures/mocks';
import { e2eEnv } from '../../support/env';

test.describe.configure({ mode: 'serial' });
test.setTimeout(240_000);

test('academy full journey: admin builds and publishes, learner completes and verifies', async ({
  adminPage,
  request,
  browser,
}) => {
  const suffix = `${Date.now()}-${Math.random().toString(36).slice(2, 6)}`;
  const slug = `e2e-academy-${suffix}`;
  const titleEn = `E2E Investing ${suffix}`;
  const titleEs = `Inversión E2E ${suffix}`;
  const lessonOne = `First steps ${suffix}`;
  const lessonTwo = `Practice notes ${suffix}`;
  const quizTitle = `Checkpoint ${suffix}`;

  await adminPage.goto('/academy');
  await adminPage.getByRole('link', { name: 'New course' }).click();
  await expect(adminPage).toHaveURL(/\/academy\/courses\/new/);

  const courseForm = adminPage.locator('form').first();
  await courseForm.getByLabel('Slug').fill(slug);
  await courseForm.getByLabel('Title (EN)').fill(titleEn);
  await courseForm.getByLabel('Title (ES)').fill(titleEs);
  await courseForm.getByLabel('Description (EN)').fill('A practical E2E course about investing.');
  await courseForm.getByLabel('Description (ES)').fill('Un curso práctico sobre inversión.');
  await courseForm.getByLabel('Level').selectOption('intermediate');
  await courseForm.getByLabel('Sort order').fill('1');
  await courseForm.getByRole('button', { name: 'Save course' }).click();

  await expect(adminPage).toHaveURL(/\/academy\/courses\/[0-9a-f-]+$/);
  await expect(adminPage.getByRole('heading', { name: 'Course editor' })).toBeVisible();
  const courseId = adminPage.url().split('/').pop()!;

  const lessonsSection = adminPage.locator('section').filter({ has: adminPage.getByRole('heading', { name: 'Lessons' }) });
  for (const [index, title] of [lessonOne, lessonTwo].entries()) {
    await lessonsSection.getByRole('button', { name: 'Add lesson' }).click();
    const lessonForm = lessonsSection.locator('form').filter({ has: adminPage.getByRole('heading', { name: 'New lesson' }) });
    await lessonForm.getByLabel('Title (EN)').fill(title);
    await lessonForm.getByLabel('Title (ES)').fill(`${title} ES`);
    await lessonForm.getByLabel('Description (EN)').fill('E2E lesson description');
    await lessonForm.getByLabel('Sort order').fill(String(index + 1));
    await lessonForm.getByLabel('Published').check();
    await lessonForm.getByRole('button', { name: 'Save lesson' }).click();
    await expect(lessonsSection.getByText(title, { exact: true })).toBeVisible();
  }

  const firstLessonCard = lessonsSection.locator('article').filter({ hasText: lessonOne });
  await firstLessonCard.getByLabel('Choose video').setInputFiles(path.join(e2eEnv.repoRoot, 'e2e', 'fixtures', 'media', 'tiny.webm'));
  await expect.poll(async () => (await firstLessonCard.textContent()) ?? '').toMatch(/Uploading|Processing|Video attached/);
  await expect(firstLessonCard.getByText('Video attached').first()).toBeVisible({ timeout: 30_000 });
  await expect(lessonsSection.locator('article').filter({ hasText: lessonTwo }).getByText('No video')).toBeVisible();

  await adminPage.getByRole('link', { name: 'Add course quiz' }).click();
  await expect(adminPage).toHaveURL(/\/academy\/quizzes\/new\?courseId=/);
  const quizForm = adminPage.locator('form').first();
  await quizForm.getByLabel('Title (EN)').fill(quizTitle);
  await quizForm.getByLabel('Title (ES)').fill(`${quizTitle} ES`);
  await quizForm.getByLabel('Pass percent').fill('70');
  await quizForm.getByLabel('Published').check();
  await quizForm.getByRole('button', { name: 'Save quiz' }).click();
  await expect(adminPage).toHaveURL(/\/academy\/quizzes\/[0-9a-f-]+$/);
  const quizId = adminPage.url().split('/').pop()!;

  for (const [index, correct] of [0, 0].entries()) {
    await adminPage.getByRole('button', { name: 'Add question' }).click();
    const questionForm = adminPage.locator('form').filter({ has: adminPage.getByRole('heading', { name: 'New question' }) });
    await questionForm.getByLabel('Question (EN)').fill(`Question ${index + 1} ${suffix}`);
    await questionForm.getByLabel('Question (ES)').fill(`Pregunta ${index + 1} ${suffix}`);
    await questionForm.getByPlaceholder('English').nth(0).fill(`Correct ${index + 1}`);
    await questionForm.getByPlaceholder('Spanish').nth(0).fill(`Correcta ${index + 1}`);
    await questionForm.getByPlaceholder('English').nth(1).fill(`Wrong ${index + 1}`);
    await questionForm.getByPlaceholder('Spanish').nth(1).fill(`Incorrecta ${index + 1}`);
    await questionForm.getByLabel('Correct answer').selectOption({ index: correct });
    await questionForm.getByLabel('Explanation (EN)').fill('Because it is the right answer.');
    await questionForm.getByRole('button', { name: 'Save question' }).click();
    await expect(adminPage.getByText(`Question ${index + 1} ${suffix}`)).toBeVisible();
  }

  await adminPage.goto(`/academy/courses/${courseId}`);
  await expect(adminPage.getByRole('heading', { name: 'Course editor' })).toBeVisible();
  await expect(adminPage.getByLabel('Slug')).toHaveValue(slug);
  await adminPage.getByRole('button', { name: 'Publish' }).click();
  await expect(adminPage.getByRole('button', { name: 'Unpublish' })).toBeVisible();

  const email = uniqueEmail('journey');
  await registerCustomer(request, e2eEnv.adminUrl, email, customerPassword, 'Ada Lovelace');

  const browserContext = await browser.newContext({ baseURL: e2eEnv.customerUrl });
  const learner = await browserContext.newPage();
  await mockExternalProviders(learner);
  const learnerSession = await login(request, e2eEnv.adminUrl, email, customerPassword);
  await applySession(learner, learnerSession);

  await learner.goto('/academy');
  await expect(learner.locator('app-academy-page')).toBeVisible();
  const academyNav = learner.getByRole('navigation', { name: 'Academy' });
  await academyNav.getByRole('button', { name: 'All courses' }).click();
  await learner.getByRole('button', { name: 'Intermediate' }).click();
  await learner.getByLabel('Search courses').fill(titleEn);
  const courseCard = learner.getByRole('button', { name: titleEn });
  await expect(courseCard).toBeVisible();
  await courseCard.dispatchEvent('click');

  await expect(learner.getByRole('heading', { name: titleEn })).toBeVisible();
  await learner.getByRole('button', { name: new RegExp(lessonOne) }).click();

  const video = learner.locator('video');
  await expect(video).toBeVisible();
  await expect.poll(() => video.evaluate((element: HTMLVideoElement) => element.readyState)).toBeGreaterThanOrEqual(1);
  await video.evaluate((element: HTMLVideoElement) => element.play());
  await expect.poll(() => video.evaluate((element: HTMLVideoElement) => element.currentTime)).toBeGreaterThan(0);
  await expect.poll(() => video.evaluate((element: HTMLVideoElement) => element.ended), { timeout: 20_000 }).toBeTruthy();

  await learner.getByRole('button', { name: 'Next lesson' }).click();
  await expect(learner.getByText('Video coming soon')).toBeVisible();
  await learner.getByRole('button', { name: 'Mark as complete' }).click();
  await expect(learner.getByText('Completed', { exact: true }).first()).toBeVisible();

  await academyNav.getByRole('button', { name: 'All courses' }).click();
  await learner.getByRole('button', { name: titleEn }).dispatchEvent('click');
  await expect(learner.getByText('2 of 2 lessons')).toBeVisible();
  await expect(learner.getByRole('progressbar', { name: titleEn })).toHaveAttribute('aria-valuenow', '2');

  await learner.getByRole('button', { name: 'Take quiz' }).click();
  for (const answer of ['Correct 1', 'Correct 2']) {
    await learner.getByRole('button', { name: answer }).click();
  }
  await learner.getByRole('button', { name: 'Submit answers' }).click();
  await expect(learner.getByText('Passed', { exact: true })).toBeVisible();

  await academyNav.getByRole('button', { name: 'Home' }).click();
  const pointsCard = learner.locator('.academy__card').filter({ hasText: 'Points' });
  const pointsBefore = Number(await pointsCard.locator('.academy__stat-value').innerText());
  const mission = learner.locator('.academy__mission').filter({ hasText: 'Complete 1 lesson today' });
  await expect(mission).toBeVisible();
  await mission.getByRole('button', { name: /^Claim/ }).click();
  await expect(mission.getByRole('button', { name: 'Claimed' })).toBeDisabled();
  await expect.poll(async () => Number(await pointsCard.locator('.academy__stat-value').innerText())).toBeGreaterThan(pointsBefore);

  const certificateRow = learner.locator('.academy__cert-row').first();
  await expect(certificateRow).toBeVisible();
  const downloadPromise = learner.waitForEvent('download');
  await certificateRow.getByRole('button', { name: 'Download PDF' }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toMatch(/^tradingclub-certificate-.*\.pdf$/);
  const filePath = await download.path();
  expect(filePath).toBeTruthy();
  expect(fs.readFileSync(filePath!).subarray(0, 4).toString()).toBe('%PDF');

  const certificateResponse = await request.get(`${e2eEnv.adminUrl}/api/academy/certificates`, {
    headers: { Authorization: `Bearer ${learnerSession.token}` },
  });
  const certificateCode = ((await certificateResponse.json()) as Array<{ publicCode: string }>)[0].publicCode;

  const publicContext = await browser.newContext();
  const publicPage = await publicContext.newPage();
  await publicPage.goto(`${e2eEnv.customerUrl}/verify/${certificateCode}`);
  await expect(publicPage.getByText(titleEn)).toBeVisible();
  await expect(publicPage.getByText(/\d{4}-\d{2}-\d{2}/)).toBeVisible();
  await expect(publicPage.getByText('AL', { exact: true })).toBeVisible();
  await publicPage.goto(`${e2eEnv.customerUrl}/verify/UNKNOWN-CODE`);
  await expect(publicPage.getByText('Certificate not found')).toBeVisible();

  const otherEmail = uniqueEmail('other');
  await registerCustomer(request, e2eEnv.adminUrl, otherEmail, customerPassword);
  const otherSession: Session = await login(request, e2eEnv.adminUrl, otherEmail, customerPassword);
  const otherPdf = await request.get(`${e2eEnv.adminUrl}/api/academy/certificates/${certificateCode}/pdf`, {
    headers: { Authorization: `Bearer ${otherSession.token}` },
  });
  expect(otherPdf.status()).toBe(404);

  await academyNav.getByRole('button', { name: 'All courses' }).click();
  await learner.getByRole('button', { name: titleEn }).dispatchEvent('click');
  await learner.getByRole('button', { name: 'ES', exact: true }).click();
  await expect(learner.getByRole('heading', { name: titleEs })).toBeVisible();
  await expect(learner.getByText('Lecciones', { exact: true })).toBeVisible();

  await publicContext.close();
  await browserContext.close();
});
