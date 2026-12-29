import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../../../shared/config/app-config';
import {
  EntryListQuery,
  JournalAttachmentDto,
  JournalEntryDto,
  JournalNoteDto,
  JournalPerformanceSummaryDto,
  JournalTagDto,
  ManualTradeDto,
  PerformanceQuery,
  ReplaceEntryTradesRequest,
  SymbolPerformanceDto,
  TagKind,
  TradeListQuery,
  UpsertJournalEntryRequest,
  UpsertJournalNoteRequest,
  UpsertJournalTagRequest,
  UpsertManualTradeRequest,
} from '../types/journal.types';

@Injectable({ providedIn: 'root' })
export class JournalApiClient {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${APP_CONFIG.apiBaseUrl.replace(/\/$/, '')}/journal`;

  // Manual trades
  listTrades(query?: TradeListQuery): Observable<ManualTradeDto[]> {
    return this.http.get<ManualTradeDto[]>(`${this.baseUrl}/trades`, {
      params: toParams(query),
    });
  }

  getTrade(tradeId: string): Observable<ManualTradeDto> {
    return this.http.get<ManualTradeDto>(`${this.baseUrl}/trades/${tradeId}`);
  }

  createTrade(request: UpsertManualTradeRequest): Observable<ManualTradeDto> {
    return this.http.post<ManualTradeDto>(`${this.baseUrl}/trades`, request);
  }

  updateTrade(tradeId: string, request: UpsertManualTradeRequest): Observable<ManualTradeDto> {
    return this.http.put<ManualTradeDto>(`${this.baseUrl}/trades/${tradeId}`, request);
  }

  deleteTrade(tradeId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/trades/${tradeId}`);
  }

  // Entries
  listEntries(query?: EntryListQuery): Observable<JournalEntryDto[]> {
    return this.http.get<JournalEntryDto[]>(`${this.baseUrl}/entries`, {
      params: toParams(query),
    });
  }

  getEntry(entryId: string): Observable<JournalEntryDto> {
    return this.http.get<JournalEntryDto>(`${this.baseUrl}/entries/${entryId}`);
  }

  createEntry(request: UpsertJournalEntryRequest): Observable<JournalEntryDto> {
    return this.http.post<JournalEntryDto>(`${this.baseUrl}/entries`, request);
  }

  updateEntry(entryId: string, request: UpsertJournalEntryRequest): Observable<JournalEntryDto> {
    return this.http.put<JournalEntryDto>(`${this.baseUrl}/entries/${entryId}`, request);
  }

  deleteEntry(entryId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/entries/${entryId}`);
  }

  // Trade links
  listLinkedTrades(entryId: string): Observable<ManualTradeDto[]> {
    return this.http.get<ManualTradeDto[]>(`${this.baseUrl}/entries/${entryId}/trades`);
  }

  linkTrade(entryId: string, tradeId: string): Observable<ManualTradeDto> {
    return this.http.post<ManualTradeDto>(`${this.baseUrl}/entries/${entryId}/trades/${tradeId}`, null);
  }

  replaceEntryTrades(entryId: string, request: ReplaceEntryTradesRequest): Observable<ManualTradeDto[]> {
    return this.http.put<ManualTradeDto[]>(`${this.baseUrl}/entries/${entryId}/trades`, request);
  }

  unlinkTrade(entryId: string, tradeId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/entries/${entryId}/trades/${tradeId}`);
  }

  // Notes
  listNotes(entryId: string, limit = 50, offset = 0): Observable<JournalNoteDto[]> {
    return this.http.get<JournalNoteDto[]>(`${this.baseUrl}/entries/${entryId}/notes`, {
      params: toParams({ limit, offset }),
    });
  }

  getNote(entryId: string, noteId: string): Observable<JournalNoteDto> {
    return this.http.get<JournalNoteDto>(`${this.baseUrl}/entries/${entryId}/notes/${noteId}`);
  }

  createNote(entryId: string, request: UpsertJournalNoteRequest): Observable<JournalNoteDto> {
    return this.http.post<JournalNoteDto>(`${this.baseUrl}/entries/${entryId}/notes`, request);
  }

  updateNote(entryId: string, noteId: string, request: UpsertJournalNoteRequest): Observable<JournalNoteDto> {
    return this.http.put<JournalNoteDto>(`${this.baseUrl}/entries/${entryId}/notes/${noteId}`, request);
  }

  deleteNote(entryId: string, noteId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/entries/${entryId}/notes/${noteId}`);
  }

  // Tags
  listTags(kind?: TagKind, limit = 50, offset = 0): Observable<JournalTagDto[]> {
    return this.http.get<JournalTagDto[]>(`${this.baseUrl}/tags`, {
      params: toParams({ kind, limit, offset }),
    });
  }

  createTag(request: UpsertJournalTagRequest): Observable<JournalTagDto> {
    return this.http.post<JournalTagDto>(`${this.baseUrl}/tags`, request);
  }

  updateTag(tagId: string, request: UpsertJournalTagRequest): Observable<JournalTagDto> {
    return this.http.put<JournalTagDto>(`${this.baseUrl}/tags/${tagId}`, request);
  }

  deleteTag(tagId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/tags/${tagId}`);
  }

  listEntryTags(entryId: string): Observable<JournalTagDto[]> {
    return this.http.get<JournalTagDto[]>(`${this.baseUrl}/entries/${entryId}/tags`);
  }

  assignTag(entryId: string, tagId: string): Observable<JournalTagDto> {
    return this.http.post<JournalTagDto>(`${this.baseUrl}/entries/${entryId}/tags/${tagId}`, null);
  }

  removeTag(entryId: string, tagId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/entries/${entryId}/tags/${tagId}`);
  }

  // Attachments
  listAttachments(entryId: string): Observable<JournalAttachmentDto[]> {
    return this.http.get<JournalAttachmentDto[]>(`${this.baseUrl}/entries/${entryId}/attachments`);
  }

  uploadAttachment(entryId: string, file: File): Observable<JournalAttachmentDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<JournalAttachmentDto>(
      `${this.baseUrl}/entries/${entryId}/attachments`,
      formData,
    );
  }

  downloadAttachment(entryId: string, attachmentId: string): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/entries/${entryId}/attachments/${attachmentId}`, {
      responseType: 'blob',
    });
  }

  deleteAttachment(entryId: string, attachmentId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/entries/${entryId}/attachments/${attachmentId}`);
  }

  // Performance
  getPerformanceSummary(query?: PerformanceQuery): Observable<JournalPerformanceSummaryDto> {
    return this.http.get<JournalPerformanceSummaryDto>(`${this.baseUrl}/performance`, {
      params: toParams(query),
    });
  }

  getSymbolPerformance(query?: PerformanceQuery): Observable<SymbolPerformanceDto[]> {
    return this.http.get<SymbolPerformanceDto[]>(`${this.baseUrl}/performance/symbols`, {
      params: toParams(query),
    });
  }
}

function toParams(obj?: object): HttpParams {
  let params = new HttpParams();
  if (!obj) {
    return params;
  }

  for (const [key, value] of Object.entries(obj)) {
    if (value !== null && value !== undefined && value !== '') {
      params = params.set(key, String(value));
    }
  }
  return params;
}
