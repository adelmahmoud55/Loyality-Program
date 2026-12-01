# Handoff Notes

## Key Decisions

- **Proportionate architecture:** Single API project using ASP.NET Core Controllers (`AwardsController`, `WalletsController`), simple request/response models, and one Singleton `LoyaltyStore` class. Uses classic `Program` / `Main` structure and synchronous methods with no database, repositories, or extra layers.
- **Idempotency and concurrency:** `LoyaltyStore` keeps two case-sensitive dictionaries: wallets (`W100 = 100`, `W200 = 50` on startup) and awards keyed by `(sourceId, externalTransactionId)`. A single `lock (_gate)` wraps the full award check-and-update flow as well as wallet reads so concurrent requests cannot race or read partial updates.
- **Error precedence (`400 -> 404 -> 200/409 -> 201`):** Input validation runs first through `[ApiController]` and Data Annotations. Inside the lock, wallet existence is checked before award identity (`404` before `409`) so a typo in `walletId` never uses up the transaction ID.
- **Consistent JSON errors and strict numbers:** `404` and `409` responses use `Problem(...)` so every error returns a JSON ProblemDetails object. `JsonNumberHandling.Strict` is configured on `AddControllers()` so string values like `"25"` are rejected with `400` instead of being automatically converted to an integer.

## Checks Run

- `dotnet build` passed with 0 warnings and 0 errors.
- `dotnet test` passed all 42 xUnit integration tests using a fresh `WebApplicationFactory<Program>` per test (`AwardsApiTests`, `ValidationTests`, `ConcurrencyTests`), covering seeded wallet lookups, `201` creation, `200` retries, `409` conflicts, `404` unknown wallet and retry reuse, `404`-before-`409` precedence, case sensitivity, `400` validation edge cases (including `"25"`, `25.5`, `25.0`, and malformed/non-object JSON), and `Task.WhenAll` concurrency races.
- Manual HTTP verification against the running API (`GET /wallets/W100` and `POST /awards` across `201`, `200`, `409`, `404`, and `400`).

## Limitations

- In-memory storage in a single process only; restarting resets all data.
- Running multiple instances would require a shared database with a unique constraint on `(sourceId, externalTransactionId)` and a single transaction for inserting the award and updating the wallet balance.
- Authentication, persistence, redemption, cancellation, and point expiry are out of scope.

## Time Spent

- Reading requirements and planning: ~40 minutes.
- Implementing the API and writing/running tests: ~70 minutes.
- Manual checks and documentation (`README.md`, `HANDOFF.md`): ~10 minutes.
- Total: ~2 hours.
