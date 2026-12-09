# Project Structure

GamesFinder Orchestrator is the backend part of GamesFinder (the frontend lives in a separate repository). It is a monorepo with two parts:

- `src/` — ASP.NET Core (.NET 10) backend: REST API with JWT auth, scrape task publishing, result consumption, MongoDB access; plus the Ingestor, a .NET worker that fills the Steam catalog.
- `workers/` — TypeScript (Node, ESM) scrapers that execute tasks received from RabbitMQ.

Ideas for later work are collected in [ROADMAP.md](ROADMAP.md) (no dates).

Currently the system is operated through Swagger, which is also the interface used by the frontend.

## Data flow

```
Swagger / frontend ──HTTP──► Controller ──► *Service (ApplicationServices)
                                              │ splits IDs into batches, creates ScrapeTask
                                              ▼
                             PublisherFactory → WorkerPublisher → RabbitMqPublisher
                                              │ queue *-requests (task JSON)
                                              ▼
                             Worker (TS) ── scrapes ──► Redis: RPUSH <RedisResultKey>[...]
                                              │ queue *-results: { taskId, redisResultKey }
                                              ▼
                             Consumer (BackgroundService) ── reads Redis ──► MongoDB, deletes key, ack
```

Key points:
- Result queues carry only a **notification**; the payload is stored in Redis.
- Workers call the backend over HTTP while scraping (`workers/src/backendUtils.ts`) to check whether a game or offer exists and to fetch the Id of a stored game, so the backend must be running.
- `TaskRedisKeyPrefix` in the services is a property that generates a **new GUID on every access**, so every published batch gets its own Redis key.

## Backend (`src/GamesFinder.Orchestrator.*`)

Project references: `API → all other projects except Ingestor and Tests`; `Ingestor → Domain, Publisher`; `Tests → Ingestor, Services`; `Services → Domain, Publisher`; `Consumers → Domain, Publisher`; `Repositories → Domain`; `Utils → Domain`. `Domain` depends only on `MongoDB.Bson`.

