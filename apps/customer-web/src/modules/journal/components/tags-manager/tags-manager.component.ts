import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { JournalFacade } from '../../journal.facade';
import { JournalTagDto, TagKind } from '../../types/journal.types';

const HEX_COLOR_RE = /^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$/;

export function validateTagForm(name: string, kind: string, color: string): Record<string, string> {
  const errors: Record<string, string> = {};
  const trimmedName = name.trim();
  if (!trimmedName || trimmedName.length > 80) {
    errors['name'] = 'Name is required (max 80 characters).';
  }
  if (kind !== 'tag' && kind !== 'setup') {
    errors['kind'] = 'Kind must be tag or setup.';
  }
  const trimmedColor = color.trim();
  if (trimmedColor && !HEX_COLOR_RE.test(trimmedColor)) {
    errors['color'] = 'Color must be #RGB or #RRGGBB.';
  }
  return errors;
}

@Component({
  selector: 'app-tags-manager',
  standalone: true,
  imports: [FormsModule, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="tags-section">
      <form class="tag-form" (ngSubmit)="submit()" novalidate>
        <label class="field">
          <span>{{ i18n.t('journal.tags.name') }} *</span>
          <input type="text" name="tagName" maxlength="80" [ngModel]="name()" (ngModelChange)="name.set($event)" />
          @if (errors()['name']; as err) {
            <span class="err" role="alert">{{ err }}</span>
          }
        </label>
        <label class="field">
          <span>{{ i18n.t('journal.tags.kind') }} *</span>
          <select name="tagKind" [ngModel]="kind()" (ngModelChange)="kind.set($event)">
            <option value="tag">Tag</option>
            <option value="setup">Setup</option>
          </select>
        </label>
        <label class="field">
          <span>{{ i18n.t('journal.tags.color') }}</span>
          <input type="text" name="tagColor" placeholder="#10B981" [ngModel]="color()" (ngModelChange)="color.set($event)" />
          @if (errors()['color']; as err) {
            <span class="err" role="alert">{{ err }}</span>
          }
        </label>
        <div class="actions">
          <button type="submit" class="btn-primary" [disabled]="saving()">
            {{ editingId() ? i18n.t('journal.trades.save') : i18n.t('journal.tags.add') }}
          </button>
          @if (editingId()) {
            <button type="button" class="btn-secondary" (click)="resetForm()">{{ i18n.t('journal.trades.cancel') }}</button>
          }
        </div>
      </form>

      @if (facade.tags().length === 0) {
        <app-state-message
          [title]="i18n.t('journal.tags.emptyTitle')"
          [message]="i18n.t('journal.tags.emptyMessage')"
        />
      } @else {
        <ul class="tag-list">
          @for (tag of facade.tags(); track tag.id) {
            <li class="tag-item">
              <span class="tag-swatch" [style.background]="tag.color ?? '#64748b'"></span>
              <strong class="tag-name">{{ tag.name }}</strong>
              <span class="tag-kind">{{ tag.kind }}</span>
              <div class="tag-actions">
                <button type="button" class="btn-link" (click)="startEdit(tag)">{{ i18n.t('journal.trades.edit') }}</button>
                <button type="button" class="btn-link danger" (click)="remove(tag.id)">{{ i18n.t('journal.trades.delete') }}</button>
              </div>
            </li>
          }
        </ul>
      }
    </section>
  `,
  styles: `
    .tags-section { display: flex; flex-direction: column; gap: 1rem; }
    .tag-form { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 0.75rem; padding: 1rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: var(--radius-md, 8px); }
    .field { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8125rem; color: var(--text-secondary, inherit); }
    input, select { padding: 0.4rem 0.6rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); border-radius: var(--radius-md, 6px); background: var(--bg-surface, transparent); color: var(--text-primary, inherit); font: inherit; }
    .actions, .tag-actions { display: flex; gap: 0.5rem; }
    .btn-primary, .btn-secondary { padding: 0.45rem 0.85rem; border-radius: var(--radius-md, 6px); font: inherit; font-size: 0.875rem; font-weight: 500; cursor: pointer; border: 1px solid transparent; }
    .btn-primary { background: var(--accent, #2563eb); color: #fff; }
    .btn-secondary { background: var(--bg-surface, transparent); border-color: var(--border-subtle, rgba(128,128,128,0.35)); color: var(--text-primary, inherit); }
    .btn-link { background: transparent; border: none; color: var(--accent, #2563eb); cursor: pointer; font: inherit; }
    .btn-link.danger, .err { color: var(--danger, #dc2626); font-size: 0.75rem; }
    .tag-list { list-style: none; padding: 0; margin: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 0.5rem; }
    .tag-item { display: flex; align-items: center; gap: 0.5rem; padding: 0.6rem 0.75rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: var(--radius-md, 6px); }
    .tag-swatch { width: 12px; height: 12px; border-radius: 50%; flex-shrink: 0; }
    .tag-name { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .tag-kind { font-size: 0.75rem; text-transform: uppercase; color: var(--text-secondary, inherit); }
  `,
})
export class TagsManagerComponent {
  readonly facade = inject(JournalFacade);
  readonly i18n = inject(I18nService);

  readonly name = signal('');
  readonly kind = signal<TagKind>('tag');
  readonly color = signal('');
  readonly editingId = signal<string | null>(null);
  readonly errors = signal<Record<string, string>>({});
  readonly saving = signal(false);

  startEdit(tag: JournalTagDto): void {
    this.editingId.set(tag.id);
    this.name.set(tag.name);
    this.kind.set(tag.kind);
    this.color.set(tag.color ?? '');
    this.errors.set({});
  }

  resetForm(): void {
    this.editingId.set(null);
    this.name.set('');
    this.kind.set('tag');
    this.color.set('');
    this.errors.set({});
  }

  async submit(): Promise<void> {
    const errs = validateTagForm(this.name(), this.kind(), this.color());
    this.errors.set(errs);
    if (Object.keys(errs).length > 0) {
      return;
    }

    const req = {
      name: this.name().trim(),
      kind: this.kind(),
      color: this.color().trim() || null,
    };

    this.saving.set(true);
    const id = this.editingId();
    const ok = id ? await this.facade.updateTag(id, req) : await this.facade.createTag(req);
    this.saving.set(false);
    if (ok) {
      this.resetForm();
    }
  }

  async remove(tagId: string): Promise<void> {
    await this.facade.deleteTag(tagId);
  }
}
