# Academy

Owner: Trading courses, lessons and progress.

This module follows the same structure as Calendar/News:
- `AcademyModule.cs`: public manifest + DI + endpoint mapping.
- `api/customer`: CustomerOnly learning/progress endpoints.
- `api/admin`: AdminOnly authoring, quiz, and video attach endpoints.
- `application`: service logic and storage/video ports.
- `domain`: entities.
- `infrastructure`: EF store/records/mapping and video storage adapters.

Video storage providers:
- `LocalDisk` (dev/test): signed local URL with HMAC token and range streaming.
- `S3Compatible` (prod/staging): presigned GET/PUT via S3-compatible storage.

No credentials are stored in the repo.
