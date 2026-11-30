using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>
/// The characters this mod makes: friends' characters on the host, and every friend's character on a friend's copy.
/// The game only expects one player character, so these hooks keep the extra ones from hearing the player's clicks,
/// ending the game when they die, landing in the save, or stealing the camera.
/// </summary>
internal static class Bodies
{
    private const string Registering = "making a character hear only the events every agent hears";
    private const string SkippingDeath = "skipping the game over for a friend's character";
    private const string LeavingOutOfSave = "leaving friends' characters out of the save";
    private const string PuttingBack = "putting friends' characters back after the save";
    private const string FixingCamera = "keeping the camera on the player";
    private const string TakingOverUpdate = "updating a friend's character as the player";
    private const string GivingBackUpdate = "giving the player back after a friend's update";

    private static readonly HashSet<long> Made = new();

    // Dead friends' characters taken out of the world. Their names stay in ByName, so a friend who joins again gets a
    // new character instead of the old one brought back from the kept file.
    private static readonly HashSet<long> Removed = new();

    // A friend who joins again by the same name gets the same character back, even after the host stopped hosting.
    private static readonly Dictionary<string, long> ByName = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> NoNames = new();

    private static PatchKit? _hooks;
    private static Action<string> _log = _ => { };
    private static AgentManager? _agents;
    private static IntPtr _world;
    private static bool _isCreating;

    /// <summary>True when every hook that keeps an extra character harmless is in.</summary>
    public static bool IsReady { get; private set; }

    /// <summary>
    /// The character a save names as the player. On the host it is the host's character; on a friend's copy it is the
    /// host's character too, so a save the friend's game makes looks like the host's.
    /// </summary>
    public static long SavedPlayer { get; private set; }

    /// <summary>A character this mod made for a friend died. The game skipped the game over it would have had.</summary>
    public static event Action<long>? FriendDied;

    public static void Apply(PatchKit hooks, Action<string> log)
    {
        _hooks = hooks;
        _log = log;

        var isRegisterHooked = hooks.Patch(typeof(Bodies), typeof(LeadingRole), nameof(LeadingRole.OnEventRegister), new[] { typeof(EventDispatcher) },
            prefix: nameof(SkipPlayerEvents), done: "hooked LeadingRole.OnEventRegister", consequence: "friends can't join");
        var isDeathHooked = hooks.Patch(typeof(Bodies), typeof(LeadingRole), nameof(LeadingRole.OnStateDead), Type.EmptyTypes,
            prefix: nameof(KeepGameGoing), done: "hooked LeadingRole.OnStateDead", consequence: "friends can't join");
        var isSaveHooked = hooks.Patch(typeof(Bodies), typeof(AgentManager), nameof(AgentManager.SaveGame), new[] { typeof(SaveChildData), typeof(int) },
            prefix: nameof(LeaveOutOfSave), finalizer: nameof(PutBackAfterSave), done: "hooked AgentManager.SaveGame", consequence: "friends can't join");
        var isUpdateHooked = hooks.Patch(typeof(Bodies), typeof(LeadingRole), nameof(LeadingRole.Update), new[] { typeof(float), typeof(float) },
            prefix: nameof(TakeOverForUpdate), finalizer: nameof(GiveBackAfterUpdate), done: "hooked LeadingRole.Update", consequence: "friends can't join");

        hooks.Patch(typeof(Bodies), typeof(LeadingRole), nameof(LeadingRole.OnModelCompleted), new[] { typeof(TransformComponent), typeof(Transform) },
            postfix: nameof(KeepCameraOnYou), done: "hooked LeadingRole.OnModelCompleted", consequence: "the camera may follow a friend's character for a moment");

        IsReady = isRegisterHooked && isDeathHooked && isSaveHooked && isUpdateHooked;
    }

    /// <summary>
    /// Starts keeping track for this world. When the world changed since the last call, the characters made in the
    /// old one are forgotten, and the current player becomes the one saves name.
    /// </summary>
    public static void Use(AgentManager agents)
    {
        var world = Game.WorldPointer;

        if (world == _world && _agents != null) return;

        Made.Clear();
        ByName.Clear();
        Removed.Clear();
        _world = world;
        _agents = agents;
        SavedPlayer = agents._LeadingRoleId_k__BackingField;
    }

