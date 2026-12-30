using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Steamworks;
using Steamworks.Data;
using TNRD.Zeepkist.GTR.Connectivity;
using ZeepSDK.External.Cysharp.Threading.Tasks;

namespace TNRD.Zeepkist.GTR.Api;

public class ApiHttpClient
{
    public const string ClientKey = "API";

    private const int MaxRetryCount = 3;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ApiHttpClient> _logger;
    private readonly SpainRoutingService _spainRoutingService;
    private readonly SemaphoreSlim _colourLock = new(1, 1);
    private volatile string _storedColour;
    private readonly SemaphoreSlim _authenticationLock = new(1, 1);
    private readonly Random _jitter = new();
    private readonly object _jitterLock = new();

    private string _accessToken;
    private string _refreshToken;
    private DateTimeOffset _accessTokenExpiry = DateTimeOffset.MinValue;
    private DateTimeOffset _refreshTokenExpiry = DateTimeOffset.MinValue;

    private bool NeedsLogin => string.IsNullOrEmpty(_accessToken) || DateTimeOffset.UtcNow > _refreshTokenExpiry;
    private bool NeedsRefresh => DateTimeOffset.UtcNow.AddSeconds(30) >= _accessTokenExpiry;

    public ApiHttpClient(
        IHttpClientFactory httpClientFactory,
        ILogger<ApiHttpClient> logger,
        SpainRoutingService spainRoutingService)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _spainRoutingService = spainRoutingService;
    }

    private static string FormatAuthenticationTicket(AuthTicket authSessionTicket)
    {
        StringBuilder stringBuilder = new();
        foreach (byte b in authSessionTicket.Data)
            stringBuilder.AppendFormat("{0:x2}", b);
        return stringBuilder.ToString();
    }

    internal async Task UpdateColourAsync(string colour, CancellationToken token)
    {
        await _colourLock.WaitAsync(token);
        try
        {
            if (string.IsNullOrEmpty(_storedColour) ||
                string.Equals(_storedColour, colour, StringComparison.OrdinalIgnoreCase))
                return;

            string json = JsonConvert.SerializeObject(new { Colour = colour });
            using var response = await PostJsonAsync("user/updateColour", json, token);
            if (response.StatusCode == HttpStatusCode.OK && !token.IsCancellationRequested)
                _storedColour = colour;
        }
        finally
        {
            _colourLock.Release();
        }
    }

    public async UniTask<HttpResponseMessage> PostAsync(string url, object data)
    {
        string json = await Task.Run(() => JsonConvert.SerializeObject(data));
        return await PostJsonAsync(url, json);
    }

    internal async UniTask<HttpResponseMessage> PostJsonAsync(
        string url, string json, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!await LoginOrRefresh(cancellationToken))
            return CreateAuthenticationFailure("Failed to authenticate");

        bool allowTransientRetries = !string.Equals(url, "record/submit", StringComparison.OrdinalIgnoreCase);
        string accessToken = _accessToken;
        HttpResponseMessage response = await Task.Run(() => SendJsonAsync(url, json, true, allowTransientRetries, cancellationToken), cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        response.Dispose();
        if (string.Equals(accessToken, _accessToken, StringComparison.Ordinal))
            _accessTokenExpiry = DateTimeOffset.MinValue;

        if (!await LoginOrRefresh(cancellationToken))
            return CreateAuthenticationFailure("Failed to re-authenticate");

        return await Task.Run(() => SendJsonAsync(url, json, true, allowTransientRetries, cancellationToken), cancellationToken);
    }

    public async UniTask<bool> LoginOrRefresh(CancellationToken cancellationToken = default)
    {
        await _authenticationLock.WaitAsync(cancellationToken);
        try
        {
            if (!NeedsLogin && !NeedsRefresh)
                return true;

            if (!NeedsLogin && await RefreshCore(cancellationToken))
                return true;

            return await LoginCore(cancellationToken);
        }
        finally
        {
            _authenticationLock.Release();
        }
    }

    public async UniTask<bool> Login(bool force = false)
    {
        await _authenticationLock.WaitAsync();
        try
        {
            if (force)
                ResetData();

            if (!NeedsLogin && !NeedsRefresh)
                return true;
            return await LoginCore();
        }
        finally
        {
            _authenticationLock.Release();
        }
    }

    private async UniTask<bool> LoginCore(CancellationToken cancellationToken = default)
    {
        await _spainRoutingService.GetTraceResultAsync();

        await UniTask.SwitchToMainThread(cancellationToken: cancellationToken);
        using AuthTicket authenticationTicket = SteamUser.GetAuthSessionTicket(new NetIdentity());
        LoginPostResource data = new()
        {
            ModVersion = MyPluginInfo.PLUGIN_VERSION,
            AuthenticationTicket = FormatAuthenticationTicket(authenticationTicket),
            SteamId = SteamClient.SteamId.ToString()
        };

        using HttpResponseMessage response = await SendPostAsync("auth/login", data, false, true, cancellationToken);
        return await ProcessAuthenticationResponse(response, login: true);
    }

    private async UniTask<bool> RefreshCore(CancellationToken cancellationToken = default)
    {
        await UniTask.SwitchToMainThread(cancellationToken: cancellationToken);
        RefreshPostResource data = new()
        {
            ModVersion = MyPluginInfo.PLUGIN_VERSION,
            LoginToken = _accessToken,
            RefreshToken = _refreshToken,
            SteamId = SteamClient.SteamId.ToString()
        };

        using HttpResponseMessage response = await SendPostAsync("auth/refresh", data, false, true, cancellationToken);
        return await ProcessAuthenticationResponse(response, login: false);
    }

    private async Task<HttpResponseMessage> SendPostAsync(
        string url,
        object data,
        bool authenticated,
        bool allowTransientRetries,
        CancellationToken cancellationToken = default)
    {
        string json = await Task.Run(() => JsonConvert.SerializeObject(data), cancellationToken);
        return await SendJsonAsync(url, json, authenticated, allowTransientRetries, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendJsonAsync(
        string url, string json, bool authenticated, bool allowTransientRetries,
        CancellationToken cancellationToken)
    {
        int retryCount = 0;

        while (true)
        {
            try
            {
                using HttpRequestMessage request = new(HttpMethod.Post, url);
                if (authenticated)
                    request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _accessToken);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                HttpClient httpClient = _httpClientFactory.CreateClient(ClientKey);
                HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

                if (!allowTransientRetries ||
                    AlternativeDomainFallbackHandler.WasFallbackAttempted(response) ||
                    !IsTransient(response.StatusCode) ||
                    retryCount >= MaxRetryCount)
                    return response;

                TimeSpan delay = GetRetryDelay(response, retryCount++);
                response.Dispose();
                _logger.LogWarning("Transient response, retrying in {Delay} ({RetryCount})", delay, retryCount);
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (IsTransient(e) && allowTransientRetries && retryCount < MaxRetryCount)
            {
                TimeSpan delay = GetRetryDelay(null, retryCount++);
                _logger.LogWarning(e, "Transient request failure, retrying in {Delay} ({RetryCount})", delay, retryCount);
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static bool IsTransient(HttpStatusCode statusCode)
    {
        return statusCode == HttpStatusCode.RequestTimeout ||
               (int)statusCode == 429 ||
               (int)statusCode >= 500;
    }

    private static bool IsTransient(Exception exception)
    {
        return exception is HttpRequestException && exception is not AlternativeDomainFallbackException;
    }

    private TimeSpan GetRetryDelay(HttpResponseMessage response, int retryCount)
    {
        if (response?.Headers.RetryAfter?.Delta is TimeSpan retryAfterDelta)
            return retryAfterDelta > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : retryAfterDelta;

        if (response?.Headers.RetryAfter?.Date is DateTimeOffset retryAfterDate)
        {
            TimeSpan serverDelay = retryAfterDate - DateTimeOffset.UtcNow;
            if (serverDelay > TimeSpan.Zero)
                return serverDelay > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : serverDelay;
        }

        int jitterMilliseconds;
        lock (_jitterLock)
            jitterMilliseconds = _jitter.Next(100, 501);
        return TimeSpan.FromSeconds(Math.Pow(2, retryCount)) + TimeSpan.FromMilliseconds(jitterMilliseconds);
    }

    private async UniTask<bool> ProcessAuthenticationResponse(HttpResponseMessage response, bool login)
    {
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Authentication failed: {StatusCode}", response.StatusCode);
            ResetData();
            return false;
        }

        try
        {
            string content = await response.Content.ReadAsStringAsync();
            AuthenticationResource resource = JsonConvert.DeserializeObject<AuthenticationResource>(content);
            if (resource == null ||
                string.IsNullOrWhiteSpace(resource.AccessToken) ||
                string.IsNullOrWhiteSpace(resource.RefreshToken) ||
                !long.TryParse(resource.AccessTokenExpiry, NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out long accessTokenExpiry) ||
                !long.TryParse(resource.RefreshTokenExpiry, NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out long refreshTokenExpiry))
            {
                _logger.LogError("Authentication response was malformed");
                ResetData();
                return false;
            }

            DateTimeOffset parsedAccessExpiry = DateTimeOffset.FromUnixTimeSeconds(accessTokenExpiry);
            DateTimeOffset parsedRefreshExpiry = DateTimeOffset.FromUnixTimeSeconds(refreshTokenExpiry);
            if (parsedAccessExpiry <= DateTimeOffset.UtcNow || parsedRefreshExpiry <= parsedAccessExpiry)
            {
                _logger.LogError("Authentication response contained invalid expiry values");
                ResetData();
                return false;
            }

            if (login)
                _storedColour = resource.Colour;
            _accessToken = resource.AccessToken;
            _refreshToken = resource.RefreshToken;
            _accessTokenExpiry = parsedAccessExpiry;
            _refreshTokenExpiry = parsedRefreshExpiry;
            return true;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to parse authentication response");
            ResetData();
            return false;
        }
    }

    private static HttpResponseMessage CreateAuthenticationFailure(string reason)
    {
        return new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            ReasonPhrase = reason
        };
    }

    private void ResetData()
    {
        _storedColour = null;
        _accessToken = null;
        _refreshToken = null;
        _accessTokenExpiry = DateTimeOffset.MinValue;
        _refreshTokenExpiry = DateTimeOffset.MinValue;
    }
}
