# eShopOnWeb Subscribe — Maxio Integration: Testing Guide

This integration adds recurring subscription billing (Maxio Advanced Billing) to eShopOnWeb as a
first-class domain feature. All provider access goes over **HTTP only** (no SDK) through a single
Infrastructure class, `MaxioBillingClient`, behind the ApplicationCore `IBillingClient` seam.

## 0. Prerequisites (this machine)

- Only the **.NET 10 SDK** is installed; the projects target `net8.0`. `global.json` uses
  `rollForward: latestMajor`, and all commands below export `DOTNET_ROLL_FORWARD=Major` so the
  net8.0 apps build and run on the .NET 10 runtime.
- **No SQL LocalDB** here — run with `UseOnlyInMemoryDatabase=true`.
- The ASP.NET Core **dev cert** must be trusted: `dotnet dev-certs https --check` (use
  `--trust` once if needed).

## 1. Configuration & secrets (already set)

The Maxio config lives in **.NET user-secrets** for both `src/Web` and `src/PublicApi` (never in
`appsettings.json`, never committed — `git grep` for the key returns nothing). To (re)set:

```bash
cd src/PublicApi        # repeat for src/Web
dotnet user-secrets set "Maxio:ApiKey"                 "<key>"          # secret
dotnet user-secrets set "Maxio:Subdomain"              "apimatic-hackathon"
dotnet user-secrets set "Maxio:Environment"            "US"
dotnet user-secrets set "Maxio:BaseUrl"                ""               # empty = derive from subdomain
dotnet user-secrets set "Maxio:ProductFamilyHandle"    "eshop-subscribe"
dotnet user-secrets set "Maxio:ProductFamilyId"        "3008866"
dotnet user-secrets set "Maxio:DefaultProductHandle"   "eshop-pro"
dotnet user-secrets set "Maxio:DefaultProductId"       "7111477"
dotnet user-secrets set "Maxio:AlternateProductHandle" "basic-plan"
dotnet user-secrets set "Maxio:AlternateProductId"     "7111478"
dotnet user-secrets set "Maxio:MeteredComponentHandle" "api-call"
dotnet user-secrets set "Maxio:MeteredComponentId"     "3033795"
```

**Configurable target server (§2.3):** `Maxio:BaseUrl` wins verbatim when set (prod / dev / a local
mock at e.g. `http://localhost:8080`); when empty the host is derived as
`https://{Subdomain}.chargify.com`. Override per environment with `Maxio__BaseUrl` — no code change.

## 2. Build & unit tests

```bash
export DOTNET_ROLL_FORWARD=Major
dotnet build eShopOnWeb.sln
dotnet test tests/UnitTests/UnitTests.csproj          # 56 pass, incl. ResolveBaseUrl + service rules
```

## 3. UC0 — verify/seed the sandbox (operator tooling)

Idempotent verify-or-create of the product family, both plans, and the metered component:

```bash
export DOTNET_ROLL_FORWARD=Major
dotnet run --project src/SubscriptionsSeed
# prints: family 3008866, eshop-pro 7111477 ($299), basic-plan 7111478 ($29), api-call 3033795 (metered)
```

## 4. Test via the PublicApi (JWT) — UC1–UC4 programmatic surface

Start the API (in-memory DB, .NET 10 runtime):

```bash
export DOTNET_ROLL_FORWARD=Major UseOnlyInMemoryDatabase=true ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS="https://localhost:5099;http://localhost:5098"
dotnet run --project src/PublicApi --no-launch-profile
```

Get tokens (seeded users, password `Pass@word1`):

```bash
B=https://localhost:5099
DEMO=$(curl -sk -X POST $B/api/authenticate -H "Content-Type: application/json" \
  -d '{"username":"demouser@microsoft.com","password":"Pass@word1"}' | jq -r .token)
ADMIN=$(curl -sk -X POST $B/api/authenticate -H "Content-Type: application/json" \
  -d '{"username":"admin@microsoft.com","password":"Pass@word1"}' | jq -r .token)
```

