import { Component } from '@angular/core';

@Component({
  selector: 'app-brokers',
  standalone: true,
  template: `
    <div class="page">
      <h1>Broker Connectors</h1>
      <p class="subtitle">Sync-run inspection and connector health (credentials are never exposed).</p>
      <div class="grid">
        <div class="card">
          <div class="label">MT5 Read-Only Bridge</div>
          <div class="value">412 accounts</div>
          <div class="note"><span class="badge success">healthy</span> · Lag: 3s</div>
        </div>
        <div class="card">
          <div class="label">MT4 Legacy Bridge</div>
          <div class="value">98 accounts</div>
          <div class="note"><span class="badge warning">degraded</span> · Lag: 42s</div>
        </div>
      </div>
    </div>
  `,
})
export class BrokersComponent {}
