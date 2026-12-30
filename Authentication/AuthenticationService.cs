using System;
using System.Threading;
using Serilog.Context;
using Steamworks;
using TNRD.Zeepkist.GTR.Api;
using TNRD.Zeepkist.GTR.Configuration;
using TNRD.Zeepkist.GTR.Core;
using TNRD.Zeepkist.GTR.Messaging;
using TNRD.Zeepkist.GTR.Patching.Patches;
using UnityEngine;
using ZeepSDK.External.Cysharp.Threading.Tasks;

namespace TNRD.Zeepkist.GTR.Authentication;

public class AuthenticationService : IEagerService, IDisposable
{
    private readonly MessengerService _messengerService;
    private readonly ApiHttpClient _apiHttpClient;
    private CancellationTokenSource _session = new();
    private readonly ConfigService _configService;
    private bool _disposed;
    private bool _pushedProperties;
    private bool _loggedIn;
    private bool _loginInProgress;
    private bool _forceLoginPending;

    public AuthenticationService(
        MessengerService messengerService,
        ApiHttpClient apiHttpClient,
        ConfigService configService)
    {
        _messengerService = messengerService;
        _apiHttpClient = apiHttpClient;
        _configService = configService;

        MainMenuUi_Awake.Postfixed += OnMainMenuAwake;
        Instellingen_SaveWaarden.Saved += UpdateColour;
        _configService.UseLocalDevelopmentBackend.SettingChanged += OnBackendSelectionChanged;
        _configService.UseAlternativeDomainsInSpain.SettingChanged += OnBackendSelectionChanged;
    }

    internal void InitializeSession() => OnMainMenuAwake();

    private void OnMainMenuAwake()
    {
        if (!_pushedProperties)
        {
            _pushedProperties = true;
            GlobalLogContext.PushProperty("steam_id", SteamClient.SteamId);
            GlobalLogContext.PushProperty("steam_name", SteamClient.Name);
        }

        if (!_loggedIn)
            Login(false).Forget();
    }

    private void OnBackendSelectionChanged(object sender, EventArgs e)
    {
        _loggedIn = false;
        _session.Cancel();
        _session.Dispose();
        _session = new CancellationTokenSource();
        Login(true).Forget();
    }

    public void Dispose()
    {
        _disposed = true;
        MainMenuUi_Awake.Postfixed -= OnMainMenuAwake;
        Instellingen_SaveWaarden.Saved -= UpdateColour;
        _configService.UseLocalDevelopmentBackend.SettingChanged -= OnBackendSelectionChanged;
        _configService.UseAlternativeDomainsInSpain.SettingChanged -= OnBackendSelectionChanged;
        _session.Cancel();
        _session.Dispose();
    }

    private void UpdateColour()
    {
        if (_loggedIn && !_disposed && !_loginInProgress && !_forceLoginPending)
            UpdateColourAsync(_session.Token).Forget();
    }

    private async UniTask UpdateColourAsync(CancellationToken token)
    {
        try
        {
            await UniTask.SwitchToMainThread(cancellationToken: token);
            var player = PlayerManager.Instance;
            if (player)
                await _apiHttpClient.UpdateColourAsync(
                    ColorUtility.ToHtmlStringRGBA(player.GetChatColor()).ToLowerInvariant(), token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            _messengerService.LogWarning("Failed to sync player name colour");
        }
    }

    private async UniTaskVoid Login(bool force)
    {
        if (_loginInProgress)
        {
            if (force)
                _forceLoginPending = true;
            return;
        }

        _loginInProgress = true;
        bool loggedIn;
        try
        {
            loggedIn = await _apiHttpClient.Login(force);
        }
        finally
        {
            _loginInProgress = false;
        }

        if (_disposed)
            return;

        if (loggedIn)
        {
            _loggedIn = true;
            UpdateColour();
            _messengerService.LogSuccess("Logged in!");
        }
        else
        {
            _loggedIn = false;
            _messengerService.LogError("Failed to log in");
        }

        if (_forceLoginPending)
        {
            _forceLoginPending = false;
            Login(true).Forget();
        }
    }
}
