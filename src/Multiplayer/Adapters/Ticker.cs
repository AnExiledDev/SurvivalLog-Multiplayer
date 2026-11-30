using System;
using GameCore.HotUpdate;
using Multiplayer.Core;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>Runs the session once a frame.</summary>
public sealed class Ticker : MonoBehaviour
{
    private static Session? _session;
    private static Action<string> _log = _ => { };
    private static readonly Failures FrameFailures = new(line => _log(line));

    public Ticker(IntPtr pointer) : base(pointer)
    {
    }

    internal static void Use(Session session, Action<string> log)
    {
        _session = session;
        _log = log;
    }

    private void Update()
    {
        try
        {
            _session?.Frame(Clock.Now);
        }
        catch (Exception ex)
        {
            FrameFailures.Note("run multiplayer this frame", ex);
        }
    }

    // Unity calls this once the game really closes. The game's quit buttons name themselves in TelemetryProbe first.
    // The game shuts Steam down later, in SteamManager.OnDestroy, so Steam still sends while this waits.
    private void OnApplicationQuit()
    {
        try
        {
            _session?.Quit(TelemetryProbe._quitSource);
        }
        catch (Exception ex)
        {
            _log($"Couldn't say goodbye as the game closes: {ex}");
        }
    }
}
