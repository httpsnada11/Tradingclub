# First Steps

Owner: Customer onboarding experience.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no API, domain logic or persistence exists yet.

When behaviour lands, expose `FirstStepsModule` (`Manifest`, `AddFirstStepsModule`, `MapFirstStepsModule`) as the only public surface. Customer endpoints go in `api/customer`, admin authoring in `api/admin`, and integration details stay behind ports in `infrastructure`.
