using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>A step that fails every frame would write sixty lines a second, so most of its failures are only counted.</summary>
public class FailuresTests
{
    private readonly List<string> _log = new();

    [Fact]
    public void The_first_failure_is_logged_with_what_failed_and_why()
    {
        var failures = new Failures(_log.Add);

        failures.Note("move character 7", new InvalidOperationException("gone"));

        var line = Assert.Single(_log);

        Assert.StartsWith("Couldn't move character 7: ", line);
        Assert.Contains("gone", line);
    }

    [Fact]
    public void After_the_first_only_every_so_often_is_logged_with_the_count()
    {
        var failures = new Failures(_log.Add);

        for (var i = 0; i < Failures.LogEvery * 2; i++) failures.Note("read the clock", new InvalidOperationException());

        Assert.Equal(3, _log.Count);
        Assert.Contains($"({Failures.LogEvery} failures so far)", _log[1]);
        Assert.Contains($"({Failures.LogEvery * 2} failures so far)", _log[2]);
        Assert.Equal(Failures.LogEvery * 2, failures.Count);
    }

    [Fact]
    public void A_failure_without_an_exception_is_logged_with_why()
    {
        var failures = new Failures(_log.Add);

        failures.Note("send a message to 5", "Steam answered with result 3");

        Assert.Equal("Couldn't send a message to 5: Steam answered with result 3", Assert.Single(_log));
    }

    [Fact]
    public void After_a_reset_the_next_failure_is_logged_like_the_first()
    {
        var failures = new Failures(_log.Add);
        failures.Note("show the plate over Ann", new InvalidOperationException());
        failures.Note("show the plate over Ann", new InvalidOperationException());

        failures.Reset();
        failures.Note("show the plate over Bob", new InvalidOperationException());

        Assert.Equal(2, _log.Count);
        Assert.StartsWith("Couldn't show the plate over Bob: ", _log[1]);
    }
}
