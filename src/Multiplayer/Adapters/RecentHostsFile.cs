using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>The hosts this player joined lately, kept in a text file next to the mod's settings.</summary>
internal sealed class RecentHostsFile
{
    private readonly string _path = Path.Combine(Paths.ConfigPath, "multiplayer-recent.txt");
    private readonly Action<string> _log;
    private List<RecentHost>? _hosts;

    public RecentHostsFile(Action<string> log) => _log = log;

    public IReadOnlyList<RecentHost> Hosts => _hosts ??= Read() ?? new List<RecentHost>();

    public void Add(RecentHost host) => Write(RecentHosts.Add(Latest(), host));

    public void Forget(string address) => Write(RecentHosts.Remove(Latest(), address));

    // A second copy of the game on the same PC may have written the file since this one read it, and changing the
    // list read back then would undo that. When the file can't be read now, the list from before is still better than
    // an empty one.
    private IReadOnlyList<RecentHost> Latest() => Read() ?? Hosts;

    /// <summary>The hosts in the file, or null when it can't be read.</summary>
    private List<RecentHost>? Read()
    {
        try
        {
            return File.Exists(_path) ? RecentHosts.Decode(File.ReadAllText(_path)) : new List<RecentHost>();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"Couldn't read the recent hosts in {_path}: {e.Message}");

            return null;
        }
    }

    /// <summary>The list changes in memory even when the file can't be written, so the window still shows it this time.</summary>
    private void Write(List<RecentHost> hosts)
    {
        _hosts = hosts;

        // Written to a new file that then takes the old one's place, so a crash halfway leaves the old list whole.
        var next = _path + ".new";

        try
        {
            File.WriteAllText(next, RecentHosts.Encode(hosts));
            File.Move(next, _path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"Couldn't write the recent hosts to {_path}: {e.Message}");
        }
    }
}