| Project | Contents |
|---|---|
| **API** | `Program.cs` — DI, JWT, CORS, Swagger, consumers registered as hosted services. `Authorization/UserRoles` — role names as the Identity Server writes them into the token (`ADMIN`, `MANAGER`; role checks are case-sensitive). Controllers plus request/response contracts in `Controllers/Contracts/{Steam,InstantGaming,UserData,Games,GameOffers}`. |
| **Domain** | Entities (`Entity`, `Game`, `GameOffer`, `Price`, `GameOfferPriceRecord`, `UserData`), tasks (`ScrapeTask`, `SteamScrapeTask`, `InstantGamingScrapeTask`, `Ingestor/` — `IngestorTask` with `IngestorRefreshAppsTask` and `IngestorSyncDeltaTask`), Ingestor data in `Classes/Ingestor/` (`IngestorChanges`, `UnavailableSteamApp`, `IngestorRedisKeys`, `IngestorTaskLimits` — options of the `IngestorTaskLimits` configuration section shared by the API and the Ingestor, `IngestorState`), enums (`ECurrency`, `EIngestorTaskType`, `EVendor`, `EActivationPlatform`, `EDevice`, `ERegion`, `ESort`, `EPriceCompare`, `EWishlistSyncStatus`), `PaginationFilterDto`, options (`SteamOptions`, `WorkersOptions`, `CacheOptions`), all interfaces. |
| **Publisher** | `PublisherFactory` (maps task type → queue), `WorkerPublisher<T>`, `RabbitMQ/` (config, publisher; a channel per publish, closed after it), `Redis/` (`RedisConfig`, `RedisCacheDB` — Newtonsoft.Json wrapper, `ListPushAsync` writes lists the way `ListRangeAsync` reads them). `MessagingServiceCollectionExtensions.AddMessaging` registers RabbitMQ and Redis for the API and the Ingestor (sections `RabbitMQ`, `Redis`; the three `RabbitMQ:Ingestor*Queue` settings are required). |
| **Consumers** | `Consumer<TResult>` base class: declares its results queue (durable, like the publishers), consumes it, loads items from Redis, calls `SaveToDatabaseAsync`, deletes the key, acks (nack with requeue on error). `SteamWorkerConsumer` reads `<key>:games` and `<key>:offers`; `InstantGamingWorkersConsumer` reads `<key>` (list of `GameOffer`); `IngestorResultsConsumer` reads `<key>:games` (games with the Steam offer in `Offers`) and `<key>:unavailable` and saves through `IScrapeResultsService`; `IngestorChangesConsumer` reads one `IngestorChanges` from `<key>` and passes it to `IIngestorService.ApplyChangesAsync`. |
| **Repositories** | `Repository<T>` — generic CRUD over `IMongoCollection`. Collections: `games`, `game_offers`, `game_offer_price_history`, `users_data`. `IngestorStateRepository` — `ingestor_state`, one document with the Steam sync cursor (`steam_change_number`, never moves back). `FilteredRepository` — read-only queries across `games` and `game_offers` (filters, sorting and paging by offer prices). `MongoIndexInitializer` — hosted service, the single place where indexes of all collections are defined; created on startup, registered before the consumers. `MongoDBSettings`. |
| **Services** | `ApplicationServices/` — `VendorsService<T>` (base), `SteamService`, `InstantGamingService`: task publishing; `IngestorService` — splits app ids into `IngestorRefreshAppsTask` batches of `IngestorTaskLimits:AppsPerTask` (200), publishes `IngestorSyncDeltaTask` from the stored cursor, and for a delta result requests the changed apps and then stores the new cursor (a full sync is not implemented: the cursor stays and a warning is logged). `DomainServices/` — `GamesWithOffersService` (games joined with offers, paging and filters), `ScrapeResultsService` (stores worker results: matches games to stored ones by Steam id, merges prices by currency, records price changes, marks offers a vendor no longer has as unavailable), `Service<T,R>` (generic repository wrapper, currently unused). |
| **Utils** | `Annotations/MinimumInstantGamingId` — validation attribute (currently checks only that the value is an int). |
| **Ingestor** | Separate worker process (Worker SDK) that fills the Steam catalog, recreated from the former GamesFinderCatalogIngestor repository. `Messaging/IngestorRequestsConsumer` takes tasks from `ingestor-requests` one at a time (prefetch 1), acks after the results are handed over; an invalid task is dropped, a failed one is requeued once and dropped when it fails again (no dead-letter queue yet). `Tasks/` — `IngestorTaskParser` (reads the task by `TaskType`, validates it), `IngestorTaskProcessor` (refresh: Steam → `SteamAppMapper` → results; sync delta: PICS changes since the cursor, or only the current change number when there is no cursor). `Messaging/RedisIngestorResultSink` writes the results to Redis (`IngestorRedisKeys`) and announces them in `ingestor-results` / `ingestor-changes`. `Steam/SteamSession` keeps one Steam session across tasks, reconnects after a failure and closes it after `Ingestor:SteamSessionIdleTimeout`. `Steam/` — `SteamCatalogClient` (anonymous SteamKit2 session for PICS changes and app types; public Steam Web API `IStoreBrowseService/GetItems` for store data and EUR/USD prices, `IStoreService/GetTagList` for tag names), `SteamGenreTable` (genre names from `Assets/steam-genres.csv`), `SteamAppMapper` (a game or DLC becomes a `Game` with a new Id and its Steam offer in `Offers`: initial prices go to `Game.InitialPrices`, final prices to the offer, platform Steam, region Global, Windows → `PC`; free apps cost 0; apps without public data are `Unavailable`, other app types are `Skipped`). `Options/IngestorOptions` — section `Ingestor` (including the Steam Web API base URL and method paths, the store and store image base URLs in `Ingestor:Endpoints`), values in `appsettings.json` of the project (kept in git, no secrets; environment variables such as `Ingestor__RequestDelay` override them), checked on startup by `IngestorOptionsValidator`. The largest accepted refresh task is `IngestorTaskLimits:AppsPerTask` (keep it equal to the API value). The worker does not access MongoDB. |

