using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Ingestor.Options;
using Microsoft.Extensions.Options;
using SteamKit2;

namespace GamesFinder.Orchestrator.Ingestor.Steam;

public sealed class SteamCatalogClientFactory(IOptions<IngestorOptions> options, ILogger<SteamCatalogClient> logger)
  : ISteamCatalogClientFactory, IDisposable
{
  private readonly HttpClient _webApiClient = new()
  {
    BaseAddress = options.Value.Endpoints.WebApiBaseUrl,
    Timeout = options.Value.RequestTimeout,
  };

  public async Task<ISteamCatalogClient> ConnectAsync(CancellationToken cancellationToken)
  {
    var client = new SteamCatalogClient(options.Value, _webApiClient, logger);
    try
    {
      await client.ConnectAsync(cancellationToken);
      return client;
    }
    catch
    {
      await client.DisposeAsync();
      throw;
    }
  }

  public void Dispose() => _webApiClient.Dispose();
}

/// <summary>
/// PICS data comes from an anonymous SteamKit2 session. Store data and tag names come from the public Steam Web API:
/// the anonymous session is denied the store services.
/// </summary>
public sealed class SteamCatalogClient : ISteamCatalogClient
{
  private const string StoreLanguage = "english";

  private readonly IngestorOptions _options;
  private readonly HttpClient _webApiClient;
  private readonly ILogger _logger;
  private readonly SteamClient _steamClient;
  private readonly CallbackManager _callbackManager;
  private readonly SteamUser _steamUser;
  private readonly SteamApps _steamApps;
  private readonly List<IDisposable> _callbackSubscriptions = [];
  private readonly CancellationTokenSource _callbackLoopCancellation = new();
  private readonly TaskCompletionSource<bool> _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
  private readonly TaskCompletionSource<SteamUser.LoggedOnCallback> _loggedOn = new(TaskCreationOptions.RunContinuationsAsynchronously);
  private Task _callbackLoop = Task.CompletedTask;
  private volatile bool _disconnected;
  private IReadOnlyDictionary<uint, string>? _tagNames;

  internal SteamCatalogClient(IngestorOptions options, HttpClient webApiClient, ILogger logger)
  {
    _options = options;
    _webApiClient = webApiClient;
    _logger = logger;
    _steamClient = new SteamClient(SteamConfiguration.Create(builder => builder.WithConnectionTimeout(options.ConnectTimeout)));
    _callbackManager = new CallbackManager(_steamClient);
    _steamUser = _steamClient.GetRequiredHandler<SteamUser>();
    _steamApps = _steamClient.GetRequiredHandler<SteamApps>();
  }

  public bool IsConnected => _connected.Task.IsCompletedSuccessfully && !_disconnected;

