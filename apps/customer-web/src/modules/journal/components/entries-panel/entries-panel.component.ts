import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { JournalFacade } from '../../journal.facade';
import {
  EntryKind,
  JournalAttachmentDto,
  JournalEntryDto,
  JournalNoteDto,
  ReviewPeriod,
  UpsertJournalEntryRequest,
} from '../../types/journal.types';

export const MAX_TEXT_LENGTH = 5000;
export const MAX_ATTACHMENT_BYTES = 2 * 1024 * 1024;
export const MAX_ATTACHMENTS_PER_ENTRY = 10;
export const ALLOWED_ATTACHMENT_TYPES = ['image/png', 'image/jpeg', 'image/webp', 'application/pdf'];

export interface EntryFormModel {
  entryKind: EntryKind;
  title: string;
  reviewPeriod: ReviewPeriod;
  periodStartLocal: string;
  periodEndLocal: string;
  rating: string;
  summary: string;
}

export function validateEntryForm(form: EntryFormModel): Record<string, string> {
  const errors: Record<string, string> = {};
  const title = form.title.trim();
  if (!title || title.length > 200) {
    errors['title'] = 'Title is required (max 200 characters).';
  }
  if (form.entryKind === 'review') {
    if (!form.periodStartLocal || !form.periodEndLocal) {
      errors['period'] = 'Start and end dates are required for review entries.';
    } else if (Date.parse(form.periodEndLocal) <= Date.parse(form.periodStartLocal)) {
      errors['period'] = 'Period end must be after period start.';
    }
  }
  if (form.rating !== '') {
    const r = Number(form.rating);
    if (Number.isNaN(r) || r < 1 || r > 5) {
      errors['rating'] = 'Rating must be between 1 and 5.';
    }
  }
  if (form.summary.trim().length > MAX_TEXT_LENGTH) {
    errors['summary'] = `Summary must be at most ${MAX_TEXT_LENGTH} characters.`;
  }
  return errors;
}

export function validateAttachmentFile(file: File, existingCount: number): string | null {
  if (existingCount >= MAX_ATTACHMENTS_PER_ENTRY) {
    return `Maximum ${MAX_ATTACHMENTS_PER_ENTRY} attachments per entry.`;
  }
  if (!ALLOWED_ATTACHMENT_TYPES.includes(file.type)) {
    return 'Only PNG, JPEG, WebP and PDF files are allowed.';
  }
  if (file.size === 0) {
    return 'File cannot be empty.';
  }
  if (file.size > MAX_ATTACHMENT_BYTES) {
    return 'File size must not exceed 2 MiB.';
  }
  return null;
}

