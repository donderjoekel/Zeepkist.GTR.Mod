using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TNRD.Zeepkist.GTR.Leaderboard;

internal sealed class LeaderboardLink : MonoBehaviour, IPointerClickHandler
{
    private TMP_Text _label;
    private string _markup;
    private bool _originalRaycastTarget;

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
        link._markup = markup;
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
        link._markup = null;
        label.raycastTarget = link._originalRaycastTarget;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || _markup == null || _label.text != _markup)
            return;

        int index = TMP_TextUtilities.FindIntersectingLink(_label, eventData.position, eventData.pressEventCamera);
        if (index < 0) return;

        string url = _label.textInfo.linkInfo[index].GetLinkID();
        if (url.StartsWith("https://zeepki.st/", StringComparison.Ordinal))
            Application.OpenURL(url);
    }
}