  internal async Task ConnectAsync(CancellationToken cancellationToken)
  {
    _callbackSubscriptions.Add(_callbackManager.Subscribe<SteamClient.ConnectedCallback>(_ => _connected.TrySetResult(true)));
    _callbackSubscriptions.Add(_callbackManager.Subscribe<SteamClient.DisconnectedCallback>(OnDisconnected));
    _callbackSubscriptions.Add(_callbackManager.Subscribe<SteamUser.LoggedOnCallback>(callback => _loggedOn.TrySetResult(callback)));

    // The loop blocks while it waits for callbacks, so it gets its own thread instead of a thread pool one.
    var callbackLoopToken = _callbackLoopCancellation.Token;
    _callbackLoop = Task.Factory.StartNew(() =>
    {
      while (!callbackLoopToken.IsCancellationRequested) _callbackManager.RunWaitCallbacks(TimeSpan.FromSeconds(1));
    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    _steamClient.Connect();
    await WaitForSteamAsync(_connected.Task, "connect", cancellationToken);

    _steamUser.LogOnAnonymous();
    var logOn = await WaitForSteamAsync(_loggedOn.Task, "anonymous logon", cancellationToken);
    if (logOn.Result != EResult.OK)
      throw new InvalidOperationException($"Anonymous Steam logon failed: {logOn.Result}.");

    _logger.LogInformation("✅Connected to Steam anonymously");
  }

  public async Task<SteamAppChanges> GetAppChangesSinceAsync(uint changeNumber, CancellationToken cancellationToken)
  {
    var changes = await SendAsync(
      () => _steamApps.PICSGetChangesSince(changeNumber, sendAppChangelist: true, sendPackageChangelist: false),
      "PICS changes", cancellationToken);

    if (changes.RequiresFullUpdate || changes.RequiresFullAppUpdate)
      return new SteamAppChanges(FullSyncRequired: true, changes.CurrentChangeNumber, []);

    return new SteamAppChanges(FullSyncRequired: false, changes.CurrentChangeNumber, [.. changes.AppChanges.Keys.Order()]);
  }

  public async Task<IReadOnlyList<SteamAppSource>> GetAppsAsync(IReadOnlyList<uint> appIds, CancellationToken cancellationToken)
  {
    var picsApps = await GetPicsAppsAsync(appIds, cancellationToken);
    var storeItems = new Dictionary<ECurrency, Dictionary<uint, SteamStoreItem>>
    {
      [ECurrency.USD] = await GetStoreItemsAsync(appIds, _options.UsdCountryCode, cancellationToken),
      [ECurrency.EUR] = await GetStoreItemsAsync(appIds, _options.EurCountryCode, cancellationToken),
    };

    return [.. appIds.Select(appId =>
    {
      var picsApp = picsApps.GetValueOrDefault(appId);
      var common = picsApp?.KeyValues["common"];
      var itemsByCurrency = storeItems
        .Where(currencyItems => currencyItems.Value.ContainsKey(appId))
        .ToDictionary(currencyItems => currencyItems.Key, currencyItems => currencyItems.Value[appId]);

      return new SteamAppSource(appId, picsApp?.ChangeNumber, common?["type"].Value, GetGenreIds(common), itemsByCurrency);
    })];
  }

  public async Task<IReadOnlyDictionary<uint, string>> GetTagNamesAsync(CancellationToken cancellationToken)
  {
    if (_tagNames is not null) return _tagNames;

    var tagList = await GetFromWebApiAsync<WebApiResponse<TagList>>(
      $"{_options.Endpoints.TagListPath}?language={StoreLanguage}", "tag list", cancellationToken);

    _tagNames = (tagList?.Response?.Tags ?? [])
      .GroupBy(tag => tag.TagId)
      .ToDictionary(group => group.Key, group => group.First().Name);
    return _tagNames;
  }

  private async Task<Dictionary<uint, SteamApps.PICSProductInfoCallback.PICSProductInfo>> GetPicsAppsAsync(
    IReadOnlyList<uint> appIds, CancellationToken cancellationToken)
  {
    var tokens = await SendAsync(() => _steamApps.PICSGetAccessTokens(appIds, []), "PICS access tokens", cancellationToken);
    var requests = appIds.Select(appId => new SteamApps.PICSRequest(appId, tokens.AppTokens.GetValueOrDefault(appId))).ToList();

    await Task.Delay(_options.RequestDelay, cancellationToken);
    var productInfoJob = _steamApps.PICSGetProductInfo(requests, [], metaDataOnly: false);
    productInfoJob.Timeout = _options.RequestTimeout;
    var resultSet = await WaitForSteamAsync(productInfoJob.ToTask(), "PICS product info", cancellationToken);
    if (resultSet.Failed || !resultSet.Complete || resultSet.Results is null)
      throw new TimeoutException("Steam did not return the complete PICS product info.");

    var apps = new Dictionary<uint, SteamApps.PICSProductInfoCallback.PICSProductInfo>();
    foreach (var (appId, productInfo) in resultSet.Results.SelectMany(result => result.Apps))
      apps[appId] = productInfo;
    return apps;
  }

  private async Task<Dictionary<uint, SteamStoreItem>> GetStoreItemsAsync(
    IReadOnlyList<uint> appIds, string countryCode, CancellationToken cancellationToken)
  {
    var items = new Dictionary<uint, SteamStoreItem>();
    foreach (var appIdsChunk in appIds.Chunk(_options.StoreItemsPerRequest))
    {
      var request = new
      {
        ids = appIdsChunk.Select(appId => new { appid = appId }),
        context = new { language = StoreLanguage, country_code = countryCode },
        data_request = new
        {
          include_basic_info = true,
          include_assets = true,
          include_release = true,
          include_platforms = true,
          include_reviews = true,
          include_tag_count = _options.TagsPerApp,
          include_all_purchase_options = true,
        },
      };
      var inputJson = Uri.EscapeDataString(JsonSerializer.Serialize(request));

      var response = await GetFromWebApiAsync<WebApiResponse<StoreItemList>>(
        $"{_options.Endpoints.StoreItemsPath}?input_json={inputJson}", $"store items for {countryCode}", cancellationToken);
      foreach (var item in response?.Response?.StoreItems ?? [])
        if (item.Success == (int)EResult.OK) items[item.AppId] = item;
    }

    return items;
  }

  private static List<int> GetGenreIds(KeyValue? common)
  {
    if (common is null) return [];

    return [.. common["genres"].Children
      .Select(genre => genre.AsInteger(defaultValue: 0))
      .Where(genreId => genreId > 0)
      .Distinct()];
  }

  private async Task<TResponse?> GetFromWebApiAsync<TResponse>(string requestUri, string requestName, CancellationToken cancellationToken)
  {
    await Task.Delay(_options.RequestDelay, cancellationToken);
    try
    {
      using var response = await _webApiClient.GetAsync(requestUri, cancellationToken);
      if (response.StatusCode == HttpStatusCode.TooManyRequests)
        throw new HttpRequestException($"Steam rate limited the {requestName} request.", null, response.StatusCode);
      response.EnsureSuccessStatusCode();
      return await response.Content.ReadFromJsonAsync<TResponse>(SteamStoreItem.JsonOptions, cancellationToken);
    }
    catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
    {
      throw new TimeoutException($"Steam did not answer the {requestName} request in time.", exception);
    }
  }

  private async Task<TResult> SendAsync<TResult>(Func<AsyncJob<TResult>> send, string requestName, CancellationToken cancellationToken)
    where TResult : CallbackMsg
  {
    await Task.Delay(_options.RequestDelay, cancellationToken);
    var job = send();
    job.Timeout = _options.RequestTimeout;
    return await WaitForSteamAsync(job.ToTask(), requestName, cancellationToken);
  }

  private async Task<TResult> WaitForSteamAsync<TResult>(Task<TResult> task, string requestName, CancellationToken cancellationToken)
  {
    try
    {
      return await task.WaitAsync(_options.RequestTimeout, cancellationToken);
    }
    catch (Exception exception) when (exception is TimeoutException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
    {
      if (_disconnected)
        throw new InvalidOperationException($"Steam disconnected during the {requestName} request.", exception);
      throw new TimeoutException($"Steam did not answer the {requestName} request in time.", exception);
    }
  }

  private void OnDisconnected(SteamClient.DisconnectedCallback callback)
  {
    _disconnected = true;
    if (callback.UserInitiated) return;

    _logger.LogWarning("⚠️Steam connection lost");
    var exception = new InvalidOperationException("Could not connect to Steam.");
    _connected.TrySetException(exception);
    _loggedOn.TrySetException(exception);
  }

  public async ValueTask DisposeAsync()
  {
    if (IsConnected)
    {
      _steamUser.LogOff();
      _steamClient.Disconnect();
    }

    _callbackLoopCancellation.Cancel();
    await _callbackLoop;
    foreach (var subscription in _callbackSubscriptions) subscription.Dispose();
    _callbackLoopCancellation.Dispose();
  }

  private sealed record WebApiResponse<TBody>(TBody? Response);

  private sealed record TagList(IReadOnlyList<TagListItem>? Tags);

  private sealed record TagListItem([property: JsonPropertyName("tagid")] uint TagId, string Name);

  private sealed record StoreItemList(IReadOnlyList<SteamStoreItem>? StoreItems);
}
