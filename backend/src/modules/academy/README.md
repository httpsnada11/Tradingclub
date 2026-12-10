# Academy

Owner: Trading courses, lessons and progress.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no course catalog or progress tracking exists yet.

Expose `AcademyModule` as the only public surface. Customer lesson/progress endpoints go in `api/customer`, course authoring in `api/admin`, and media or LMS integrations stay behind ports in `infrastructure`.
