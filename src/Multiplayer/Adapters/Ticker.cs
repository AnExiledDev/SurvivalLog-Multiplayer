using System;
using GameCore.HotUpdate;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>Runs the session once a frame.</summary>
public sealed class Ticker : MonoBehaviour
{
    private const int LogEvery = 600;

    private static Session? _session;
    private static Action<string> _log = _ => { };
    private static int _failures;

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
            // The same failure would come every frame, so after the first only every 600th is logged.
            if (_failures++ % LogEvery == 0) _log($"Multiplayer failed this frame ({_failures} times so far): {ex}");
        }
    }

    // Unity calls this once the game really closes. The game's quit buttons name themselves in TelemetryProbe first.
    private void OnApplicationQuit()
    {
        try
        {
            _session?.LogQuit(TelemetryProbe._quitSource);
        }
        catch (Exception ex)
        {
            _log($"Couldn't log why the game is closing: {ex}");
        }
    }
}
