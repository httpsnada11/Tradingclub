import { validateTagForm } from '../tags-manager/tags-manager.component';
import {
  MAX_ATTACHMENT_BYTES,
  MAX_ATTACHMENTS_PER_ENTRY,
  MAX_TEXT_LENGTH,
  validateAttachmentFile,
  validateEntryForm,
} from './entries-panel.component';

describe('Journal Phase 4 Validation', () => {
  it('validates tag name, kind, and hex color', () => {
    expect(validateTagForm('Breakout', 'setup', '#10B981')).toEqual({});
    expect(validateTagForm('FOMO', 'tag', '#abc')).toEqual({});
    expect(validateTagForm('Plain', 'tag', '')).toEqual({});

    const bad = validateTagForm('  ', 'emotion', 'red');
    expect(bad['name']).toBeTruthy();
    expect(bad['kind']).toBeTruthy();
    expect(bad['color']).toBeTruthy();
  });

  it('validates entry title, review period, rating, and 5000-char summary', () => {
    expect(validateEntryForm({
      entryKind: 'trade',
      title: 'Clean breakout',
      reviewPeriod: 'daily',
      periodStartLocal: '',
      periodEndLocal: '',
      rating: '5',
      summary: 'a'.repeat(MAX_TEXT_LENGTH),
    })).toEqual({});

    const bad = validateEntryForm({
      entryKind: 'review',
      title: '',
      reviewPeriod: 'daily',
      periodStartLocal: '2026-12-28T10:00',
      periodEndLocal: '2026-12-28T09:00',
      rating: '6',
      summary: 'a'.repeat(MAX_TEXT_LENGTH + 1),
    });
    expect(bad['title']).toBeTruthy();
    expect(bad['period']).toBeTruthy();
    expect(bad['rating']).toBeTruthy();
    expect(bad['summary']).toBeTruthy();
  });

  it('validates attachment MIME type, empty, 2 MiB limit, and max 10 cap', () => {
    const validPng = new File([new Uint8Array(10)], 'chart.png', { type: 'image/png' });
    expect(validateAttachmentFile(validPng, 0)).toBeNull();
    expect(validateAttachmentFile(validPng, MAX_ATTACHMENTS_PER_ENTRY)).toContain('10');

    const badType = new File([new Uint8Array(10)], 'run.js', { type: 'application/javascript' });
    expect(validateAttachmentFile(badType, 0)).toContain('PNG');

    const empty = new File([], 'empty.png', { type: 'image/png' });
    expect(validateAttachmentFile(empty, 0)).toContain('empty');

    const tooBig = new File([new Uint8Array(MAX_ATTACHMENT_BYTES + 1)], 'big.png', { type: 'image/png' });
    expect(validateAttachmentFile(tooBig, 0)).toContain('2 MiB');
  });
});
