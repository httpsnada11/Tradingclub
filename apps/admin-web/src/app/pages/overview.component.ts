import { Component } from '@angular/core';

@Component({
  selector: 'app-overview',
  standalone: true,
  template: `
    <div class="page">
      <h1>Operations Overview</h1>
      <p class="subtitle">Platform health, signal distribution, broker ingestion, and safety controls.</p>
      <div class="grid">
        <div class="card">
          <div class="label">Active Customers</div>
          <div class="value">1,284</div>
          <div class="note">+4.2% this week</div>
        </div>
        <div class="card">
          <div class="label">Published Signals (24h)</div>
          <div class="value">38</div>
          <div class="note">All 4 surfaces synced</div>
        </div>
        <div class="card">
          <div class="label">Broker Sync Health</div>
          <div class="value">99.4%</div>
          <div class="note">MT4/MT5 bridges nominal</div>
        </div>
        <div class="card">
          <div class="label">Copy Execution</div>
          <div class="value">Gated</div>
          <div class="note">Kill switch ready</div>
        </div>
      </div>
    </div>
  `,
})
export class OverviewComponent {}
