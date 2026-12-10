import { Component } from '@angular/core';

@Component({
  selector: 'app-settings',
  standalone: true,
  template: `
    <div class="page">
      <h1>Feature Flags &amp; Rollout</h1>
      <p class="subtitle">Staged rollout controls and platform-wide operational flags.</p>
      <div class="card">
        <table class="table">
          <thead>
            <tr>
              <th>Flag</th>
              <th>Scope</th>
              <th>State</th>
            </tr>
          </thead>
          <tbody>
            <tr>
              <td><code>copy_trading_execution</code></td>
              <td>Gated until legal &amp; broker sign-off</td>
              <td><span class="badge warning">Disabled</span></td>
            </tr>
            <tr>
              <td><code>ai_diagnostics_v1</code></td>
              <td>All Pro &amp; VIP users</td>
              <td><span class="badge success">Enabled</span></td>
            </tr>
            <tr>
              <td><code>quant_backtest_sandbox</code></td>
              <td>Beta cohort</td>
              <td><span class="badge success">Enabled</span></td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  `,
})
export class SettingsComponent {}
