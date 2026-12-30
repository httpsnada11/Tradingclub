import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { JournalApiClient } from './api/journal-api.client';
import {
  EntryKind,
  EntryListQuery,
  JournalAttachmentDto,
  JournalEntryDto,
  JournalNoteDto,
  JournalPerformanceSummaryDto,
  JournalTab,
  JournalTagDto,
  JournalValidationErrors,
  ManualTradeDto,
  PerformancePeriod,
  SymbolPerformanceDto,
  TagKind,
  TradeListQuery,
  UpsertJournalEntryRequest,
  UpsertJournalNoteRequest,
  UpsertJournalTagRequest,
  UpsertManualTradeRequest,
} from './types/journal.types';

export interface ParsedJournalError {
  message: string;
  fieldErrors: JournalValidationErrors;
}

@Injectable({ providedIn: 'root' })
export class JournalFacade {
  private readonly api = inject(JournalApiClient);

  readonly activeTab = signal<JournalTab>('overview');
  readonly selectedPeriod = signal<PerformancePeriod>('30d');

  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly fieldErrors = signal<JournalValidationErrors>({});

  readonly performance = signal<JournalPerformanceSummaryDto | null>(null);
  readonly symbolPerformance = signal<SymbolPerformanceDto[]>([]);
  readonly entries = signal<JournalEntryDto[]>([]);
  readonly selectedEntry = signal<JournalEntryDto | null>(null);
  readonly linkedTrades = signal<ManualTradeDto[]>([]);
  readonly entryNotes = signal<JournalNoteDto[]>([]);
  readonly entryTags = signal<JournalTagDto[]>([]);
  readonly entryAttachments = signal<JournalAttachmentDto[]>([]);
  readonly trades = signal<ManualTradeDto[]>([]);
  readonly tags = signal<JournalTagDto[]>([]);

  setTab(tab: JournalTab): void {
    this.activeTab.set(tab);
    this.clearErrors();
  }

  clearErrors(): void {
    this.error.set(null);
    this.fieldErrors.set({});
  }

  async loadOverview(
    period: PerformancePeriod = this.selectedPeriod(),
    customFromUtc?: string,
    customToUtc?: string,
  ): Promise<void> {
    this.selectedPeriod.set(period);
    this.loading.set(true);
    this.clearErrors();
    try {
      const query =
        period === 'custom'
          ? { period, fromUtc: customFromUtc, toUtc: customToUtc }
          : { period };
      const [summary, symbols] = await Promise.all([
        firstValueFrom(this.api.getPerformanceSummary(query)),
        firstValueFrom(this.api.getSymbolPerformance(query)),
      ]);
      this.performance.set(summary);
      this.symbolPerformance.set(symbols);
    } catch (err) {
      this.applyError(err);
    } finally {
      this.loading.set(false);
    }
  }

  async loadEntries(query: EntryListQuery = { limit: 50, offset: 0 }): Promise<void> {
    this.loading.set(true);
    this.clearErrors();
    try {
      const items = await firstValueFrom(this.api.listEntries(query));
      this.entries.set(items);
    } catch (err) {
      this.applyError(err);
    } finally {
      this.loading.set(false);
    }
  }

  async createEntry(request: UpsertJournalEntryRequest): Promise<JournalEntryDto | null> {
    this.clearErrors();
    try {
      const created = await firstValueFrom(this.api.createEntry(request));
      this.entries.update((list) => [created, ...list]);
      return created;
    } catch (err) {
      this.applyError(err);
      return null;
    }
  }

  async updateEntry(entryId: string, request: UpsertJournalEntryRequest): Promise<JournalEntryDto | null> {
    this.clearErrors();
    try {
      const updated = await firstValueFrom(this.api.updateEntry(entryId, request));
      this.entries.update((list) => list.map((e) => (e.id === entryId ? updated : e)));
      if (this.selectedEntry()?.id === entryId) {
        this.selectedEntry.set(updated);
      }
      return updated;
    } catch (err) {
      this.applyError(err);
      return null;
    }
  }

