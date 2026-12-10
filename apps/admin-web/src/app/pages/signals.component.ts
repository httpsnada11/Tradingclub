import { Component } from '@angular/core';

@Component({
  selector: 'app-signals',
  standalone: true,
  template: `
    <div class="page">
      <h1>Signals &amp; Moderation</h1>
      <p class="subtitle">Canonical signal lifecycle, version audit, and surface projection status.</p>
      <div class="card">
        <table class="table">
          <thead>
            <tr>
              <th>Instrument</th>
              <th>Direction</th>
              <th>Entry / SL / TP</th>
              <th>Author</th>
              <th>Version</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            <tr>
              <td><strong>XAUUSD</strong></td>
              <td><span class="badge success">BUY</span></td>
              <td>2642.50 / 2634.00 / 2660.00</td>
              <td>Maya Lin</td>
              <td>v2</td>
              <td><span class="badge success">published</span></td>
            </tr>
            <tr>
              <td><strong>EURUSD</strong></td>
              <td><span class="badge danger">SELL</span></td>
              <td>1.0540 / 1.0580 / 1.0470</td>
              <td>Desk Quant</td>
              <td>v1</td>
              <td><span class="badge warning">in_review</span></td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  `,
})
export class SignalsComponent {}