### Endpoints (`api/[controller]`)

- **Steam**: `POST scrap` (roles `ADMIN`, `MANAGER`).
- **Game**: `HEAD /` — game existence check by exactly one of `id`, `steamId`, `name` (`CheckGameExistsRequest`; 200 exists, 404 not found, 400 invalid query; no body); `GET getGameIds` — `{id, steamId}` of a stored game by exactly one of `steamId`, `name` (`GetGameIdsRequest`; by name: the stored game whose `normalized_name` equals a whole-word sequence of the given name, longest match wins, then base games over DLCs; the `HEAD` name check uses the same rule; 404 when not found); `GET tags` — all distinct tags of stored games (`distinct` over `store_metadata.tags`), sorted, cached in `IMemoryCache` for `Cache:TagsMinutes` (default 60); `searchByName` — quick search for name suggestions (case-insensitive partial name match, `limit` up to 50, default 10, no filters or paging, games without offers); `getCatalogPage` — catalog page (`currency` is required: prices are compared and filtered only among offers in that currency, no conversion by design; optional partial name match — omitted or blank `name` gives the start page — combined with `GamesFilter` and `currency`, paged; the offer conditions of `GamesFilter` (`vendor`, `activationPlatforms`, `devices` — any of, `regions` — Global and Unknown offers always match) are built once in `GameOfferFilters` and apply to the same offers that give the price, so the price filter, the price sort and the shown lowest price all come from matching offers; each item is a `CatalogGame`: game, lowest price and `AvailableVendors` — vendors with an available offer, fetched for the whole page in one query; without offers).
- **GameOffer**: `HEAD exists` — whether an offer of the vendor exists, by the offer identity: `vendor` and `vendorId` (the id of the offer in the vendor system), both required (`GameOfferLookupRequest`; a game id is not accepted, since a game can have several offers of one vendor; 200 exists, 404 not found, 400 invalid query; no body); `GET getOfferId` — `{id}` of the offer, same query as `exists` (`GameOfferLookupRequest`; 404 when not found); `getGameOffer`, `getGameOffers`, `getLowestPrice`; `getAvailableVendors` — distinct vendors of the game's offers with `available = true` (by game Id, not Steam Id; empty list when there are none); `vendors` — all supported vendors (hardcoded).
- **InstantGaming**: `POST scrapIds`, `scrapRange`, `scrapUpTo` (roles `ADMIN`, `MANAGER`).
- **Ingestor** (roles `ADMIN`, `MANAGER`): `POST refreshApps` — body `{ appIds }`, 1 to `IngestorTaskLimits:AppsPerRequest` (100 000) Steam app ids (1 to `uint.MaxValue`), duplicates ignored; split into tasks of `IngestorTaskLimits:AppsPerTask` (200); both limits come from `appsettings.json` of the API (kept in git, no secrets; overridden by environment variables such as `IngestorTaskLimits__AppsPerTask`); 202 with `{ appCount, taskCount }`. `POST syncDelta` — publishes a delta sync from the stored cursor; 202 with `{ sinceChangeNumber }` (null: no cursor yet, the sync only stores the current change number). Both only publish tasks; progress is visible in RabbitMQ and the logs.
- **UserData** (whole controller `[Authorize]`, user Id taken from the `sub` claim, which JwtBearer maps to `ClaimTypes.NameIdentifier`): `GET userData` (returns defaults when no document exists), `PUT preferences`, `POST`/`DELETE hiddenGames/{steamAppId}`, `DELETE steamAccount` (unlink), `DELETE userData` (full removal). Steam linking and scheduled wishlist sync are not implemented yet.

