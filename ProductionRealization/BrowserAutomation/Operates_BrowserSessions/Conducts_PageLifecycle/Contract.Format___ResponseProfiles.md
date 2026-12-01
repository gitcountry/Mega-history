# Frozen response profiles

An explicit third `EstablishSession` cell names `<name>.json` in the admitted response-profile directory. It is a name, never a path: one to 64 ASCII letters, digits, hyphens or underscores. The execution freezes its first selection, including disabled. Omitting a later selection inherits it; changing it is refused. The initial read captures profile/body bytes and their digests; route handlers never reopen files. Changes affect a later execution. Captured files are not an atomic global snapshot.

Version one uses this shape:

```json
{
  "version": 1,
  "liveHosts": [],
  "rules": [
    {
      "id": "orders",
      "method": "GET",
      "url": "https://example.test/orders/*",
      "status": 200,
      "headers": { "Content-Type": "application/json" },
      "bodyFile": "bodies/orders.json",
      "delayMs": 0
    }
  ]
}
```

Unknown and duplicate JSON properties are refused. One leading UTF-8 BOM is accepted for JSON and remains part of its raw-byte digest; body files stay bytes. Required root fields are `version`, `liveHosts` and `rules`. Every rule needs a unique `id`, an uppercase supported method, an absolute HTTP(S) `url`, final `status`, and exactly one of UTF-8 string `body` or contained relative `bodyFile`. An optional final `*` means literal URL prefix; other wildcards, credentials and fragments are unsupported. Methods are GET, HEAD, POST, PUT, PATCH, DELETE and OPTIONS. Status is 200–599 excluding all 3xx; fake redirects are refused. HEAD, 204 and 205 require an empty body. `headers` defaults to empty and `delayMs` to zero.

An optional `operationName` makes a rule answer one GraphQL operation on its method and address, for example several operations posted to one `/graphql` URL. It is a GraphQL name of 1 to 128 ASCII letters, digits or underscores that does not start with a digit; a GET or HEAD rule cannot carry one. The provider reads request bodies for matching only when the frozen profile has an operation rule. Obtaining the SDK body buffer comes first; a body is then parsed for matching only up to 256 KiB. A request names an operation only when that body is strict UTF-8 throughout and forms a JSON object with exactly one top-level string `operationName`, compared exactly. An absent, larger, malformed UTF-8, non-JSON, batched, null, duplicated or nested name never matches an operation rule. Such a request, like one naming another operation, continues in file order to later rules, the live grant and denial. Query text, variables and Content-Type are not read, so two calls of one operation get the same rule. `operationName` needs a build that reads it; an earlier build refuses the field as unknown before launch.

Headers have unique case-insensitive ASCII token names and bounded visible-ASCII values. Unsupported characters refuse before launch. Content-Length, Content-Encoding, Transfer-Encoding, Connection, Host and Upgrade are refused: the SDK owns body framing, and this version does not transform compressed content or change protocol. Other supplied headers are frozen; CORS and cookie behavior requires the real browser proof, not inference from their names.

Bounds: 256 KiB profile JSON, 16 MiB captured bytes across that profile and body files, 256 rules, 64 literal live hosts, 32 headers per rule and 8 KiB header text per rule, URL length 4,096, delay 0–60,000 ms. A bound refuses the whole selection, never a partially permissive profile. Browser fake delays last their declared interval on the provider clock, ending early when their context or execution closes. They do not extend a waiting row's original SDK cut. A mocked authored GET or SendRequest submits no native request and establishes an answer only within its original command cut.

Authored rules and native events use the same System.Uri/IDN address spelling; the host is derived with the address, never supplied independently. The 4,096-character authored-rule bound does not apply to native requests on a granted host. Rules match in file order: method plus canonical absolute URL, and for an operation rule its exact operation name. A fake wins before live permission. `liveHosts` grants a canonical literal DNS name or IPv4 address across **all HTTP(S) paths and ports**. Wildcards, argument punctuation, noncanonical spellings and IPv6 grants are unsupported. An allowed host is permitted to receive traffic even where a particular rule gives a fake answer. Unmatched traffic is denied; no fallback to real GET or browser networking exists. Profile mode blocks Service Workers. Every WebSocket is closed with code 1008 without contacting a server or latching an HTTP policy fault; HTTP fallback remains possible. The scope covers owned-browser HTTP(S), worker/popup, authored status checks and SendRequest; browser-process background traffic and unrelated non-HTTP mechanisms remain outside it.

A live grant permits submission; it does not override the browser's own CORS or local-network rules or establish delivery. In the pinned Chrome, a fulfilled loopback document has Unknown network address space. Its native script request to a separately granted loopback host is blocked with `LocalNetworkAccessPermissionDenied`; a real document and script on either granted loopback host work. MEGA grants no extra local-network permission. A browser restriction on permitted traffic is not an unmatched-request policy fault: the script must check the effect it needs.

After the first policy fault, every later request decision is denied, including for granted hosts. Page issue order does not establish decision order. An earlier authorized submission is not retroactively undone by a later denial.

Required establishing details carry the profile name, raw source hash and snapshot digest; the latter binds every rule and captured body. Direct mocked GET and SendRequest results identify the configured mock; CheckAnswer reads the established SendRequest answer. Browser request-window labels say configured mock/live: they describe the frozen rule for the observed request, not a native submission receipt. Where an operation rule could decide the request, the label is unattributed unless the window read its body. An expectRequest row with body fields reads the body of its one answered match in a closed window, through the same bounded strict UTF-8 decode as route matching; when that body names an operation by the rule above, the label names that exact rule as the frozen configuration for the observation. Where an operation rule could decide the request, a window without body fields, an ambiguous, empty or unclosed window, and a body that is unreadable or names no operation stay unattributed. A rule without an operation name that comes first in file order decides without the body, so its label still names it. A status observed despite a denied configuration is disclosed as that contradiction. A closed policy fault makes the normal-end lifecycle fact Failed with its exact session; an unestablished closure cannot qualify success. The offending method/address is best-effort diagnostics with explicit collection standing, not the failure's sole basis. Earlier primary failures retain authority. Every submitted SDK/native operation keeps its existing owner through release and retirement.

A status check with no observed status retains no per-rule profile detail. After a route decision, its provider code distinguishes an unobserved fake answer, a denial or the live path. An origin refusal or missing driver happens before that decision and establishes no route. The establishing row identifies the frozen profile; configuration alone never proves a response or backend was observed.

The pinned SDK can answer a browser-generated CORS preflight internally. An OPTIONS rule addresses a page-authored OPTIONS request; it does not claim to observe every transport preflight. Real header, cookie and cross-origin behavior remains part of the native integration proof.

