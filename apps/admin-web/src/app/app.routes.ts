import { Routes } from '@angular/router';
import { OverviewComponent } from './pages/overview.component';
import { UsersComponent } from './pages/users.component';
import { SignalsComponent } from './pages/signals.component';
import { BrokersComponent } from './pages/brokers.component';
import { AiOpsComponent } from './pages/ai-ops.component';
import { CopyTradingComponent } from './pages/copy-trading.component';
import { LoyaltyIbComponent } from './pages/loyalty-ib.component';
import { SettingsComponent } from './pages/settings.component';

export const routes: Routes = [
  { path: '', component: OverviewComponent },
  { path: 'users', component: UsersComponent },
  { path: 'signals', component: SignalsComponent },
  { path: 'brokers', component: BrokersComponent },
  { path: 'ai-ops', component: AiOpsComponent },
  { path: 'copy-trading', component: CopyTradingComponent },
  { path: 'loyalty-ib', component: LoyaltyIbComponent },
  { path: 'settings', component: SettingsComponent },
  { path: '**', redirectTo: '' },
];