  async deleteEntry(entryId: string): Promise<boolean> {
    this.clearErrors();
    try {
      await firstValueFrom(this.api.deleteEntry(entryId));
      this.entries.update((list) => list.filter((e) => e.id !== entryId));
      if (this.selectedEntry()?.id === entryId) {
        this.selectedEntry.set(null);
      }
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async loadEntryDetails(entry: JournalEntryDto): Promise<void> {
    this.selectedEntry.set(entry);
    this.clearErrors();
    try {
      const [links, notes, assignedTags, attachments] = await Promise.all([
        firstValueFrom(this.api.listLinkedTrades(entry.id)),
        firstValueFrom(this.api.listNotes(entry.id, 100, 0)),
        firstValueFrom(this.api.listEntryTags(entry.id)),
        firstValueFrom(this.api.listAttachments(entry.id)),
      ]);
      this.linkedTrades.set(links);
      this.entryNotes.set(notes);
      this.entryTags.set(assignedTags);
      this.entryAttachments.set(attachments);
    } catch (err) {
      this.applyError(err);
    }
  }

  async replaceEntryTrades(entryId: string, tradeIds: string[]): Promise<boolean> {
    this.clearErrors();
    try {
      const updated = await firstValueFrom(this.api.replaceEntryTrades(entryId, { tradeIds }));
      this.linkedTrades.set(updated);
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async createNote(entryId: string, body: string): Promise<boolean> {
    this.clearErrors();
    try {
      const note = await firstValueFrom(this.api.createNote(entryId, { body }));
      this.entryNotes.update((list) => [...list, note]);
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async updateNote(entryId: string, noteId: string, body: string): Promise<boolean> {
    this.clearErrors();
    try {
      const note = await firstValueFrom(this.api.updateNote(entryId, noteId, { body }));
      this.entryNotes.update((list) => list.map((n) => (n.id === noteId ? note : n)));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async deleteNote(entryId: string, noteId: string): Promise<boolean> {
    this.clearErrors();
    try {
      await firstValueFrom(this.api.deleteNote(entryId, noteId));
      this.entryNotes.update((list) => list.filter((n) => n.id !== noteId));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async assignTag(entryId: string, tagId: string): Promise<boolean> {
    this.clearErrors();
    try {
      const tag = await firstValueFrom(this.api.assignTag(entryId, tagId));
      this.entryTags.update((list) => (list.some((t) => t.id === tag.id) ? list : [...list, tag]));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async removeTag(entryId: string, tagId: string): Promise<boolean> {
    this.clearErrors();
    try {
      await firstValueFrom(this.api.removeTag(entryId, tagId));
      this.entryTags.update((list) => list.filter((t) => t.id !== tagId));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async uploadAttachment(entryId: string, file: File): Promise<boolean> {
    this.clearErrors();
    try {
      const created = await firstValueFrom(this.api.uploadAttachment(entryId, file));
      this.entryAttachments.update((list) => [...list, created]);
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async downloadAttachment(entryId: string, attachment: JournalAttachmentDto): Promise<Blob | null> {
    this.clearErrors();
    try {
      return await firstValueFrom(this.api.downloadAttachment(entryId, attachment.id));
    } catch (err) {
      this.applyError(err);
      return null;
    }
  }

  async deleteAttachment(entryId: string, attachmentId: string): Promise<boolean> {
    this.clearErrors();
    try {
      await firstValueFrom(this.api.deleteAttachment(entryId, attachmentId));
      this.entryAttachments.update((list) => list.filter((a) => a.id !== attachmentId));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async loadTrades(query: TradeListQuery = { limit: 20, offset: 0 }): Promise<void> {
    this.loading.set(true);
    this.clearErrors();
    try {
      const items = await firstValueFrom(this.api.listTrades(query));
      this.trades.set(items);
    } catch (err) {
      this.applyError(err);
    } finally {
      this.loading.set(false);
    }
  }

  async createTrade(request: UpsertManualTradeRequest): Promise<boolean> {
    this.clearErrors();
    try {
      const created = await firstValueFrom(this.api.createTrade(request));
      this.trades.update((list) => [created, ...list]);
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async updateTrade(tradeId: string, request: UpsertManualTradeRequest): Promise<boolean> {
    this.clearErrors();
    try {
      const updated = await firstValueFrom(this.api.updateTrade(tradeId, request));
      this.trades.update((list) => list.map((t) => (t.id === tradeId ? updated : t)));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async deleteTrade(tradeId: string): Promise<boolean> {
    this.clearErrors();
    try {
      await firstValueFrom(this.api.deleteTrade(tradeId));
      this.trades.update((list) => list.filter((t) => t.id !== tradeId));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async loadTags(kind?: TagKind): Promise<void> {
    this.loading.set(true);
    this.clearErrors();
    try {
      const items = await firstValueFrom(this.api.listTags(kind, 100, 0));
      this.tags.set(items);
    } catch (err) {
      this.applyError(err);
    } finally {
      this.loading.set(false);
    }
  }

  async createTag(request: UpsertJournalTagRequest): Promise<boolean> {
    this.clearErrors();
    try {
      const created = await firstValueFrom(this.api.createTag(request));
      this.tags.update((list) => [...list, created]);
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async updateTag(tagId: string, request: UpsertJournalTagRequest): Promise<boolean> {
    this.clearErrors();
    try {
      const updated = await firstValueFrom(this.api.updateTag(tagId, request));
      this.tags.update((list) => list.map((t) => (t.id === tagId ? updated : t)));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  async deleteTag(tagId: string): Promise<boolean> {
    this.clearErrors();
    try {
      await firstValueFrom(this.api.deleteTag(tagId));
      this.tags.update((list) => list.filter((t) => t.id !== tagId));
      this.entryTags.update((list) => list.filter((t) => t.id !== tagId));
      return true;
    } catch (err) {
      this.applyError(err);
      return false;
    }
  }

  private applyError(err: unknown): void {
    const parsed = parseJournalError(err);
    this.error.set(parsed.message);
    this.fieldErrors.set(parsed.fieldErrors);
  }
}

export function parseJournalError(err: unknown): ParsedJournalError {
  if (err instanceof HttpErrorResponse) {
    const body = err.error as
      | { detail?: string; title?: string; error?: string; errors?: JournalValidationErrors }
      | string
      | null;

    if (body && typeof body === 'object') {
      const fieldErrors = body.errors && typeof body.errors === 'object' ? body.errors : {};
      const message =
        body.detail ||
        body.error ||
        body.title ||
        `Request failed (${err.status}).`;
      return { message, fieldErrors };
    }

    if (typeof body === 'string' && body.trim().length > 0) {
      return { message: body.trim(), fieldErrors: {} };
    }

    if (err.status === 0) {
      return { message: 'Unable to reach the server. Please try again.', fieldErrors: {} };
    }

    return { message: `Request failed (${err.status}).`, fieldErrors: {} };
  }

  if (err instanceof Error && err.message) {
    return { message: err.message, fieldErrors: {} };
  }

  return { message: 'An unexpected error occurred.', fieldErrors: {} };
}
