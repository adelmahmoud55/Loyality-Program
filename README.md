# Loyalty Points API

A .NET 10 ASP.NET Core Web API (Controllers) that credits loyalty points to customer wallets safely under retries and concurrent requests.

For key decisions, verification results, limitations, and time spent, see [HANDOFF.md](./HANDOFF.md).

## Runtime

- **.NET 10** (`net10.0`)

## Quick Start

### Run the API

```bash
dotnet run --project LoyaltyPointsApi
```

By default, the API listens on `http://localhost:5259`.

### Run the Tests

```bash
dotnet test
```

### Reset State

All data is stored in memory inside a single process. To reset to the initial seeded state (`W100 = 100`, `W200 = 50`, no awards), stop the running process (`Ctrl+C`) and start it again with `dotnet run --project LoyaltyPointsApi`.

## Seeded Data

| Wallet ID | Initial Balance |
| --------- | --------------- |
| `W100`    | `100`           |
| `W200`    | `50`            |

No awards exist on startup. All identifiers (`sourceId`, `externalTransactionId`, `walletId`) are case-sensitive.

## Endpoints

### `POST /awards`

Credits points to a wallet using `(sourceId, externalTransactionId)` as the idempotency identity.

**Validation Rules (`400 Bad Request`):**
- `sourceId`, `externalTransactionId`, `walletId`: required, 1 to 64 characters matching `^[A-Za-z0-9_-]{1,64}$`.
- `points`: required integer between `1` and `1000` (quoted strings such as `"25"` and decimals such as `25.5` are rejected).
- Malformed JSON, empty bodies, or non-object JSON payloads return `400` ProblemDetails JSON.

**Status Codes & Error Precedence:**

```text
400 (Validation) -> 404 (Unknown Wallet) -> 200 / 409 (Existing Identity) -> 201 (Created)
```

- **404 takes precedence over 409:** When a request references an unknown wallet and an existing `(sourceId, externalTransactionId)` pair, `404 Not Found` is returned first.
- A `404` response never consumes the `(sourceId, externalTransactionId)` identity, so a corrected retry with a valid wallet succeeds with `201`.
- All error responses (`400`, `404`, `409`) return standard `application/problem+json` ProblemDetails payloads.

#### Sample: Create a New Award (`201 Created`)

```bash
curl -i -X POST http://localhost:5259/awards \
  -H "Content-Type: application/json" \
  -d '{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":25}'
```

Response (`201 Created`):

```json
{
  "awardId": "3f9f6d2c-8b5a-4b88-9c61-2f1f2a77d9e1",
  "sourceId": "POS_A",
  "externalTransactionId": "T1",
  "walletId": "W100",
  "points": 25
}
```

#### Sample: Matching Retry (`200 OK`)

Re-sending the exact same request returns `200 OK` with the original `awardId` and does not add points again.

#### Sample: Conflicting Retry (`409 Conflict`)

Re-sending the same `(sourceId, externalTransactionId)` with a different `walletId` or `points` returns `409 Conflict` ProblemDetails and leaves balances unchanged:

```json
{
  "title": "Award conflict",
  "status": 409,
  "detail": "An award for source 'POS_A' and externalTransactionId 'T1' already exists with different parameters."
}
```

#### Sample: Unknown Wallet (`404 Not Found`)

```bash
curl -i -X POST http://localhost:5259/awards \
  -H "Content-Type: application/json" \
  -d '{"sourceId":"POS_A","externalTransactionId":"T99","walletId":"W999","points":25}'
```

Response (`404 Not Found`):

```json
{
  "title": "Wallet not found",
  "status": 404,
  "detail": "Wallet 'W999' was not found."
}
```

### `GET /wallets/{walletId}`

Returns the current balance of a wallet.

```bash
curl -i http://localhost:5259/wallets/W100
```

Response (`200 OK`):

```json
{
  "walletId": "W100",
  "balance": 125
}
```

Unknown wallets return `404 Not Found` ProblemDetails JSON.

## Project Structure

- `LoyaltyPointsApi.sln`: Solution file
- `LoyaltyPointsApi/`: .NET 10 Web API (`Program.cs`, `Controllers/`, `Models/`, `Storage/LoyaltyStore.cs`)
- `LoyaltyPointsApi.Tests/`: xUnit integration tests using `WebApplicationFactory`
- [HANDOFF.md](./HANDOFF.md): Implementation handoff notes
