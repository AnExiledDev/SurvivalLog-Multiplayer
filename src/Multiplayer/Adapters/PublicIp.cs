using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>
/// This computer's address on the internet. Only a website can say what it is, so the mod asks api.ipify.org, and
/// only when the host presses the button for it.
/// </summary>
internal sealed class PublicIp
{
    private const string Site = "https://api.ipify.org";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    private readonly Action<string> _log;
    private Task<string>? _asking;
    private PublicAddress _shown = new PublicAddress.Hidden();

    public PublicIp(Action<string> log) => _log = log;

    public PublicAddress State { get; private set; } = new PublicAddress.Hidden();

    public void LookUp()
    {
        if (_asking is not null) return;

        State = new PublicAddress.Looking();
        _asking = Http.GetStringAsync(Site);
    }

    /// <summary>Picks up the website's answer once it arrives. True when <see cref="State"/> changed since the last call.</summary>
    public bool Frame()
    {
        if (_asking is { IsCompleted: true } done)
        {
            State = Answer(done);
            _asking = null;
        }

        if (State == _shown) return false;

        _shown = State;

        return true;
    }

    private PublicAddress Answer(Task<string> done)
    {
        if (done.IsCompletedSuccessfully && IPAddress.TryParse(done.Result.Trim(), out var address)) return new PublicAddress.Found(address.ToString());

        var why = done.IsCanceled
            ? $"no answer within {Http.Timeout.TotalSeconds:0} seconds"
            : done.Exception?.GetBaseException().Message ?? $"the site answered \"{(done.IsCompletedSuccessfully ? done.Result : "")}\"";

        _log($"Couldn't look up the internet address: {why}");

        return new PublicAddress.Failed(Text.T("Couldn't reach api.ipify.org", "无法连接 api.ipify.org"));
    }
}
