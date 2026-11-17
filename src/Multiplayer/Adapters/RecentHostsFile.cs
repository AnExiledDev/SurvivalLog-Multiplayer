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

    public IReadOnlyList<RecentHost> Hosts => _hosts ??= Read();

    public void Add(RecentHost host) => Write(RecentHosts.Add(Hosts, host));

    public void Forget(string address) => Write(RecentHosts.Remove(Hosts, address));

    private List<RecentHost> Read()
    {
        try
        {
            return File.Exists(_path) ? RecentHosts.Decode(File.ReadAllText(_path)) : new List<RecentHost>();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"Couldn't read the recent hosts in {_path}: {e.Message}");

            return new List<RecentHost>();
        }
    }

    /// <summary>The list changes in memory even when the file can't be written, so the window still shows it this time.</summary>
    private void Write(List<RecentHost> hosts)
    {
        _hosts = hosts;

        try
        {
            File.WriteAllText(_path, RecentHosts.Encode(hosts));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"Couldn't write the recent hosts to {_path}: {e.Message}");
        }
    }
}
