import { Routes } from '@angular/router';
import { OverviewComponent } from './pages/overview.component';
import { UsersComponent } from './pages/users.component';
import { SignalsComponent } from './pages/signals.component';
import { BrokersComponent } from './pages/brokers.component';
import { AiOpsComponent } from './pages/ai-ops.component';
import { CopyTradingComponent } from './pages/copy-trading.component';
import { LoyaltyIbComponent } from './pages/loyalty-ib.component';
import { SettingsComponent } from './pages/settings.component';
import { EventsComponent } from './pages/events.component';
import { AuthComponent } from './pages/auth.component';
import { authGuard } from './core/auth.guard';
import { unsavedChangesGuard } from './academy/unsaved-changes.guard';

export const routes: Routes = [
  { path: 'login', component: AuthComponent },
  { path: '', component: OverviewComponent, canActivate: [authGuard] },
  { path: 'users', component: UsersComponent, canActivate: [authGuard] },
  { path: 'signals', component: SignalsComponent, canActivate: [authGuard] },
  { path: 'brokers', component: BrokersComponent, canActivate: [authGuard] },
  { path: 'ai-ops', component: AiOpsComponent, canActivate: [authGuard] },
  { path: 'copy-trading', component: CopyTradingComponent, canActivate: [authGuard] },
  { path: 'loyalty-ib', component: LoyaltyIbComponent, canActivate: [authGuard] },
  { path: 'events', component: EventsComponent, canActivate: [authGuard] },
  { path: 'academy', loadComponent: () => import('./academy/academy-courses.component').then((m) => m.AcademyCoursesComponent), canActivate: [authGuard] },
  { path: 'academy/courses/:id', loadComponent: () => import('./academy/academy-course-editor.component').then((m) => m.AcademyCourseEditorComponent), canActivate: [authGuard], canDeactivate: [unsavedChangesGuard] },
  { path: 'academy/quizzes/:id', loadComponent: () => import('./academy/academy-quiz-editor.component').then((m) => m.AcademyQuizEditorComponent), canActivate: [authGuard], canDeactivate: [unsavedChangesGuard] },
  { path: 'settings', component: SettingsComponent, canActivate: [authGuard] },
  { path: '**', redirectTo: '' },
];
