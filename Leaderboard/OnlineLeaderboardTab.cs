using System;
using TNRD.Zeepkist.GTR.UI.Medals;
using System.Collections.Generic;
using TNRD.Zeepkist.GTR.GraphQL;
using TNRD.Zeepkist.GTR.Utilities;
using ZeepSDK.Extensions;
using ZeepSDK.External.Cysharp.Threading.Tasks;
using ZeepSDK.Leaderboard.Pages;
using ZeepSDK.Multiplayer;
using ZeepSDK.Racing;

namespace TNRD.Zeepkist.GTR.Leaderboard;

public class OnlineLeaderboardTab : BaseMultiplayerLeaderboardTab, IDisposable
{
    private readonly LeaderboardGraphqlService _graphqlService;
    private readonly List<LeaderboardRecord> _items = [];

    private IDisposable _subscription;
    private int _generation;

    public OnlineLeaderboardTab(LeaderboardGraphqlService graphqlService)
    {
        _graphqlService = graphqlService;
        RacingApi.LevelLoaded += StopForContextChange;
        RacingApi.Quit += StopForContextChange;
        MultiplayerApi.DisconnectedFromGame += StopForContextChange;
    }

    protected override string GetLeaderboardTitle()
    {
        return "GTR Records";
    }

    protected override void OnEnable()
    {
        LoadPage(CurrentPage);
    }

    protected override void OnDisable()
    {
        LeaderboardLink.Clear(Instance);
        StopPage();
    }

    protected override void OnDraw()
    {
        for (int i = 0; i < Instance.leaderboard_tab_positions.Count; i++)
        {
            GUI_OnlineLeaderboardPosition gui = Instance.leaderboard_tab_positions[i];
            if (i >= _items.Count)
            {
                RecordMedalUi.Clear(Instance.leaderboard_tab_positions[i].time);
                continue;
            }

            gui.gameObject.SetActive(true);
            int index = CurrentPage * Instance.leaderboard_tab_positions.Count + i;
            OnDrawItem(gui, _items[i], index);
        }
    }

    protected override void OnPageChanged(int previous, int current)
    {
        LoadPage(current);
    }

    private void LoadPage(int page)
    {
        StopPage();
        LevelGraphqlIdentity level = CurrentLevelGraphqlIdentity.Create();
        if (!level.IsAvailable)
            return;

        int generation = ++_generation;
        int pageSize = Instance.leaderboard_tab_positions.Count;
        _subscription = _graphqlService.WatchPage(
            level,
            page,
            pageSize,
            snapshot => ApplySnapshotAsync(snapshot, generation).Forget(),
            error => Logger.LogWarning("GTR leaderboard subscription failed: " + error));
    }

    private async UniTaskVoid ApplySnapshotAsync(LeaderboardPageSnapshot snapshot, int generation)
    {
        await UniTask.SwitchToMainThread();
        if (generation != _generation)
            return;
        ApplySnapshot(snapshot);
    }

    private void ApplySnapshot(LeaderboardPageSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        _items.Clear();
        _items.AddRange(snapshot.Records);
        MaxPages = LeaderboardPagination.GetMaxPageIndex(
            snapshot.TotalRecords,
            Instance.leaderboard_tab_positions.Count);
        UpdatePageNumber();
        LeaderboardLink.Set(Instance.leaderboardTitle,
            LeaderboardTextFormatter.FormatTitle(snapshot.LevelName, snapshot.LevelXxHash));
        Draw();
    }

    private void OnDrawItem(GUI_OnlineLeaderboardPosition gui, LeaderboardRecord item, int index)
    {
        gui.position.gameObject.SetActive(true);
        int position = item.LevelPosition ?? index + 1;
        gui.position.text = position.ToString();
        gui.position.color = PlayerManager.Instance.GetColorFromPosition(position);
        gui.favoriteButton.gameObject.SetActive(false);

        LeaderboardLink.SetPlayer(gui, item.SteamId, item.SteamName, online: true);
        gui.time.text = item.Time.GetFormattedTime();
        RecordMedalUi.ConfigureLeaderboard(gui.time, gui.player_name);
        RecordMedalUi.Set(gui.time, item.Medal,
            Steamworks.SteamClient.SteamId.ToString() == item.SteamId ? item.MedalUpgrade : null, item.SteamId);
        gui.pointsWon.gameObject.SetActive(true);

        string pointsMarkup = LeaderboardTextFormatter.PrefixRecordDate(
            item.LevelDecayedPoints.HasValue ? Math.Round(item.LevelDecayedPoints.Value).ToString() : string.Empty,
            item.DateCreated,
            DateTimeOffset.Now
        );

        gui.pointsWon.text = pointsMarkup;
    }

    private void StopPage()
    {
        if (Instance != null)
            foreach (var row in Instance.leaderboard_tab_positions)
                RecordMedalUi.Clear(row.time);
        _generation++;
        _subscription?.Dispose();
        _subscription = null;
    }

    private void StopForContextChange()
    {
        StopPage();
        _items.Clear();
    }

    public void Dispose()
    {
        RacingApi.LevelLoaded -= StopForContextChange;
        RacingApi.Quit -= StopForContextChange;
        MultiplayerApi.DisconnectedFromGame -= StopForContextChange;
        StopPage();
    }
}
