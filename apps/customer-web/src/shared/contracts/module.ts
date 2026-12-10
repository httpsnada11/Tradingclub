import type { Type } from '@angular/core';
import type { IconName } from '../ui/icon/icon.component';

export type ModuleLayout = 'app-shell' | 'bare';

export interface ModuleManifest {
  id: string;
  name: string;
  icon: IconName;
  route: string;
  layout: ModuleLayout;
  requiredPermissions: string[];
  enabled: boolean;
  description?: string;
}

export interface ModuleRegistration {
  manifest: ModuleManifest;
  loadComponent: () => Promise<Type<unknown>>;
}
