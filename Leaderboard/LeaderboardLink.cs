using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using ZeepkistClient;

namespace TNRD.Zeepkist.GTR.Leaderboard;

internal sealed class LeaderboardLink : MonoBehaviour, IPointerClickHandler
{
    private TMP_Text _label;
    private bool _originalRaycastTarget;

    public static void SetPlayer(GUI_OnlineLeaderboardPosition gui, string steamId, string name, bool online)
    {
        string markup = LeaderboardTextFormatter.PlayerLink(steamId, name, out ulong id);
        gui.thePlayer = null;
        Color? colour = null;
        if (id != 0 && online)
        {
            ZeepkistNetwork.TryGetPlayer(id, out gui.thePlayer);
            if (ZeepkistNetwork.LocalPlayer.SteamID.ToString() == steamId)
                colour = ZeepkistNetwork.LocalPlayer.chatColor;
            else if (gui.thePlayer != null && gui.thePlayer.SteamID.ToString() == steamId)
                colour = gui.thePlayer.chatColor;
        }
        else if (id != 0 && PlayerManager.Instance.steamAchiever &&
                 PlayerManager.Instance.steamAchiever.GetPlayerSteamID().ToString() == steamId)
        {
            colour = PlayerManager.Instance.GetChatColor();
        }

        if (colour.HasValue)
            markup = $"<color=#{ColorUtility.ToHtmlStringRGB(colour.Value)}>{markup}</color>";
        Set(gui.player_name, markup);
    }

    public static void Set(TMP_Text label, string markup)
    {
        var link = label.GetComponent<LeaderboardLink>();
        if (link == null)
        {
            link = label.gameObject.AddComponent<LeaderboardLink>();
            link._label = label;
            link._originalRaycastTarget = label.raycastTarget;
        }

        link.enabled = true;
        label.text = markup;
        label.raycastTarget = true;
    }

    public static void Clear(OnlineTabLeaderboardUI leaderboard)
    {
        Clear(leaderboard.leaderboardTitle);
        foreach (var row in leaderboard.leaderboard_tab_positions)
            Clear(row.player_name);
    }

    private static void Clear(TMP_Text label)
    {
        var link = label.GetComponent<LeaderboardLink>();
        if (link == null) return;
        link.enabled = false;
        label.raycastTarget = link._originalRaycastTarget;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // Reused rows can still have the previous label's link geometry until TMP redraws.
        if (eventData.button != PointerEventData.InputButton.Left || _label.havePropertiesChanged)
            return;

        int index = TMP_TextUtilities.FindIntersectingLink(_label, eventData.position, eventData.pressEventCamera);
        if (index < 0) return;

        string url = _label.textInfo.linkInfo[index].GetLinkID();
        if (url.StartsWith("https://zeepki.st/", StringComparison.Ordinal))
            Application.OpenURL(url);
    }
}
