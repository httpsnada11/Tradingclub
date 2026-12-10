# News

Owner: Market news and headlines.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no feed ingestion or provider exists yet.

News providers and caches stay in `infrastructure` behind ports. Expose `NewsModule` when behaviour lands; other modules should consume its public interface rather than reaching into its domain or application classes.
