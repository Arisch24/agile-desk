# 0004: The Gemini key can be changed at runtime, by the real Admin only

The Admin can set the Gemini API key in Settings, so rotating a leaked or exhausted key needs no redeploy.

- Stored in `AppSettings`, encrypted with Data Protection (keys already persisted in the DB). Effective key: the saved one, else `Llm__ApiKey`, else none.
- Gemini only. Endpoint and models stay in config.
- Only a real Admin (not `IsDemo`) can read the status or change it. The public demo Admin gets 403, because demo accounts are shared by every visitor.
- The key is never returned (only the last 4 characters) and never logged. A new key is tested with one call, from the daily budget, before it is saved.
- The key cache is in-process (single instance). If the app ever scales out, check a version column instead.
