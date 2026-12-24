# Roadmap

Ideas for later work, without dates or priorities. Code-level details are marked with `TODO:` / `FIXME:` in the sources.

## Ingestor

### Operations

- **Task status tracking.** Store the status, progress and history of Ingestor tasks (queued, running, done, failed; app counts) and expose them in the API. Now only RabbitMQ (queue length) and the logs show them.
- **Scheduled delta sync.** Publish `syncDelta` on a schedule instead of by hand.
- **Full sync.** When Steam reports that the stored change number is too old, request the whole app list (e.g. `IStoreService/GetAppList`, which needs a Steam Web API key) instead of only logging a warning.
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

## Users and integrations

- **Steam linking.** Link a Steam account through Steam OpenID and create the `SteamIntegration`; a link to an account of another user fails on the unique `(platform, external_user_id)` index.
- **Scheduled wishlist sync.** Fetch the linked wishlists on a schedule (a provider per platform) and pass them to `UserIntegrationService.ApplySyncedWishlistAsync`; pick the stale ones by `wishlist.synced_at`.
- **Match missing games again.** After the Ingestor stores new games, set `game_id` of the wishlist items that wait for them and update the users' wishlists; needs an index on `wishlist.items.external_app_id`.
- **Request missing games from the Ingestor.** Publish `refreshApps` for the Steam app ids of `GET Integrations/missingGames`, so wishlists fill the catalog.
- **Migrate old `UserData` documents.** Convert `hidden_steam_ids` to `hidden_game_ids` and remove `steam_id64`, `steam_wishlist` and the old sync fields, then drop `[BsonIgnoreExtraElements]` from `UserData`.
- **Other platforms.** A new `EIntegrationPlatform` value with its `UserIntegration` subclass (registered in `BsonKnownTypes`) and game matching in `UserIntegrationService`, e.g. through `game_offers` by `(vendor, vendors_game_id)`; games outside Steam need optional `Game.external_ids` and a nullable `steam_id`. Platform credentials (OAuth tokens) need their own protected storage.

## Messaging

- **Retry limit in `Consumer<T>`.** The base consumer requeues a failed result forever; drop or dead-letter it after a retry, like the workers do.
- **Redis key expiry.** Give result keys a TTL, so results of a crashed consumer do not stay in Redis forever.
- **Validate all RabbitMQ and Redis settings on startup**, not only the Ingestor queue names.
- **Reconnect to Redis on startup** (`AbortOnConnectFail = false`) instead of failing the process when Redis is not reachable yet.