@Component({
  selector: 'app-entries-panel',
  standalone: true,
  imports: [FormsModule, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="entries-section">
      <div class="toolbar">
        <div class="filter-group">
          <button type="button" class="chip" [class.active]="filterKind() === ''" (click)="setFilter('')">All</button>
          <button type="button" class="chip" [class.active]="filterKind() === 'trade'" (click)="setFilter('trade')">Trade</button>
          <button type="button" class="chip" [class.active]="filterKind() === 'review'" (click)="setFilter('review')">Review</button>
        </div>
        <button type="button" class="btn-primary" (click)="openCreate()">
          {{ i18n.t('journal.entries.new') }}
        </button>
      </div>

      @if (formOpen()) {
        <form class="entry-form" (ngSubmit)="submitEntry()" novalidate>
          <h3>{{ editingId() ? i18n.t('journal.entries.edit') : i18n.t('journal.entries.create') }}</h3>
          <div class="form-grid">
            <label class="field">
              <span>Kind</span>
              <select name="entryKind" [ngModel]="form().entryKind" (ngModelChange)="patchForm('entryKind', $event)">
                <option value="trade">Trade</option>
                <option value="review">Review</option>
              </select>
            </label>
            <label class="field">
              <span>Title *</span>
              <input type="text" name="title" maxlength="200" [ngModel]="form().title" (ngModelChange)="patchForm('title', $event)" />
              @if (entryErrors()['title']; as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            </label>
            <label class="field">
              <span>Rating (1-5)</span>
              <input type="number" name="rating" min="1" max="5" [ngModel]="form().rating" (ngModelChange)="patchForm('rating', $event)" />
              @if (entryErrors()['rating']; as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            </label>
            @if (form().entryKind === 'review') {
              <label class="field">
                <span>Review period</span>
                <select name="reviewPeriod" [ngModel]="form().reviewPeriod" (ngModelChange)="patchForm('reviewPeriod', $event)">
                  <option value="daily">Daily</option>
                  <option value="weekly">Weekly</option>
                  <option value="monthly">Monthly</option>
                </select>
              </label>
              <label class="field">
                <span>Period start</span>
                <input type="datetime-local" name="periodStart" [ngModel]="form().periodStartLocal" (ngModelChange)="patchForm('periodStartLocal', $event)" />
              </label>
              <label class="field">
                <span>Period end</span>
                <input type="datetime-local" name="periodEnd" [ngModel]="form().periodEndLocal" (ngModelChange)="patchForm('periodEndLocal', $event)" />
              </label>
              @if (entryErrors()['period']; as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            }
          </div>
          <label class="field">
            <span>Summary ({{ form().summary.length }} / {{ maxText }})</span>
            <textarea name="summary" rows="3" [ngModel]="form().summary" (ngModelChange)="patchForm('summary', $event)"></textarea>
            @if (entryErrors()['summary']; as err) {
              <span class="err" role="alert">{{ err }}</span>
            }
          </label>
          <div class="actions">
            <button type="submit" class="btn-primary" [disabled]="saving()">{{ i18n.t('journal.trades.save') }}</button>
            <button type="button" class="btn-secondary" (click)="formOpen.set(false)">{{ i18n.t('journal.trades.cancel') }}</button>
          </div>
        </form>
      }

      @if (facade.entries().length === 0) {
        <app-state-message
          [title]="i18n.t('journal.entries.emptyTitle')"
          [message]="i18n.t('journal.entries.emptyMessage')"
        />
      } @else {
        <div class="entry-list">
          @for (entry of facade.entries(); track entry.id) {
            <article class="entry-card" [class.selected]="facade.selectedEntry()?.id === entry.id">
              <div class="entry-meta">
                <span class="kind-badge">{{ entry.entryKind }}</span>
                <strong>{{ entry.title }}</strong>
                @if (entry.rating) {
                  <span class="rating">{{ entry.rating }}/5</span>
                }
              </div>
              <div class="actions">
                <button type="button" class="btn-link" (click)="openDetail(entry)">Details</button>
                <button type="button" class="btn-link" (click)="openEdit(entry)">Edit</button>
                <button type="button" class="btn-link danger" (click)="deleteEntry(entry.id)">Delete</button>
              </div>
            </article>
          }
        </div>
      }

      @if (facade.selectedEntry(); as entry) {
        <section class="detail-panel" aria-label="Entry details">
          <div class="detail-header">
            <h3>{{ entry.title }} ({{ entry.entryKind }})</h3>
            <button type="button" class="btn-secondary" (click)="facade.selectedEntry.set(null)">Close</button>
          </div>

          <div class="detail-block">
            <h4>Linked trades ({{ entry.entryKind === 'trade' ? 'max 1' : '0..N' }})</h4>
            <div class="chip-select">
              @for (trade of facade.trades(); track trade.id) {
                <label class="trade-check">
                  <input
                    [type]="entry.entryKind === 'trade' ? 'radio' : 'checkbox'"
                    name="linkedTrades"
                    [checked]="selectedTradeIds().includes(trade.id)"
                    (change)="toggleTradeSelection(entry.entryKind, trade.id)"
                  />
                  <span>{{ trade.symbol }} ({{ trade.direction }})</span>
                </label>
              }
            </div>
            <button type="button" class="btn-secondary" (click)="saveLinks(entry.id)">Save links</button>
          </div>

          <div class="detail-block">
            <h4>Notes ({{ facade.entryNotes().length }})</h4>
            <form class="inline-form" (ngSubmit)="addNote(entry.id)" novalidate>
              <textarea name="noteBody" rows="2" placeholder="Write a note (max 5,000 chars)..." [ngModel]="noteDraft()" (ngModelChange)="noteDraft.set($event)"></textarea>
              <button type="submit" class="btn-primary">Add note</button>
            </form>
            @if (noteError(); as err) {
              <span class="err" role="alert">{{ err }}</span>
            }
            @for (note of facade.entryNotes(); track note.id) {
              <div class="note-row">
                @if (editingNoteId() === note.id) {
                  <textarea rows="2" [ngModel]="editingNoteBody()" (ngModelChange)="editingNoteBody.set($event)"></textarea>
                  <button type="button" class="btn-link" (click)="saveNoteEdit(entry.id, note.id)">Save</button>
                  <button type="button" class="btn-link" (click)="editingNoteId.set(null)">Cancel</button>
                } @else {
                  <p class="note-body">{{ note.body }}</p>
                  <button type="button" class="btn-link" (click)="startNoteEdit(note)">Edit</button>
                  <button type="button" class="btn-link danger" (click)="facade.deleteNote(entry.id, note.id)">Delete</button>
                }
              </div>
            }
          </div>

          <div class="detail-block">
            <h4>Tags</h4>
            <div class="chip-select">
              @for (tag of facade.tags(); track tag.id) {
                <button
                  type="button"
                  class="chip"
                  [class.active]="isTagAssigned(tag.id)"
                  (click)="toggleTag(entry.id, tag.id)"
                >
                  {{ tag.name }}
                </button>
              }
            </div>
          </div>

          <div class="detail-block">
            <h4>Attachments ({{ facade.entryAttachments().length }} / {{ maxAttachments }})</h4>
            <input type="file" accept=".png,.jpg,.jpeg,.webp,.pdf" (change)="onFileSelected(entry.id, $event)" />
            @if (attachmentError(); as err) {
              <span class="err" role="alert">{{ err }}</span>
            }
            @for (att of facade.entryAttachments(); track att.id) {
              <div class="att-row">
                <span>{{ att.fileName }} ({{ att.sizeBytes }} B)</span>
                <div class="actions">
                  <button type="button" class="btn-link" (click)="download(entry.id, att)">Download</button>
                  <button type="button" class="btn-link danger" (click)="facade.deleteAttachment(entry.id, att.id)">Delete</button>
                </div>
              </div>
            }
          </div>
        </section>
      }
    </section>
  `,
  styles: `
    .entries-section, .detail-panel, .detail-block { display: flex; flex-direction: column; gap: 0.75rem; }
    .toolbar, .detail-header, .entry-card, .note-row, .att-row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem; }
    .filter-group, .chip-select, .actions { display: flex; flex-wrap: wrap; gap: 0.4rem; align-items: center; }
    .chip { border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); background: var(--bg-surface, transparent); color: var(--text-primary, inherit); padding: 0.35rem 0.75rem; border-radius: 999px; cursor: pointer; font: inherit; font-size: 0.8125rem; }
    .chip.active { background: var(--accent, #2563eb); color: #fff; border-color: var(--accent, #2563eb); }
    .entry-form, .detail-panel { padding: 1rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: var(--radius-md, 8px); }
    .form-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 0.75rem; }
    .field { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8125rem; color: var(--text-secondary, inherit); }
    input, select, textarea { padding: 0.4rem 0.6rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); border-radius: var(--radius-md, 6px); background: var(--bg-surface, transparent); color: var(--text-primary, inherit); font: inherit; }
    .entry-list { display: flex; flex-direction: column; gap: 0.5rem; }
    .entry-card { padding: 0.75rem 1rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: var(--radius-md, 6px); }
    .entry-card.selected { border-color: var(--accent, #2563eb); }
    .entry-meta { display: flex; align-items: center; gap: 0.5rem; }
    .kind-badge { text-transform: uppercase; font-size: 0.7rem; padding: 0.15rem 0.45rem; border-radius: 999px; background: rgba(37,99,235,0.12); color: var(--accent, #2563eb); }
    .btn-primary, .btn-secondary { padding: 0.45rem 0.85rem; border-radius: var(--radius-md, 6px); font: inherit; font-size: 0.875rem; font-weight: 500; cursor: pointer; border: 1px solid transparent; }
    .btn-primary { background: var(--accent, #2563eb); color: #fff; }
    .btn-secondary { background: var(--bg-surface, transparent); border-color: var(--border-subtle, rgba(128,128,128,0.35)); color: var(--text-primary, inherit); }
    .btn-link { background: transparent; border: none; color: var(--accent, #2563eb); cursor: pointer; font: inherit; }
    .btn-link.danger, .err { color: var(--danger, #dc2626); font-size: 0.75rem; }
    .inline-form { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: flex-start; }
    .inline-form textarea { flex: 1; min-width: 220px; }
    .note-body { margin: 0; flex: 1; }
    .trade-check { display: inline-flex; align-items: center; gap: 0.3rem; font-size: 0.875rem; }
    h3, h4 { margin: 0; }
  `,
})
export class EntriesPanelComponent {
  readonly facade = inject(JournalFacade);
  readonly i18n = inject(I18nService);
  readonly maxText = MAX_TEXT_LENGTH;
  readonly maxAttachments = MAX_ATTACHMENTS_PER_ENTRY;

  readonly filterKind = signal<EntryKind | ''>('');
  readonly formOpen = signal(false);
  readonly editingId = signal<string | null>(null);
  readonly form = signal<EntryFormModel>(this.emptyForm());
  readonly entryErrors = signal<Record<string, string>>({});
  readonly saving = signal(false);

  readonly selectedTradeIds = signal<string[]>([]);
  readonly noteDraft = signal('');
  readonly noteError = signal<string | null>(null);
  readonly editingNoteId = signal<string | null>(null);
  readonly editingNoteBody = signal('');
  readonly attachmentError = signal<string | null>(null);

  setFilter(kind: EntryKind | ''): void {
    this.filterKind.set(kind);
    void this.facade.loadEntries({ entryKind: kind || undefined, limit: 50, offset: 0 });
  }

  openCreate(): void {
    this.editingId.set(null);
    this.form.set(this.emptyForm());
    this.entryErrors.set({});
    this.formOpen.set(true);
  }

  openEdit(entry: JournalEntryDto): void {
    this.editingId.set(entry.id);
    this.form.set({
      entryKind: entry.entryKind,
      title: entry.title,
      reviewPeriod: entry.reviewPeriod ?? 'daily',
      periodStartLocal: entry.periodStartUtc ? entry.periodStartUtc.slice(0, 16) : '',
      periodEndLocal: entry.periodEndUtc ? entry.periodEndUtc.slice(0, 16) : '',
      rating: entry.rating !== null ? String(entry.rating) : '',
      summary: entry.summary ?? '',
    });
    this.entryErrors.set({});
    this.formOpen.set(true);
  }

  patchForm<K extends keyof EntryFormModel>(key: K, value: EntryFormModel[K]): void {
    this.form.update((curr) => ({ ...curr, [key]: value }));
  }

  async submitEntry(): Promise<void> {
    const errs = validateEntryForm(this.form());
    this.entryErrors.set(errs);
    if (Object.keys(errs).length > 0) {
      return;
    }

    const f = this.form();
    const req: UpsertJournalEntryRequest = {
      entryKind: f.entryKind,
      title: f.title.trim(),
      reviewPeriod: f.entryKind === 'review' ? f.reviewPeriod : null,
      periodStartUtc: f.entryKind === 'review' ? new Date(f.periodStartLocal).toISOString() : null,
      periodEndUtc: f.entryKind === 'review' ? new Date(f.periodEndLocal).toISOString() : null,
      rating: f.rating ? Number(f.rating) : null,
      summary: f.summary.trim() || null,
    };

    this.saving.set(true);
    const id = this.editingId();
    const res = id ? await this.facade.updateEntry(id, req) : await this.facade.createEntry(req);
    this.saving.set(false);
    if (res) {
      this.formOpen.set(false);
    }
  }

  async deleteEntry(entryId: string): Promise<void> {
    await this.facade.deleteEntry(entryId);
  }

  async openDetail(entry: JournalEntryDto): Promise<void> {
    this.noteError.set(null);
    this.attachmentError.set(null);
    await this.facade.loadEntryDetails(entry);
    this.selectedTradeIds.set(this.facade.linkedTrades().map((t) => t.id));
  }

  toggleTradeSelection(kind: EntryKind, tradeId: string): void {
    if (kind === 'trade') {
      this.selectedTradeIds.set([tradeId]);
      return;
    }
    this.selectedTradeIds.update((ids) =>
      ids.includes(tradeId) ? ids.filter((id) => id !== tradeId) : [...ids, tradeId],
    );
  }

  async saveLinks(entryId: string): Promise<void> {
    await this.facade.replaceEntryTrades(entryId, this.selectedTradeIds());
  }

  async addNote(entryId: string): Promise<void> {
    const body = this.noteDraft().trim();
    if (!body || body.length > MAX_TEXT_LENGTH) {
      this.noteError.set(`Note body is required (max ${MAX_TEXT_LENGTH} characters).`);
      return;
    }
    this.noteError.set(null);
    const ok = await this.facade.createNote(entryId, body);
    if (ok) {
      this.noteDraft.set('');
    }
  }

  startNoteEdit(note: JournalNoteDto): void {
    this.editingNoteId.set(note.id);
    this.editingNoteBody.set(note.body);
  }

  async saveNoteEdit(entryId: string, noteId: string): Promise<void> {
    const body = this.editingNoteBody().trim();
    if (!body || body.length > MAX_TEXT_LENGTH) {
      this.noteError.set(`Note body is required (max ${MAX_TEXT_LENGTH} characters).`);
      return;
    }
    const ok = await this.facade.updateNote(entryId, noteId, body);
    if (ok) {
      this.editingNoteId.set(null);
    }
  }

  isTagAssigned(tagId: string): boolean {
    return this.facade.entryTags().some((t) => t.id === tagId);
  }

  async toggleTag(entryId: string, tagId: string): Promise<void> {
    if (this.isTagAssigned(tagId)) {
      await this.facade.removeTag(entryId, tagId);
    } else {
      await this.facade.assignTag(entryId, tagId);
    }
  }

  async onFileSelected(entryId: string, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) {
      return;
    }
    const err = validateAttachmentFile(file, this.facade.entryAttachments().length);
    this.attachmentError.set(err);
    if (err) {
      input.value = '';
      return;
    }
    const ok = await this.facade.uploadAttachment(entryId, file);
    if (ok) {
      input.value = '';
    }
  }

  async download(entryId: string, att: JournalAttachmentDto): Promise<void> {
    const blob = await this.facade.downloadAttachment(entryId, att);
    if (!blob) {
      return;
    }
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = att.fileName;
    a.click();
    URL.revokeObjectURL(url);
  }

  private emptyForm(): EntryFormModel {
    return {
      entryKind: 'trade',
      title: '',
      reviewPeriod: 'daily',
      periodStartLocal: '',
      periodEndLocal: '',
      rating: '',
      summary: '',
    };
  }
}