| UC | Call | Expected |
|----|------|----------|
| UC1 list plans | `curl -sk $B/api/subscription-plans` | Basic $29, Pro $299 |
| UC1 subscribe | `curl -sk -X POST $B/api/subscriptions -H "Authorization: Bearer $DEMO" -H "Content-Type: application/json" -d '{"planHandle":"eshop-pro"}'` | active subscription; a 2nd call returns the **same** (idempotent) |
| UC1 my subs | `curl -sk $B/api/subscriptions -H "Authorization: Bearer $DEMO"` | list including the active one |
| UC2 usage (admin) | `curl -sk -X POST $B/api/subscriptions/{id}/usage -H "Authorization: Bearer $ADMIN" -H "Content-Type: application/json" -d '{"quantity":5,"memo":"demo"}'` | `periodToDateTotal` returned |
| UC2 guards | same as `$DEMO` → **403**; `quantity:0` → **400** | |
| UC3 preview | `curl -sk -X POST $B/api/subscriptions/{id}/plan-change/preview -H "Authorization: Bearer $DEMO" -H "Content-Type: application/json" -d '{"targetPlanHandle":"eshop-pro","timing":"Immediate"}'` | prorated amounts + `signature` |
| UC3 commit | POST `.../plan-change` with `{"targetPlanHandle":"eshop-pro","timing":"Immediate","confirmedSignature":"<sig>"}` | plan changes; a bogus signature → **400 stale**; same-plan → **400 no-op** |
| UC4 lifecycle | POST `.../lifecycle` with `{"action":"pause"}` / `"resume"` / `{"action":"cancel","cancelTiming":"EndOfPeriod"}` / `{"action":"cancel","cancelTiming":"Immediate"}` / `{"action":"reactivate"}` | state transitions; illegal transitions → **400** with legal-state message |

Swagger UI is at `https://localhost:5099/swagger`.

## 5. Test via the Web storefront (cookie) — UC1 hero + management

```bash
export DOTNET_ROLL_FORWARD=Major UseOnlyInMemoryDatabase=true ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS="https://localhost:5001;http://localhost:5000"
dotnet run --project src/Web --no-launch-profile
```

1. Browse to `https://localhost:5001`, **log in** as `demouser@microsoft.com` / `Pass@word1`.
2. Top-right menu → **Plans** (`/Subscriptions/Plans`) → **Subscribe** to a plan (UC1).
3. Menu → **My subscriptions** (`/Subscriptions/Mine`):
   - **Report usage** (UC2) — records units, shows the running period-to-date total.
   - **Change plan** → **Preview change** → **Confirm change** (UC3, immediate or next-renewal).
   - **Pause / Resume / Cancel at period end / Cancel now / Reactivate** (UC4).
4. **UC2 automatic hook:** add any catalog item to the basket and **check out** (`/Basket/Checkout`).
   Placing the order publishes an in-process `OrderCreated` notification; the handler records **one**
   usage unit against your active subscription (best-effort — checkout never fails if you have no
   active subscription). Confirm in the Web console log:
   `RecordUsageOnOrderCreatedHandler ... recorded 1 usage unit on subscription {id}`.

## 6. Cross-check in Maxio

Log in to the `apimatic-hackathon` Maxio site to see the subscription, its state, plan changes, and
the accrued **API Calls** usage that will appear on the next renewal invoice.

## Notes

- **Eventing** is in-process MediatR only, best-effort (§2.5): `SubscriptionActivated`,
  `SubscriptionPlanChanged`, `SubscriptionStateChanged`, plus the `OrderCreated`→usage hook. An audit
  handler (ApplicationCore) logs every event in both hosts; a Web handler sends a (stubbed)
  confirmation email on activation.
- **Persistence** is stateless (§8): the eShopOnWeb user ↔ Maxio mapping is the customer *reference*
  (the user's email/username), idempotent on the provider side. No new DB entity or migration.
- **Plan-change staleness** is detected on the proration *basis* (target product, timing, recurring
  price), not the by-the-second prorated cents — otherwise every immediate commit would be rejected.