    public static void Forget()
    {
        Made.Clear();
        ByName.Clear();
        Removed.Clear();
        _agents = null;
        _world = IntPtr.Zero;
        SavedPlayer = 0;
    }

    public static bool IsMade(long id) => IsCurrent && Made.Contains(id);

    /// <summary>Every character made for a friend in this world.</summary>
    public static IReadOnlyCollection<long> FriendCharacters => IsCurrent ? Made : Array.Empty<long>();

    /// <summary>The character last made for a friend by this name in this world.</summary>
    public static long? Named(string name) => IsCurrent && ByName.TryGetValue(name, out var id) ? id : null;

    public static void Name(string name, long id) => ByName[name] = id;

    /// <summary>Every friend's character in the host's world, by the name its friend joined with.</summary>
    public static IReadOnlyDictionary<string, long> Names => IsCurrent ? ByName : NoNames;

    /// <summary>
    /// The character the game treats as the player right now. The host's game asks for "the player" in many places, so
    /// while it runs something for a friend it puts that friend's character here and then puts the host back.
    /// </summary>
    public static long Seat
    {
        get => IsCurrent && _agents is { } agents ? agents._LeadingRoleId_k__BackingField : 0;
        set
        {
            if (IsCurrent && value != 0 && _agents is { } agents) agents._LeadingRoleId_k__BackingField = value;
        }
    }

    /// <summary>The game object of a character in the loaded run, or zero when there is none.</summary>
    public static IntPtr CharacterPointer(long id) => IsCurrent && id != 0 && _agents?.GetAgent(id) is { } agent ? agent.Pointer : IntPtr.Zero;

    /// <summary>Makes a player character that hears only what every agent hears. Call <see cref="Use"/> first.</summary>
    public static LeadingRole? Create(AgentManager agents, int configId, int map, Vector3 birth, Quaternion facing, WorldStateType state)
    {
        Use(agents);
        _isCreating = true;

        LeadingRole? made;

        try
        {
            made = agents.CreateLeadingRole(configId, map, birth, facing, state);
        }
        finally
        {
            _isCreating = false;
        }

        if (made == null) return null;

        Made.Add(made.InstanceId);
        Game.StartCameraFix();

        return made;
    }

    /// <summary>
    /// Takes a dead friend's character out of the world. The game has no remove call for a player character, so this
    /// does what AgentManager.RemoveDynamicNpc does for a visitor: out of both agent lists, its parts torn down, its
    /// action machine stopped, and its model taken off the screen. False when it is no dead friend's character, or it
    /// sits in the player's seat right now.
    /// </summary>
    public static bool Remove(long id)
    {
        if (!IsMade(id) || _agents is not { } agents || id == agents._LeadingRoleId_k__BackingField) return false;
        if (agents.GetAgent(id)?.TryCast<LeadingRole>() is not { IsDead: true } role) return false;

        TakeOut(agents, role);

        return true;
    }

    /// <summary>
    /// On a friend's copy: takes away another player's character after the host took the dead one out of its world.
    /// The copy here may not show as dead, since only the host runs the death, and it may have come in the host's save
    /// instead of being made here. False when it is the player's own character here.
    /// </summary>
    public static bool RemoveCopy(AgentManager agents, LeadingRole role)
    {
        var id = role.InstanceId;

        if (id == agents._LeadingRoleId_k__BackingField) return false;

        TakeOut(agents, role);

        return true;
    }

    private static void TakeOut(AgentManager agents, LeadingRole role)
    {
        var id = role.InstanceId;
        var show = role._ShowInstanceId_k__BackingField;

        agents._agentList_k__BackingField?.Remove(role);
        agents._agentDictionary_k__BackingField?.Remove(id);
        Made.Remove(id);
        Removed.Add(id);
        role.OnDestroy();
        EventDispatcherTools.NotifyGlobal<long>(EnumNotify_Action.KillFsm, id);
        EventDispatcherTools.NotifyGlobal<long>(EnumNotify_Furniture.DestroyBagFurnitureShow, show);
        _log($"Took character {id} out of the world");
    }

