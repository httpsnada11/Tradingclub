import { ModuleRegistration } from '../../shared/contracts/module';
import { BROKER_MANIFEST } from './broker.manifest';

export { BROKER_MANIFEST } from './broker.manifest';

export const brokerRegistration: ModuleRegistration = {
  manifest: BROKER_MANIFEST,
  loadComponent: () =>
    import('./pages/broker-page.component').then((module) => module.BrokerPageComponent),
};
