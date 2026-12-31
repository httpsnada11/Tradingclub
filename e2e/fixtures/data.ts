export const customerPassword = 'E2ePassword123!';

export function uniqueEmail(prefix = 'e2e'): string {
  const suffix = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
  return `${prefix}+${suffix}@example.test`;
}

export function uniqueSlug(prefix = 'e2e-course'): string {
  const suffix = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
  return `${prefix}-${suffix}`;
}