    /// <summary>True when <see cref="Remove"/> took this character out of the loaded world.</summary>
    public static bool WasRemoved(long id) => IsCurrent && Removed.Contains(id);

    private static bool IsCurrent => _agents != null && _world != IntPtr.Zero && Game.WorldPointer == _world;

    // ---- Hooks ----

    /// <summary>
    /// While a character is being made, only BaseAgent's events are registered (model loading, time pause). The
    /// LeadingRole ones are global (the player's clicks, map jumps, furniture orders), and it must not hear them.
    /// </summary>
    private static bool SkipPlayerEvents(LeadingRole __instance, EventDispatcher dispatcher)
    {
        if (!_isCreating) return true;

        try
        {
            Game.RegisterBaseEvents(__instance, dispatcher);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Registering, ex);
        }

        return false;
    }

    /// <summary>A friend's character dying never ends the game for the host.</summary>
    private static bool KeepGameGoing(LeadingRole __instance)
    {
        try
        {
            if (!IsMade(__instance.InstanceId)) return true;

            _log($"Character {__instance.InstanceId} died; its game over was skipped");
            FriendDied?.Invoke(__instance.InstanceId);

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SkippingDeath, ex);

            return true;
        }
    }

    /// <summary>
    /// Takes the characters this mod made out of the agent list for the save, and names <see cref="SavedPlayer"/> as
    /// the player, since the game saves the player apart from the other agents.
    /// </summary>
    private static void LeaveOutOfSave(AgentManager __instance, out SaveSwap? __state)
    {
        __state = null;

        if (Made.Count == 0) return;

        try
        {
            if (!IsCurrent || __instance.Pointer != _agents!.Pointer || __instance._agentList_k__BackingField is not { } list) return;

            var removed = new List<BaseAgent>();

            // Kept before any are taken out, so the ones taken out before a failure still go back after the save.
            __state = new SaveSwap(removed, __instance._LeadingRoleId_k__BackingField);

            foreach (var id in Made)
            {
                if (__instance.GetAgent(id) is { } body && list.Remove(body)) removed.Add(body);
            }

            if (SavedPlayer != 0) __instance._LeadingRoleId_k__BackingField = SavedPlayer;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(LeavingOutOfSave, ex);
        }
    }

    private static void PutBackAfterSave(AgentManager __instance, SaveSwap? __state)
    {
        if (__state == null) return;

        try
        {
            var list = __instance._agentList_k__BackingField;

            foreach (var body in __state.Removed) list?.Add(body);

            __instance._LeadingRoleId_k__BackingField = __state.Player;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(PuttingBack, ex);
        }
    }

    private static void KeepCameraOnYou(LeadingRole __instance)
    {
        if (Made.Count == 0) return;

        try
        {
            if (!IsMade(__instance.InstanceId)) return;

            Game.StartCameraFix();
            Game.PointCameraAtPlayer();
        }
        catch (Exception ex)
        {
            _hooks?.Fail(FixingCamera, ex);
        }
    }

    /// <summary>
    /// A made character's update runs with it in the player's seat, so what the game does for "the player" (needs,
    /// actions, walking) happens to that character.
    /// </summary>
    private static void TakeOverForUpdate(LeadingRole __instance, out long __state)
    {
        __state = 0;

        if (Made.Count == 0) return;

        try
        {
            var id = __instance.InstanceId;

            if (!IsMade(id) || _agents!._LeadingRoleId_k__BackingField == id) return;

            __state = _agents._LeadingRoleId_k__BackingField;
            _agents._LeadingRoleId_k__BackingField = id;
        }
        catch (Exception ex)
        {
            __state = 0;
            _hooks?.Fail(TakingOverUpdate, ex);
        }
    }

    private static void GiveBackAfterUpdate(long __state)
    {
        if (__state == 0) return;

        try
        {
            if (_agents != null) _agents._LeadingRoleId_k__BackingField = __state;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(GivingBackUpdate, ex);
        }
    }

    /// <summary>What a save hook changed and must put back: the characters taken out of the list, and the player before the save.</summary>
    private sealed record SaveSwap(List<BaseAgent> Removed, long Player);
}