GET endpoints without `[Authorize]` are used by the workers. With `Security:RequireJWT=true` a fallback policy requires authentication for them too, and the workers do not send a token.

### Data model

- `Game` — Steam-centric record (`steam_id` — the game identity, indexed; SteamSpy metadata in `store_metadata`, `initial_prices` — base Steam prices, one per currency, merged on save like offer prices). `Offers` is `[BsonIgnore]` and is loaded from `game_offers` by `game_id`. `normalized_name` (indexed) is derived from `name` by `GameNameNormalizer` (lowercase words, punctuation removed) on every write; the index is created on API startup by `MongoIndexInitializer`. Documents written before the field existed are not backfilled.
- `GameOffer` — a single vendor's offer: `vendor`, `vendors_game_id`, `available`, `prices` (current price per currency: `currency`, `amount`, `updated_at` — the scrape time set by the worker), `activation_platform`, `devices` (empty when unknown), `activation_region` (coarse regions, `Unknown` by default). Identity is `(vendor, vendors_game_id)` (unique index): a game can have several offers of one vendor. `ScrapeResultsService` resolves the stored offer by this pair, keeps its Id and merges the scraped prices into the stored ones, since a worker scrapes one currency at a time.
- `game_offer_price_history` — `GameOfferPriceRecord` (`offer_id`, `currency`, `amount`, `available`, `observed_at`), written only when a price is new or its amount or the offer availability changed. It is written before the offer; the unique index `(offer_id, currency, observed_at)` makes a retried consumer message idempotent without transactions.
- `UserData` — project-specific user data; `Id` is the `sub` from the Identity Server (identity, email and roles are not stored here). Holds the linked `steam_id64`, the synced Steam wishlist (`steam_wishlist`, overwritten on every sync), user-hidden games (`hidden_steam_ids`, survive a sync), sync status and preferences (currency, region). `UserDataRepository` changes it through partial upserts so a sync does not overwrite user edits; bulk operations are disabled in `IUserDataRepository`.
- Ids are `Guid`s stored as strings in MongoDB; all enums are stored as strings; amounts are stored as `Decimal128`.
- A saved game keeps the Id of the stored game with the same `steam_id`; its nested offers get that Id as `game_id` (the TS Steam worker still looks the Id up over HTTP, the Ingestor sends new Ids). Workers generate new Ids (uuid v4) for offers; the backend keeps the Id of a stored offer with the same `(vendor, vendors_game_id)`. Consumers upsert by Id.
- Workers stamp every price with the scrape time (`updatedAt`, ISO 8601), which becomes `observed_at` of the price history.

### Configuration

`appsettings.{Development,Production}.json` (not in git) and `.env` in the repository root (not in git; used by docker-compose, the workers and the Dockerfile). Sections: `MongoDb`, `Security` (JWT*, RequireJWT, CORS), `SteamApi`, `Workers`, `RabbitMQ`, `Redis`, `Cache` (`TagsMinutes`). In environment variables `__` maps to `:`. `.env.local` (not in git) holds overrides for running the workers outside Docker (see README). Settings without secrets are in `appsettings.json` of the API (`IngestorTaskLimits`) and of the Ingestor (`IngestorTaskLimits:AppsPerTask`, `Ingestor`), kept in git; the Ingestor takes `RabbitMQ` and `Redis` from `.env` in the container, or from its own `appsettings.Development.json` (not in git) when run locally.

## Workers (`workers/src`)

Each worker is a separate process: `npm run steam` / `npm run instantgaming` (in dev `*:watch` via nodemon over `dist/`). Build with `npm run build` (tsc → `dist/`). Channels use `prefetch(1)`.

