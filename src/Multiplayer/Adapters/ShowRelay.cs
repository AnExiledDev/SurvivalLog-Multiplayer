using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.Battle.Show;
using Multiplayer.Core;
using UnityEngine;
using Pose = Multiplayer.Core.Pose;

namespace Multiplayer.Adapters;

/// <summary>
/// The calls the game's logic makes on agent models to show what agents do: walking speed, animations, and actions
/// starting and ending. On the host each call goes to <see cref="Sink"/> with the agent's id; on a friend's copy
/// <see cref="Play"/> makes the same call on the same agent's model.
/// <para>
/// Only the outermost call is kept: SetAnimation calls TriggerAnimation itself, and an action's animations run from
/// PlayAction, so keeping those too would play them twice. TriggerAnimation and PlayAnimation are also called by the
/// models' action steps outside the logic update, so for those two only the calls made during the logic update
/// are kept.
/// </para>
/// </summary>
internal static class ShowRelay
{
    private const string SendingFailure = "sending what a character is doing";

    private static readonly HostActionShows SentActions = new();
    private static readonly FriendActionShows PlayedActions = new();
    private static readonly FailureKinds FailureCounts = new();

    private static PatchKit? _hooks;
    private static int _depth;
    private static bool _isInLogicUpdate;
    private static Action<ShowEvent>? _sink;
    private static IntPtr _playedOn;

    /// <summary>Where the host's show calls go. Null while nobody needs them, which also skips the work of reading them.</summary>
    public static Action<ShowEvent>? Sink
    {
        get => _sink;
        set
        {
            // Sending starts again: friends got no starts while it was off, and each failure is worth one log line again.
            if (_sink == null && value != null)
            {
                SentActions.Clear();
                FailureCounts.Reset();
            }

            _sink = value;
        }
    }

    public static int Hooked { get; private set; }

