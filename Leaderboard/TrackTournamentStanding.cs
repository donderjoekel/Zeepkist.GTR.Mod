namespace TNRD.Zeepkist.GTR.Leaderboard;

public sealed class TrackTournamentStanding
{
    public int Rank { get; set; }
    public string SteamId { get; set; }
    public string SteamName { get; set; }
    public double Time { get; set; }
    public int? Medal { get; set; }
    public string DateCreated { get; set; }
    public int Points { get; set; }
}
