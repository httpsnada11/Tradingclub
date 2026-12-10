import { Component } from '@angular/core';

@Component({
  selector: 'app-copy-trading',
  standalone: true,
  template: `
    <div class="page">
      <h1>Copy Trading Safety</h1>
      <p class="subtitle">Emergency kill switch, risk-limit overrides, and reconciliation queue.</p>
      <div class="card">
        <div class="label">Global Emergency Kill Switch</div>
        <p class="note">Halts all new copy-trading execution intents immediately while preserving read-only sync.</p>
        <div style="margin-top: 12px;">
          <span class="badge warning">Execution Gated (Phase 6)</span>
        </div>
      </div>
    </div>
  `,
})
export class CopyTradingComponent {}