- `utils/config.ts` — env config, Redis and RabbitMQ connections (top-level await).
- `utils/orchestratorListener.ts` — queue assertion and consumption.
- `utils/taskParser.ts` + `utils/types/entities/tasks.ts` — task normalization; accepts both PascalCase (from .NET) and camelCase.
- `utils/offerFetcher.ts` — `fetchJson`, `fetchHTML` (node-fetch, proxy via `HttpsProxyAgent`, timeout via `AbortSignal`), `parseHtmlToDocument` (jsdom). Both fetchers throw:
  - `HttpStatusError` — HTTP error status, or transport failure mapped by `FetchFailureStatus` (504 timeout, 503 network error). Retried by the workers (429 triggers the cooldown).
  - `WrongDataError` — response received but its content is invalid (malformed JSON, blank HTML, wrong platform, game not resolved). Not retried.
- `steam/gameFetcher.ts` also throws `SkippedError` when there is nothing to create or update.
- `backendUtils.ts` — HTTP helpers for backend lookups.
- `utils/rejectFailedTask.ts` — failure policy shared by both workers: a task that throws (processing, Redis write) is nacked, requeued on the first failure and dropped with an error log when it fails again after redelivery (`fields.redelivered`). No dead-letter queue yet. The Steam worker clears the task Redis keys before processing, so a redelivered task does not duplicate batches of the failed attempt.
- `utils/types/` — TypeScript mirrors of domain entities and enums (`Price`, `eActivationPlatform`, `eDevice`, `eRegion`) and type guards (`isGame`, `isGameOffer`, `isPrice`). `eSteamStorefront` is the `cc` parameter of the Steam API, not an activation region.

### Steam (`steam/`)