    public const int HookCount = 8;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(ShowRelay), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnUpdateAction), new[] { typeof(float), typeof(float) },
            prefix: nameof(EnterLogicUpdate), finalizer: nameof(LeaveLogicUpdate), done: "hooked BattleLogicWorld.OnUpdateAction",
            consequence: "friends see fewer animations");

        Hook(typeof(AgentModel), nameof(AgentModel.OnSetMoveGear), new[] { typeof(int) }, nameof(BeforeMoveGear));
        Hook(typeof(AgentModel), nameof(AgentModel.TriggerAnimation), new[] { typeof(AniState) }, nameof(BeforeTriggerAnimation));
        Hook(typeof(AgentModel), nameof(AgentModel.SetAnimation), new[] { typeof(AniState), typeof(bool) }, nameof(BeforeSetAnimation));
        Hook(typeof(AgentModel), nameof(AgentModel.PlayAnimation), new[] { typeof(string) }, nameof(BeforePlayAnimation));
        Hook(typeof(AgentModel), nameof(AgentModel.RestoreIdleAfterAction), Type.EmptyTypes, nameof(BeforeRestoreIdle));
        Hook(typeof(BtShowManager), nameof(BtShowManager.PlayAction), new[] { typeof(long), typeof(long), typeof(int), typeof(long), typeof(Quaternion), typeof(Vector3) }, nameof(BeforePlayAction));
        Hook(typeof(BtShowManager), nameof(BtShowManager.RemoveAction), new[] { typeof(long) }, nameof(BeforeRemoveAction));
        Hook(typeof(BtShowManager), nameof(BtShowManager.BreakShow), new[] { typeof(long), typeof(string) }, nameof(BeforeBreakShow));
    }

    /// <summary>
    /// Makes one of the host's calls on the models here. <paramref name="localId"/> gives the id here of an agent the
    /// host named, or null when it isn't here. Returns false when the agent has no model here.
    /// </summary>
    public static bool Play(ShowEvent shown, Func<long, long?> localId)
    {
        var show = GameSingleton.Existing<BattleShowWorld>();
        var models = show?._AgentModelManager;
        var actions = show?._BtShowManager;

        if (models == null || actions == null) return false;

        // A new show manager means a new world here, so no action from before is still showing.
        if (actions.Pointer != _playedOn)
        {
            PlayedActions.Clear();
            _playedOn = actions.Pointer;
        }

        switch (shown)
        {
            case MoveGear gear when Model(models, localId, gear.Agent) is { } model:
                model.OnSetMoveGear(gear.Gear);
                return true;

            case TriggerState state when Model(models, localId, state.Agent) is { } model:
                model.TriggerAnimation((AniState)state.State);
                return true;

            case SetState state when Model(models, localId, state.Agent) is { } model:
                model.SetAnimation((AniState)state.State, state.IsOn);
                return true;

            case PlayState state when Model(models, localId, state.Agent) is { } model:
                model.PlayAnimation(state.Name);
                return true;

            case RestoreIdle idle when Model(models, localId, idle.Agent) is { } model:
                model.RestoreIdleAfterAction();
                return true;

            case StartAction start when Model(models, localId, start.Agent) is { } owner:
                var target = start.Target is { } targetId ? Model(models, localId, targetId)?.InstanceId ?? 0 : 0;
                var action = PlayedActions.Started(start.ActionId, NewShowId);

                actions.PlayAction(owner.InstanceId, target, start.ConfigId, action, Game.FacingOf(start.Spot), Game.SpotOf(start.Spot));
                return true;

            case EndAction end when PlayedActions.Ended(end.ActionId) is { } played:
                actions.RemoveAction(played, false);
                return true;

            case BreakAction stop when Model(models, localId, stop.Agent) is { } owner:
                actions.BreakShow(owner.InstanceId, stop.ConfigName);
                return true;

            default:
                return false;
        }
    }

    private static AgentModel? Model(AgentModelManager models, Func<long, long?> localId, long hostId) =>
        localId(hostId) is { } local ? models.GetAgentModelByLogicInstanceId(local) : null;

    /// <summary>A show id from the same counter the game's PlayAction uses, so it can't clash with one of the game's.</summary>
    private static long NewShowId() => InstanceIdFactory.GenerateId(InstanceIdType.Default);

    private static void Hook(Type type, string method, Type[] parameters, string prefix)
    {
        var isHooked = _hooks!.Patch(typeof(ShowRelay), type, method, parameters, prefix: prefix, finalizer: nameof(Leave),
            done: $"hooked {type.Name}.{method}", consequence: $"friends don't see {method}");

        if (isHooked) Hooked++;
    }

    /// <summary>Every hooked call goes one level deeper here; <see cref="Leave"/>, its finalizer, comes back up.</summary>
    private static bool ShouldSend(bool isLogicOnly)
    {
        var isOutermost = _depth == 0;

        _depth++;

        if (Sink == null || !isOutermost) return false;

        return _isInLogicUpdate || !isLogicOnly;
    }

    private static void Send(ShowEvent? shown)
    {
        if (shown != null) Sink?.Invoke(shown);
    }

    /// <summary>
    /// Logs the first failure of each hook, then only every so often with a count, since the same one can repeat every
    /// frame. Counting by hook keeps one that fails all the time from hiding a different one.
    /// </summary>
    private static void Failed(string hook, Exception ex)
    {
        if (FailureCounts.Note(hook) is not { } count) return;

        var what = count == 1 ? $"{SendingFailure} ({hook})" : $"{SendingFailure} ({hook}, {count} times so far)";

        _hooks?.Fail(what, ex);
    }

    private static long? LogicId(AgentModel? model) => model == null || model.logicInstanceId == 0 ? null : model.logicInstanceId;

    private static long? LogicIdOfModel(long showId) => LogicId(GameSingleton.Existing<BattleShowWorld>()?._AgentModelManager?.GetAgentModel(showId));

    private static Pose PoseOf(Vector3 spot, Quaternion facing) => Game.PoseOf(spot, facing);

    // ---- Hooks ----

    private static void EnterLogicUpdate()
    {
        // Nothing in the logic update runs inside a show call, so this also fixes the count if a finalizer was ever missed.
        _depth = 0;
        _isInLogicUpdate = true;
    }

    private static void LeaveLogicUpdate() => _isInLogicUpdate = false;

    private static void Leave()
    {
        if (_depth > 0) _depth--;
    }

    private static void BeforeMoveGear(AgentModel __instance, int __0)
    {
        if (!ShouldSend(isLogicOnly: false)) return;

        try
        {
            Send(LogicId(__instance) is { } agent ? new MoveGear(agent, __0) : null);
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforeMoveGear), ex);
        }
    }

    private static void BeforeTriggerAnimation(AgentModel __instance, AniState __0)
    {
        if (!ShouldSend(isLogicOnly: true)) return;

        try
        {
            Send(LogicId(__instance) is { } agent ? new TriggerState(agent, (int)__0) : null);
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforeTriggerAnimation), ex);
        }
    }

    private static void BeforeSetAnimation(AgentModel __instance, AniState __0, bool __1)
    {
        if (!ShouldSend(isLogicOnly: false)) return;

        try
        {
            Send(LogicId(__instance) is { } agent ? new SetState(agent, (int)__0, __1) : null);
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforeSetAnimation), ex);
        }
    }

    private static void BeforePlayAnimation(AgentModel __instance, string __0)
    {
        if (!ShouldSend(isLogicOnly: true)) return;

        try
        {
            Send(LogicId(__instance) is { } agent ? new PlayState(agent, __0 ?? "") : null);
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforePlayAnimation), ex);
        }
    }

    private static void BeforeRestoreIdle(AgentModel __instance)
    {
        if (!ShouldSend(isLogicOnly: false)) return;

        try
        {
            Send(LogicId(__instance) is { } agent ? new RestoreIdle(agent) : null);
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforeRestoreIdle), ex);
        }
    }

    private static void BeforePlayAction(long __0, long __1, int __2, long __3, Quaternion __4, Vector3 __5)
    {
        if (!ShouldSend(isLogicOnly: false)) return;

        try
        {
            if (LogicIdOfModel(__0) is not { } agent) return;

            Send(new StartAction(agent, LogicIdOfModel(__1), __2, __3, PoseOf(__5, __4)));
            SentActions.Started(__3);
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforePlayAction), ex);
        }
    }

    /// <summary>The game ends buffs through this call too, and friends never got those, so only ends of actions that went out are sent.</summary>
    private static void BeforeRemoveAction(long __0)
    {
        if (!ShouldSend(isLogicOnly: false)) return;

        try
        {
            if (SentActions.Ended(__0)) Send(new EndAction(__0));
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforeRemoveAction), ex);
        }
    }

    private static void BeforeBreakShow(long __0, string __1)
    {
        if (!ShouldSend(isLogicOnly: false)) return;

        try
        {
            Send(LogicIdOfModel(__0) is { } agent ? new BreakAction(agent, __1 ?? "") : null);
        }
        catch (Exception ex)
        {
            Failed(nameof(BeforeBreakShow), ex);
        }
    }
}
