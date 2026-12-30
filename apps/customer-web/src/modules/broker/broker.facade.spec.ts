import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { BrokerApiClient } from './api/broker-api.client';
import { BrokerFacade, parseBrokerError } from './broker.facade';
import { createEmptyBrokerForm, validateBrokerForm } from './pages/broker-page.component';
import { BrokerConnectionDto } from './types/broker.types';

describe('BrokerFacade & validation', () => {
  let api: jasmine.SpyObj<BrokerApiClient>;
  let facade: BrokerFacade;

  const sample: BrokerConnectionDto = {
    id: 'b1',
    platform: 'mt5',
    broker: 'TradeQuo',
    server: 'TradeQuo-Server',
    externalAccountId: '123456',
    accountMode: 'demo',
    hasCredentialKey: true,
    status: 'active',
    lastSyncAtUtc: null,
    createdAtUtc: '2026-12-30T10:00:00Z',
    updatedAtUtc: '2026-12-30T10:00:00Z',
  };

  beforeEach(() => {
    api = jasmine.createSpyObj<BrokerApiClient>('BrokerApiClient', [
      'list',
      'create',
      'rotateKey',
      'disconnect',
      'delete',
    ]);
    TestBed.configureTestingModule({
      providers: [BrokerFacade, { provide: BrokerApiClient, useValue: api }],
    });
    facade = TestBed.inject(BrokerFacade);
  });

  it('validates broker form fields and optional credential key length', () => {
    const empty = createEmptyBrokerForm();
    const errs = validateBrokerForm(empty);
    expect(errs['broker']).toBeTruthy();
    expect(errs['server']).toBeTruthy();
    expect(errs['externalAccountId']).toBeTruthy();

    empty.broker = 'TradeQuo';
    empty.server = 'Server-1';
    empty.externalAccountId = '12345';
    empty.credentialKey = 'short';
    expect(validateBrokerForm(empty)['credentialKey']).toBeTruthy();

    empty.credentialKey = 'valid-secret-key-123';
    expect(validateBrokerForm(empty)).toEqual({});
  });

  it('handles load, create, rotateKey, disconnect, and delete', async () => {
    api.list.and.returnValue(of([sample]));
    await facade.load();
    expect(facade.connections()).toEqual([sample]);

    api.create.and.returnValue(of({ ...sample, id: 'b2' }));
    expect(await facade.create({ platform: 'mt5', broker: 'TradeQuo', server: 'S1', externalAccountId: '2', accountMode: 'demo' })).toBe(true);
    expect(facade.connections().length).toBe(2);

    api.rotateKey.and.returnValue(of({ ...sample, hasCredentialKey: true }));
    expect(await facade.rotateKey('b1', { credentialKey: 'new-secret-key-999' })).toBe(true);

    api.disconnect.and.returnValue(of({ ...sample, status: 'disconnected', hasCredentialKey: false }));
    expect(await facade.disconnect('b1')).toBe(true);
    expect(facade.connections().find((c) => c.id === 'b1')?.status).toBe('disconnected');

    api.delete.and.returnValue(of(undefined));
    expect(await facade.delete('b2')).toBe(true);
    expect(facade.connections().length).toBe(1);
  });

  it('parses conflict and network errors cleanly', async () => {
    api.delete.and.returnValue(throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Has trades.' } })));
    facade.connections.set([sample]);
    expect(await facade.delete('b1')).toBe(false);
    expect(facade.error()).toBe('Has trades.');

    expect(parseBrokerError(new HttpErrorResponse({ status: 0 }))).toContain('Unable to reach the server');
  });
});
