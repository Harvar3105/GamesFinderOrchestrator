# Roadmap

Ideas for later work, without dates or priorities. Code-level details are marked with `TODO:` / `FIXME:` in the sources.

## Ingestor

### Operations

- **Task status tracking.** Store the status, progress and history of Ingestor tasks (queued, running, done, failed; app counts) and expose them in the API. Now only RabbitMQ (queue length) and the logs show them.
- **Scheduled delta sync.** Publish `syncDelta` on a schedule instead of by hand.
- **Full sync.** When Steam reports that the stored change number is too old, request the whole app list (e.g. `IStoreService/GetAppList` with `SteamApi:Key`) instead of only logging a warning.
- **Dead-letter queue.** Move dropped tasks (invalid, or failed twice) to a dead-letter queue instead of losing them; the same for the TS workers.
- **Single-instance guard.** Make sure that only one Ingestor works with Steam at a time (several instances would multiply the request rate).
- **Dev hot reload.** Run the Ingestor with `dotnet watch` in the dev compose; it needs its own build output, because the API container builds the shared projects in the same mounted `src/`.

### Data

- **Unique `steam_id` index** on `games`, once the stored data has no duplicates.
- **Store the Steam change number** of every app, to skip apps that did not change.
- **Storefront region on prices.** Steam prices of one currency differ between storefront regions; add the region to `Price` before scraping more regions.
- **Configurable store countries.** The euro and dollar store countries are fixed settings now (`Ingestor:EurCountryCode`, `Ingestor:UsdCountryCode`); derive them from a list of wanted currencies.
- **Genre names from Steam** instead of `Assets/steam-genres.csv`.
- **Missing descriptions.** `IStoreBrowseService/GetItems` returns no short description for some apps (e.g. Portal); correct such games manually through the frontend.

### Cleanup

- Remove the TS Steam worker once the Ingestor replaces it (separate branch).

## Messaging

- **Retry limit in `Consumer<T>`.** The base consumer requeues a failed result forever; drop or dead-letter it after a retry, like the workers do.
- **Redis key expiry.** Give result keys a TTL, so results of a crashed consumer do not stay in Redis forever.
- **Validate all RabbitMQ and Redis settings on startup**, not only the Ingestor queue names.
- **Reconnect to Redis on startup** (`AbortOnConnectFail = false`) instead of failing the process when Redis is not reachable yet.
