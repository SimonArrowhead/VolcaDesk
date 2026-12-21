# VolcaDesk Web visitor counter

The desktop wallpaper at https://simonarrowhead.github.io/VolcaDesk/ uses a bodyless POST to /visit. An incoming public address gets one stable four-digit ordinal. Returning addresses keep the same number. New addresses above 9999 see the cap.

Use a Cloudflare Worker with CF-Connecting-IP supplied by the edge, a D1 binding named DB, the migration in drizzle/ and a persistent random 256-bit VISITOR_SECRET stored as a runtime secret. Do not rotate or publish that key. The only persisted visitor data is the keyed digest and assigned number. No user-controlled address header is accepted as a fallback.

Run `node --test tests/visits.mjs` in this directory on Node 24 to test the worker with in-memory SQLite and synthetic addresses. The deployed [counter service](https://volcadesk-visitors.hillybrine128.chatgpt.site/) uses `worker/index.js`. The client only contacts it on the public VolcaDesk site. The counter can be disabled in the View menu.
