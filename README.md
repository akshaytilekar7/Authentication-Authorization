# Auth POC: OAuth2 and OpenID Connect with Keycloak, Angular, a BFF and .NET APIs

A sandbox that implements **three different ways to authenticate and authorize** against **one shared Keycloak** identity provider. Each approach is in its own folder and runs independently.

> **Part of a set of 4 repos**
> 1. E-Commerce Microservices POC
> 2. Resilience POC
> 3. Saga POC (MassTransit)
> 4. **Auth POC (Keycloak)** (this repo)

---

## Table of contents

- [What this project demonstrates](#what-this-project-demonstrates)
- [The three approaches](#the-three-approaches)
- [Repository structure](#repository-structure)
- [Prerequisites](#prerequisites)
- [Step 1: Start and configure Keycloak](#step-1-start-and-configure-keycloak)
- [Step 2a: Browser to API (Authorization Code + PKCE)](#step-2a-browser-to-api-authorization-code--pkce)
- [Step 2b: Browser to BFF to API (cookie session)](#step-2b-browser-to-bff-to-api-cookie-session)
- [Step 2c: API to API (Client Credentials)](#step-2c-api-to-api-client-credentials)
- [Test matrix](#test-matrix)
- [Role vs scope vs audience](#role-vs-scope-vs-audience)
- [Security design notes](#security-design-notes)
- [Troubleshooting](#troubleshooting)
- [Known gaps](#known-gaps)

---

## What this project demonstrates

| Topic | What is implemented |
|---|---|
| **OAuth2 Authorization Code + PKCE** | An Angular public client logs in at Keycloak and calls the API with a bearer token |
| **Backend-for-Frontend (BFF)** | A confidential client keeps tokens on the server; the browser only holds an `HttpOnly` cookie |
| **Client Credentials** | A background worker calls the API with no human involved |
| **JWT validation** | The API checks signature, issuer, audience and expiry |
| **Authorization policies** | Scope-based, role-based and **resource-ownership** policies (401 vs 403) |
| **Claims normalization** | One `IClaimsTransformation` maps Keycloak claims to internal claims, so the app is not tied to one identity provider |
| **Token refresh** | Silent renew in the SPA, and server-side refresh in the BFF |
| **CSRF protection** | `SameSite=Lax` cookie plus a mandatory custom header on BFF API calls |
| **Open-redirect protection** | The BFF only redirects back to the configured UI origin |
| **Secrets handling** | Client secrets come from .NET user-secrets, never from committed files |

---

## The three approaches

| Folder | Who calls whom | Login done by | Tokens live | Grant |
|---|---|---|---|---|
| `1-Browser-To-Api/` | Angular, then `Demo.Api` | Angular (public client) | In the browser | Authorization Code + PKCE |
| `2-Browser-Bff-Api/` | Angular, then `Demo.Bff` (cookie), then `Demo.Api` | The BFF (confidential client) | **On the server only** | Authorization Code with `client_secret` (+ PKCE) |
| `3-Api-To-Api/` | `Demo.Worker`, then `Demo.Api` | The worker (service identity) | In the worker's memory | Client Credentials |

```mermaid
flowchart LR
    subgraph A [1. Browser to API]
        B1[Angular :4200] -- "Bearer token" --> API1[Demo.Api :5169]
    end
    subgraph B [2. Browser to BFF to API]
        B2[Angular :4200] -- "session cookie" --> BFF[Demo.Bff :5140]
        BFF -- "Bearer token" --> API2[Demo.Api :5130]
    end
    subgraph C [3. API to API]
        W[Demo.Worker] -- "Bearer token<br/>(client credentials)" --> API1
    end
    KC[(Keycloak :8180<br/>realm: ecommerce)]
    B1 -. login .-> KC
    BFF -. login + refresh .-> KC
    W -. token .-> KC
    API1 -. public keys .-> KC
    API2 -. public keys .-> KC
```

### Browser to API (flow)

```mermaid
sequenceDiagram
    participant U as User
    participant A as Angular (:4200)
    participant K as Keycloak (:8180)
    participant API as Demo.Api (:5169)

    U->>A: Click Login
    A->>K: /auth?response_type=code&code_challenge=...&scope=openid case.read case.write
    K->>U: Login page
    U->>K: Credentials (only Keycloak sees them)
    K->>A: Redirect with ?code=...
    A->>K: POST /token (code + code_verifier)
    K->>A: access_token + id_token + refresh_token
    A->>API: GET /whoami (Authorization: Bearer ...)
    API->>API: Validate signature, issuer, audience, expiry
    API->>A: 200 + claims
```

---

## Repository structure

```
.
├── keycloak/
│   └── docker-compose.yml               # Keycloak 26 in dev mode (port 8180) with a named volume
├── 1-Browser-To-Api/
│   ├── Demo.Api/                        # .NET 10 API (JWT validation, policies, /cases, /whoami, /admin/ping)
│   └── web-app/                         # Angular 19 SPA (OIDC login with PKCE)
├── 2-Browser-Bff-Api/
│   ├── Demo.Api/                        # Same API, listening on :5130
│   ├── Demo.Bff/                        # YARP + cookie + OpenID Connect (the BFF), :5140
│   └── web-app/                         # Angular SPA that talks only to the BFF (dev proxy)
└── 3-Api-To-Api/
    └── Demo.Worker/                     # Worker service using client credentials
```

---

## Prerequisites

- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) (LTS) and npm for the Angular apps

---

## Step 1: Start and configure Keycloak

```
cd keycloak
docker compose up -d
```

Open http://localhost:8180 and sign in to the admin console with `admin` / `admin` (sandbox only; the named volume keeps your setup across restarts).

The realm is **not** auto-imported, so create it once:

### 1.1 Realm
Create a realm named **`ecommerce`**.

### 1.2 Realm roles
Create two roles: **`customer`** and **`admin`**.

### 1.3 Users
Create at least two users, set a password for each (turn **Temporary** off), and assign roles:

| User | Role |
|---|---|
| `customer-akshay` | `customer` |
| `admin-staff` | `admin` |

(A third customer user is useful to test the ownership rule.)

### 1.4 Client scopes
Create these client scopes (type **Optional** unless stated):

| Scope | Purpose |
|---|---|
| `case.read` | Permission to read cases |
| `case.write` | Permission to create cases |
| `ec-api-audience` (type **Default**) | Adds `ec-api` to the token's `aud` claim through an **Audience** mapper |

### 1.5 Clients

| Client | Type | Key settings |
|---|---|---|
| `web-client` | **Public** (client authentication off) | Standard flow on. Direct access grants and implicit flow off. Valid redirect URIs `http://localhost:4200/*`. Web origins `http://localhost:4200`. Advanced > PKCE method `S256`. Scopes: `ec-api-audience` as Default, `case.read` and `case.write` as Optional |
| `bff-client` | **Confidential** (client authentication on) | Standard flow on. Valid redirect URI `http://localhost:5140/signin-oidc`. Valid post-logout redirect URI `http://localhost:5140/signout-callback-oidc`. Scopes as above. Copy the **client secret** from the Credentials tab |
| `ec-service-client` | **Confidential**, **service accounts roles on** | Standard flow off. Add `ec-api-audience` and `case.read` as Default scopes so the worker's token can call `/cases`. Copy the **client secret** |

Keep the built-in client scopes (`basic`, `roles`, `profile`, `email`, `web-origins`, `acr`). They add `sub` and `realm_access.roles`.

### 1.6 Check a token
Clients > `web-client` > Client scopes > **Evaluate**, pick a user and generate an access token. It should contain:

| Claim | Expected value |
|---|---|
| `iss` | `http://localhost:8180/realms/ecommerce` |
| `aud` | includes `ec-api` |
| `azp` | `web-client` |
| `realm_access.roles` | contains `customer` (or `admin`) |
| `scope` | `openid case.read case.write profile email` |

---

## Step 2a: Browser to API (Authorization Code + PKCE)

**Terminal 1: API (port 5169)**
```
cd 1-Browser-To-Api\Demo.Api\Demo.Api
dotnet run --launch-profile http
```

**Terminal 2: Angular app (port 4200)**
```
cd 1-Browser-To-Api\web-app\web-app
npm install
npm start
```

Open http://localhost:4200, click **Login**, and sign in as `customer-akshay`. The app then calls the API with the access token. Angular **must** run on `localhost:4200` because Keycloak's redirect URI and web origin for `web-client` are exactly that.

API settings (`appsettings.json`): `Auth:Authority` = `http://localhost:8180/realms/ecommerce`, `Auth:Audience` = `ec-api`, CORS allows `http://localhost:4200`.

**API endpoints**

| Endpoint | Rule |
|---|---|
| `GET /whoami` | Any authenticated user. Returns the token's claims |
| `GET /cases` | Scope `case.read`. Admin sees all cases, other users only their own |
| `GET /cases/{id}` | Scope `case.read` + ownership: `404` if missing, `403` if it belongs to someone else |
| `POST /cases` | Scope `case.write`. The owner is always the caller, never taken from the request body |
| `GET /admin/ping` | Role `admin` |

---

## Step 2b: Browser to BFF to API (cookie session)

Here the browser never sees a token. Keycloak's tokens stay on the server, and the browser only holds an `HttpOnly` session cookie.

**Store the BFF client secret (once):**
```
cd 2-Browser-Bff-Api\Demo.Bff\Demo.Bff
dotnet user-secrets set "Auth:ClientSecret" "<secret of bff-client from Keycloak>"
```

**Start in this order (3 terminals):**

| Project | Run | URL |
|---|---|---|
| `Demo.Api` | `cd 2-Browser-Bff-Api\Demo.Api\Demo.Api` then `dotnet run --launch-profile http` | http://localhost:5130 |
| `Demo.Bff` | `cd 2-Browser-Bff-Api\Demo.Bff\Demo.Bff` then `dotnet run --launch-profile http` | http://localhost:5140 |
| `web-app` | `cd 2-Browser-Bff-Api\web-app` then `npm install` and `npm start` | http://localhost:4200 |

Flow: browser, then `/bff/api/*` (Angular dev proxy, then Demo.Bff), then Demo.Api. The BFF swaps the session cookie for the stored access token before forwarding.

**BFF endpoints**

| Endpoint | What it does |
|---|---|
| `GET /bff/login` | Starts the login (redirects to Keycloak, then back to the UI) |
| `GET /bff/logout` | Clears the cookie and ends the Keycloak session |
| `GET /bff/user` | `200` + claims if logged in, `401` otherwise (the SPA uses this on load) |
| `/bff/api/*` | Proxied to `Demo.Api` with the access token attached. Needs a valid session cookie |

---

## Step 2c: API to API (Client Credentials)

A background worker calls the API using its own identity. It needs the **Browser to API** `Demo.Api` (port 5169) to be running.

**Store the service client secret (once):**
```
cd 3-Api-To-Api\Demo.Worker
dotnet user-secrets set "ServiceAuth:ClientSecret" "<secret of ec-service-client from Keycloak>"
```

**Run the worker:**
```
dotnet run
```
It requests a token, caches it, attaches it to every call through a `DelegatingHandler`, and calls `GET /cases` every 30 seconds. The log shows `GET /cases -> 200`.

**Try the same thing by hand:**
```
curl -X POST http://localhost:8180/realms/ecommerce/protocol/openid-connect/token -d "grant_type=client_credentials&client_id=ec-service-client&client_secret=<secret>"
curl -H "Authorization: Bearer <access_token>" http://localhost:5169/cases
```

---

## Test matrix

Results from the Browser to API sandbox (user vs endpoint):

| User | `/whoami` | `/cases` (scope `case.read`) | `/admin/ping` (role `admin`) |
|---|---|---|---|
| `customer-akshay` | 200 | 200 | **403** |
| `admin-staff` | 200 | 200 | 200 |
| No token or expired token | **401** | 401 | 401 |

Also covered: a customer can read only their own cases (`403` on someone else's case), and an expired access token returns `401` until the refresh logic obtains a new one.

---

## Role vs scope vs audience

| Concept | Answers | Example |
|---|---|---|
| **Role** | What kind of person is this? | `customer`, `admin` |
| **Scope** | What may this **app** do for the user? | `case.read`, `case.write` |
| **Audience** | Which **service** is this token for? | `ec-api` |

The API checks all three: valid signature, `aud` equals `ec-api`, and the right scope or role for the endpoint. **Ownership** ("is this record yours?") is a fourth, per-resource check that scopes and roles cannot express.

**401 vs 403:** `401` means "I don't know who you are" (no token, expired, invalid). `403` means "I know who you are, but you may not do this".

---

## Security design notes

- **Public client = no secret.** The SPA cannot keep a secret, so it uses PKCE. The `code_verifier` never travels in the front-channel redirect, so a stolen `code` cannot be redeemed.
- **Redirect URIs are exact.** Keycloak refuses to send the `code` to any address you did not register, which blocks redirect-based theft.
- **Audience check.** Without it, any valid token from the same realm would work on every API.
- **BFF cookie:** `HttpOnly` (JavaScript cannot read it), `SameSite=Lax`. Plain HTTP is used only because this is a sandbox. Use `Secure` and HTTPS in production.
- **CSRF:** every `/bff/api/*` request must include the header `X-CSRF: 1`. A forged cross-site request cannot add a custom header without a CORS preflight, which the BFF never grants.
- **API calls get 401, not a redirect.** The BFF returns `401` for unauthenticated API calls so the SPA can react, instead of a `302` to the login page.
- **Open-redirect protection:** `/bff/login` only accepts return URLs that start with the configured UI origin.
- **Secrets:** client secrets are set with `dotnet user-secrets`, and committed config files contain none. The `admin` / `admin` Keycloak login is for this local sandbox only.
- **IdP-agnostic app code:** claims are normalized in one class, so switching to Entra ID, Auth0 or Cognito is mostly configuration (authority, audience, scope names) plus that one class.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| Login redirect fails with "Invalid redirect URI" | The URI in Keycloak must match exactly. Angular must run on `http://localhost:4200` |
| API returns `401` for a valid login | Check the token's `aud` contains `ec-api` (Evaluate tab) and that `Auth:Authority` matches the realm URL |
| API returns `403` | The token is valid but lacks the scope or role. Check that `case.read` / `case.write` are assigned to the client and requested by the app |
| BFF login loops or fails | Confirm `bff-client` has the exact redirect URI `http://localhost:5140/signin-oidc` and that the user secret is set |
| Worker gets `401` or `403` | Check `ec-service-client` has service accounts on, the secret is set, and `ec-api-audience` and `case.read` are default scopes |
| Realm is gone after `docker compose down -v` | `-v` deletes the Keycloak volume. Recreate the realm, or avoid `-v` |
| CORS error in the browser | The API allows only `http://localhost:4200`. Check `Cors:AllowedOrigins` |

---

## Known gaps

- Keycloak setup is manual. A realm export (`--import-realm`) would make it reproducible.
- The logout flow has a button but has not been fully verified.
- Refresh token rotation and reuse detection are not tested.
- Plain HTTP and development-mode Keycloak: sandbox only.

---

## Related repositories

- **E-Commerce Microservices POC**: where this auth could protect the API gateway
- **Resilience POC**
- **Saga POC (MassTransit)**
Displaying Auth.txt.
