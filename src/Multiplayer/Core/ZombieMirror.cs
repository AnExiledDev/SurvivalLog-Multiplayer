using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The zombies a friend's copy shows. Zombies aren't in the save, so the host sends the ones alive once a second, and
/// this says which ones to make here, whose health changed and which are gone. A gone zombie lies there for a moment
/// and then fades out, the way a body does on the host.
/// </summary>
public sealed class ZombieMirror
{
    /// <summary>
    /// How long a gone zombie lies there before it fades. On the host a body lies 2.8 s before it fades, and the list
    /// that says it is gone comes up to a second late.
    /// </summary>
    public const double LieSeconds = 2;

    /// <summary>How long the fade takes, the same as on the host.</summary>
    public const double FadeSeconds = 1.2;

    private readonly Dictionary<long, (int Hp, int MaxHp)> _shown = new();
    private readonly HashSet<long> _tried = new();
    private readonly HashSet<long> _alive = new();
    private readonly List<long> _lost = new();
    private readonly List<Body> _bodies = new();

    /// <summary>
    /// What to do about the host's latest list. <paramref name="isHere"/> says whether a host id has a zombie in this
    /// copy. Each zombie is only made once: one that failed isn't tried again until the host's list loses it.
    /// </summary>
    public ZombieChanges Heard(Zombies zombies, Func<long, bool> isHere)
    {
        var changes = new ZombieChanges();

        _alive.Clear();

        foreach (var zombie in zombies.Alive)
        {
            _alive.Add(zombie.Agent);

            if (!isHere(zombie.Agent))
            {
                // A zombie that is already dead on the host would only be made to fall over again.
                if (zombie.Hp > 0 && _tried.Add(zombie.Agent)) changes.Make.Add(zombie);

                continue;
            }

            var health = (zombie.Hp, zombie.MaxHp);

            // The first time a zombie is here its health is sent again, since its model may not have been ready when it was made.
            if (!_shown.TryGetValue(zombie.Agent, out var shown) || shown != health) changes.Health.Add(zombie);

            _shown[zombie.Agent] = health;
        }

        Lose(_shown.Keys, changes.Gone);
        Lose(_tried, changes.Gone);

        foreach (var gone in changes.Gone)
        {
            _shown.Remove(gone);
            _tried.Remove(gone);
        }

        return changes;
    }

    /// <summary>A gone zombie's model, by its show id, to lie there and then fade out.</summary>
    public void Bury(long showId, double now) => _bodies.Add(new Body(showId, now + LieSeconds));

    /// <summary>The bodies to start fading now, and the ones whose fade is over and should be taken away.</summary>
    public void TakeDue(double now, List<long> fade, List<long> remove)
    {
        for (var i = _bodies.Count - 1; i >= 0; i--)
        {
            var body = _bodies[i];

            if (!body.IsFading && now >= body.FadeAt)
            {
                body.IsFading = true;
                fade.Add(body.ShowId);
            }

            if (body.IsFading && now >= body.FadeAt + FadeSeconds)
            {
                remove.Add(body.ShowId);
                _bodies.RemoveAt(i);
            }
        }
    }

    private void Lose(IEnumerable<long> known, List<long> gone)
    {
        _lost.Clear();

        foreach (var id in known)
        {
            if (!_alive.Contains(id) && !gone.Contains(id)) _lost.Add(id);
        }

        gone.AddRange(_lost);
    }

    private sealed class Body
    {
        public Body(long showId, double fadeAt)
        {
            ShowId = showId;
            FadeAt = fadeAt;
        }

        public long ShowId { get; }

        public double FadeAt { get; }

        public bool IsFading { get; set; }
    }
}

/// <summary>What a friend's copy should do about the host's latest list of zombies.</summary>
public sealed class ZombieChanges
{
    /// <summary>Zombies the host has that this copy doesn't, to make here.</summary>
    public List<ZombieSeen> Make { get; } = new();

    /// <summary>Zombies here whose health bar should show new numbers.</summary>
    public List<ZombieSeen> Health { get; } = new();

    /// <summary>Host ids of zombies the host no longer has.</summary>
    public List<long> Gone { get; } = new();
}
