export type BrokerAccountMode = 'live' | 'demo';

export interface CreateBrokerConnectionRequest {
  platform: string;
  broker: string;
  server: string;
  externalAccountId: string;
  accountMode: BrokerAccountMode;
  credentialKey?: string | null;
}

export interface RotateBrokerKeyRequest {
  credentialKey: string;
}

export interface BrokerConnectionDto {
  id: string;
  platform: string;
  broker: string;
  server: string;
  externalAccountId: string;
  accountMode: BrokerAccountMode;
  hasCredentialKey: boolean;
  status: string;
  lastSyncAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}
