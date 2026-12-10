import { Component } from '@angular/core';

@Component({
  selector: 'app-loyalty-ib',
  standalone: true,
  template: `
    <div class="page">
      <h1>Loyalty &amp; IB Desk</h1>
      <p class="subtitle">Audited rewards ledger adjustments and Introducing Broker commission oversight.</p>
      <div class="card">
        <div class="label">Ledger Integrity</div>
        <p class="note">All manual reward or commission adjustments require dual-control approval and emit an immutable audit event.</p>
        <div style="margin-top: 12px;">
          <span class="badge success">Immutable Append-Only</span>
        </div>
      </div>
    </div>
  `,
})
export class LoyaltyIbComponent {}
