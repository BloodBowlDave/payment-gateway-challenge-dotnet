# Payment Gateway

An ASP.NET Core (.NET 8) API that lets a merchant process a card payment through an acquiring bank and retrieve the details of a payment afterwards. Built for the [Checkout.com payment gateway challenge](https://github.com/cko-recruitment/).

## Design decisions and assumptions

- **Validation uses data annotations.** Each rule is an attribute on `PostPaymentRequest`, and `[ApiController]` returns the `400` before the controller runs. Custom attributes cover rules the built-in ones don't: digits-only strings with a length range, the supported currencies, and the expiry month/year combination.
- **A card is valid until the end of its expiry month.** A card expiring this month is accepted. The check uses UTC. The validator uses a `TimeProvider` from dependency injection when one is registered, so tests can fix the date.
- **Only declined and authorised payments are stored.** If the bank returns `503`, the gateway returns `503` and stores nothing, so the merchant can retry.
- **Card data.** Only the last four digits of the card number are stored or returned. The full card number and CVV are sent to the bank and not kept.
- **Storage is in memory.** The challenge says a real database isn't needed, so payments live in a singleton `PaymentsRepository` and are lost when the API restarts.
- **Status is returned as text.** Payment status is serialised as `"Authorized"`/`"Declined"` rather than the enum's number.

## Testing

`PaymentsControllerTests` runs the API in memory with `WebApplicationFactory` and covers:

- retrieving a payment, and `404` for an unknown id;
- the authorised, declined and bank-unavailable flows, using the simulator's card-number rules (ending in an odd digit is authorised, even is declined, `0` is unavailable);
- the exact request sent to the bank, recorded by a message handler on the bank's `HttpClient`;
- that status is returned as text;
- every validation rule, each breaking one field of an otherwise valid request.

The flow tests call the real bank simulator, so `docker-compose up -d` must be running first.

## Known limitations

- `PaymentsRepository` uses a plain `List`, which isn't safe for concurrent requests. A `ConcurrentDictionary` keyed by id would fix that.
- If the bank can't be reached, times out, or returns an unexpected status, the API returns `500` rather than `503`. There is no timeout or retry policy on the bank `HttpClient`.
- The bank's address (`http://localhost:8080/`) is hard-coded in `Program.cs` rather than read from configuration.
- The authorised-payment test uses a fixed expiry of 06/2027 and will fail from July 2027.
- There is no authentication, idempotency key or logging.