- `steamWorker.ts` — splits a task into batches of `maxRequests` (200); writes results to `<key>:games` and `<key>:offers`.
- `processSteamWorkerTask.ts` — processes IDs, then retries failed ones once; on HTTP 429 waits `cooldownMs` (5 min) and retries.
- `gameFetcher.ts` — `store.steampowered.com/api/appdetails`. Returns a `Game` (with a nested offer) when the game must be created or updated, otherwise only a `GameOffer`. The offer price comes from `price_overview.final`, the game initial price from `price_overview.initial` (no prices for free and unreleased games); devices from `platforms`; activation platform is Steam and region is Global.
- `gameMetadataFetcher.ts` — SteamSpy (tags, genres, reviews). **At most one request per second; proxies are blocked.** A metadata failure fails the whole game fetch so games are stored with complete data; a SteamSpy 429 triggers the same cooldown as the Steam API (assumption: its cooldown is shorter than Steam's).
- Steam Store API limit: 200 requests, then a 5-minute cooldown.

### InstantGaming (`instantGaming/`)

- No public API: HTML pages `instant-gaming.com/<id>-/?currency=…` are scraped (allowed by robots.txt). The catalog is about 200k IDs.
- Activation platform comes from the class of the platform link `.subinfos a.platform-container` (`steam`, `ubisoft-connect`, `microsoft-store`, ...); unknown classes give `Other` and are logged.
- Devices come from the title segments after the name (`Watch Dogs 2 - PC (Ubisoft Connect)`) and from the category of the platform link URL (`/en/pc/steam/`; PC only, console categories do not name the generation). Consoles are split by generation (`XboxOne`, `XboxSeriesX`, `XboxSeriesS`, `PlayStation4`, `PlayStation5`, `NintendoSwitch`); a title without the generation gives no console device. Products without PC are skipped.
- Region: a product without `.countries-list` in the region modal (`#product-about-modal`) is Global; otherwise the region is the suffix of the canonical URL after the platform slug (`...-pc-game-steam-europe/` → Europe; combined regions → Other; no suffix → Unknown).
- Linking an offer to a game: first a Steam ID is extracted from media URLs (`apps/<id>/extras`); otherwise the game is looked up **by title** (text before `-`) via `Game/getGameIds?name=` (404 means not found and the offer is not retried). Matching is by whole words, so it still fails for different spellings (e.g. roman vs arabic numerals), and splitting on `-` cuts names like "Half-Life 2".
- Price comes from `.total`, currency from the price symbol, out-of-stock from `.noStock`.
- docker-compose runs 5 replicas. Batch size is `ceil(count / Workers:InstantGamingWorkerCount)` or `Workers:InstantGamingOverrideBatchSize`.

## Infrastructure

- Dev: `docker-compose.Development.yml` starts rabbitmq, redis, steam-worker, instantgaming-worker (×5), ingestor and gamesfinder-api (`dotnet watch`, port 8082→8080). The `shared-network` network is external. Production (`docker-compose.Production.yml`) starts the same services from images built without host mounts.
- `ingestor` (both compose files): image from `src/GamesFinder.Orchestrator.Ingestor/Dockerfile` (build context: the repository root; copies only Domain, Publisher and Ingestor; runtime image `dotnet/runtime`), no hot reload, `restart: unless-stopped`, memory limit 512M, settings from `.env` (`RabbitMQ`, `Redis`) and its `appsettings.json`.
- `.dockerignore` keeps `bin/`, `obj/`, `.git/` and `workers/` out of the build context of the .NET images.
- **MongoDB is not part of compose**; it is reached via `MongoDb:ConnectionString`.
- RabbitMQ queues: `steam-requests`, `steam-results`, `instantGaming-requests`, `instantGaming-results` (`definitions.json`, not in git); `ingestor-requests`, `ingestor-results`, `ingestor-changes` (names from `RabbitMQ:Ingestor*Queue`, declared durable by the API and the Ingestor).

## Tests

- Backend: xUnit project `src/GamesFinder.Orchestrator.Tests` (`dotnet test`, NSubstitute for mocks): `Ingestor/` (Steam store item JSON, `SteamAppMapper`, `IngestorTaskParser`, `IngestorTaskProcessor` with the Steam session reuse), `Services/` (`ScrapeResultsService`, `IngestorService`). No test touches the network or MongoDB.
- Workers: Vitest (`npm test`, `npm run test:watch` in `workers/`). Config in `workers/vitest.config.ts`; tests live in `workers/tests/` and are not compiled by `tsc`.
  - `tests/setup.ts` replaces `utils/config.js` (it connects to RabbitMQ/Redis on import) with `tests/mocks/config.ts` and silences the logger via `tests/mocks/logger.ts`. No test touches the network.
  - `tests/fixtures/instantGamingHtml.ts` builds InstantGaming product pages for jsdom.
  - `tests/instantGaming/` covers the helpers, game linking, the offer fetcher, the retry logic (fake timers) and the queue message handler. `tests/steam/` covers the Steam queue message handler and the price and device mapping of the game fetcher. Tests named "(current behavior)" pin known bugs that are marked with `FIXME` in the source.

## Known issues

- `Game/getCatalogPage` has no upper bound on `pageSize`, and neither it nor `Game/searchByName` has a minimum query length. Both use an unanchored case-insensitive regex (collection scan); `getCatalogPage` runs it twice (count + page) inside the `FilteredRepository` aggregation. Limits have to be chosen after measuring response time and load on production-sized data.
- Prices are keyed by currency only. Steam prices of one currency may differ between storefront regions (e.g. USD in the US and in Latin America), so a storefront region has to be added to `Price` once such regions are scraped.
- The InstantGaming region is read from the canonical URL slug; only `europe` is confirmed on real pages, and a localized canonical URL may break the mapping. The country list of the region modal is rendered on the client and is not available to the scraper.
- The Ingestor reads store data from `IStoreBrowseService/GetItems`, which returns no `short_description` for some apps (e.g. Portal, app 400), so such games are stored without a description, although the `appdetails` API used by the TS Steam worker has one. Planned fix: correct such anomalies manually through the frontend.

## Conventions

- C#: 2-space indentation (tabs in some files), file-scoped namespaces, emoji log prefixes (`💥`, `⚠️`, `✅`).
- Branches: work happens in `dev`; pull requests target `main`.
