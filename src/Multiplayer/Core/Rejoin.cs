namespace Multiplayer.Core;

/// <summary>When a friend whose link dropped joins the host again on their own, and when they stop trying.</summary>
public static class Rejoin
{
    /// <summary>How long a friend keeps trying before they give up and are told the host is gone.</summary>
    public const double TrySeconds = 60;

    /// <summary>The wait between tries, so a host that is restarting isn't asked many times a second.</summary>
    public const double WaitSeconds = 3;

    /// <summary>
    /// True when a friend who was playing lost the host without being told goodbye: the host went silent, or the
    /// connection broke. A host that said goodbye, a kick, or the friend leaving is never a drop.
    /// </summary>
    public static bool IsDrop(EndReason ended, bool wasPlaying, bool isCutOff) =>
        wasPlaying && (ended == EndReason.HostSilent || ended == EndReason.HostLeft && isCutOff);

    /// <summary>
    /// True when a try that failed should be tried again. The host may still have the friend from before the drop
    /// (it waits <see cref="HostSession.SilentSeconds"/> for them), so a taken name is worth another try, and so is
    /// a host that didn't answer.
    /// </summary>
    public static bool IsWorthAnother(EndReason ended, RefuseReason? refused, bool gotAnswer) => ended switch
    {
        EndReason.Refused => refused == RefuseReason.NameTaken,
        EndReason.HostLeft or EndReason.HostSilent => !gotAnswer,
        _ => false,
    };
}
