import { Component } from '@angular/core';

@Component({
  selector: 'app-users',
  standalone: true,
  template: `
    <div class="page">
      <h1>Users &amp; Entitlements</h1>
      <p class="subtitle">Inspect user accounts, subscription tiers, MFA status, and RBAC roles.</p>
      <div class="card">
        <table class="table">
          <thead>
            <tr>
              <th>Name</th>
              <th>Email</th>
              <th>Role</th>
              <th>Plan</th>
              <th>MFA</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            <tr>
              <td>Alex Mercer</td>
              <td>alex.trader&#64;example.com</td>
              <td><span class="badge info">customer</span></td>
              <td>VIP</td>
              <td><span class="badge success">Enabled</span></td>
              <td><span class="badge success">active</span></td>
            </tr>
            <tr>
              <td>Maya Lin</td>
              <td>maya.analyst&#64;example.com</td>
              <td><span class="badge info">analyst</span></td>
              <td>Pro</td>
              <td><span class="badge success">Enabled</span></td>
              <td><span class="badge success">active</span></td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  `,
})
export class UsersComponent {}
