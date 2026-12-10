# AI Agent

Owner: XMP Club conversational agent across text and voice.

Status: scaffold. The manifest is registered in `ScaffoldModuleCatalog`; no bot, speech or Telegram integration exists yet.

Telegram, speech-to-text and text-to-speech calls belong in `infrastructure` behind ports. Expose `AiAgentModule` when behaviour lands and keep per-audience HTTP contracts in `api/customer` and `api/admin`.
