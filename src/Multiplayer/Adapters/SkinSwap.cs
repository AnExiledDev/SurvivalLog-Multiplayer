using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.Battle.Show;
using GameCore.Scripts;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Multiplayer.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Multiplayer.Adapters;

/// <summary>
/// Shows each player's pick from <see cref="Skins.All"/> on their character. A character model's moving part is one
/// child holding only an Animator, with the mesh under it. The swap hides that child, puts a copy of the picked
/// model's child beside it, and points the model at the copy. The game finds the moving part by the name "Root", so
/// the copy takes that name. It is undone before the game keeps the model for reuse.
/// </summary>
internal static class SkinSwap
{
    private const string Showing = "showing a skin on a new character model";
    private const string PuttingBack = "putting a character model's look back before the game keeps it";
    private const string ModelFolder = "Assets/RuntimeAssets/Prefabs/Model/";
    private const string MovingPart = "Root";
    private const string HiddenPart = "Root (hidden)";
    private static readonly Dictionary<long, int> Wanted = new();
    private static readonly Dictionary<long, Shown> ShownOn = new();
    private static readonly HashSet<(long Body, int Row)> Failed = new();
    private static readonly Dictionary<int, GameObject> Prefabs = new();
    private static readonly List<long> Changed = new();
    private static PatchKit? _hooks;
    private static Action<string> _log = _ => { };
    private static readonly Failures ShowFailures = new(line => _log(line));
    private static readonly Failures PutBackFailures = new(line => _log(line));
    private static readonly Failures UndoFailures = new(line => _log(line));
    private static readonly Failures AnimatorFailures = new(line => _log(line));

    /// <summary>True when both hooks are in. Without the one that undoes a swap, a swapped model would go back to the game changed.</summary>
    public static bool IsReady { get; private set; }

    public static void Apply(PatchKit hooks, Action<string> log)
    {
        _hooks = hooks;
        _log = log;

        var isReadyHooked = hooks.Patch(typeof(SkinSwap), typeof(LeadingRole), nameof(LeadingRole.OnModelCompleted), new[] { typeof(TransformComponent), typeof(Transform) },
            postfix: nameof(ShowOnNewModel), done: "hooked LeadingRole.OnModelCompleted for skins", consequence: "skins won't show");
        var isDestroyHooked = hooks.Patch(typeof(SkinSwap), typeof(AgentModel), nameof(AgentModel.OnDestroy), Type.EmptyTypes,
            prefix: nameof(PutBackBeforeKeeping), done: "hooked AgentModel.OnDestroy", consequence: "skins won't show");

        IsReady = isReadyHooked && isDestroyHooked;
    }

    /// <summary>
    /// Shows <paramref name="looks"/>, a row of <see cref="Skins.All"/> for each character by this copy's id, and puts
    /// back the characters no longer listed. A character without a model yet gets its look once the model is made.
    /// </summary>
    public static void Show(IReadOnlyDictionary<long, int> looks)
    {
        if (!IsReady || IsSame(looks)) return;

        Changed.Clear();

        foreach (var (body, shown) in ShownOn)
        {
            if (!looks.TryGetValue(body, out var row) || row != shown.Row) Changed.Add(body);
        }

        foreach (var body in Changed) PutBack(body);

        Wanted.Clear();

        foreach (var (body, row) in looks)
        {
            Wanted[body] = row;
            ShowOn(body, row);
        }
    }

    /// <summary>Puts every character's look back and forgets the picks, so the next session starts fresh.</summary>
    public static void Clear()
    {
        Changed.Clear();
        Changed.AddRange(ShownOn.Keys);

        foreach (var body in Changed) PutBack(body);

        Wanted.Clear();
        Failed.Clear();
        ShowFailures.Reset();
        PutBackFailures.Reset();
        UndoFailures.Reset();
        AnimatorFailures.Reset();
    }

    private static bool IsSame(IReadOnlyDictionary<long, int> looks)
    {
        if (looks.Count != Wanted.Count) return false;

        foreach (var (body, row) in looks)
        {
            if (!Wanted.TryGetValue(body, out var wanted) || wanted != row) return false;
        }

        return true;
    }

    private static void ShowOn(long body, int row)
    {
        if (Failed.Contains((body, row)) || ModelOf(body) is not { } model || model.Obj == null) return;

        if (ShownOn.TryGetValue(body, out var shown))
        {
            if (shown.Row == row && shown.Model.Pointer == model.Pointer) return;

            PutBack(body);
        }

        try
        {
            // A character already made from the picked model only needs remembering.
            var swap = model.configId == row ? null : Swap.Make(model, PrefabOf(row));

            ShownOn[body] = new Shown(row, model, swap);
        }
        catch (Exception e)
        {
            Failed.Add((body, row));

            ShowFailures.Note($"show skin {Skins.SettingFor(row)} on character {body}", e);
        }
    }

    private static void PutBack(long body)
    {
        if (!ShownOn.Remove(body, out var shown)) return;

        try
        {
            shown.Swap?.Undo();
        }
        catch (Exception e)
        {
            PutBackFailures.Note($"put back the look of character {body}", e);
        }
    }

    private static AgentModel? ModelOf(long body) =>
        GameSingleton.Existing<BattleShowWorld>()?._AgentModelManager?.GetAgentModelByLogicInstanceId(body);

    /// <summary>The picked model as the game loaded it. It is the game's copy, so it is only ever copied from.</summary>
    private static GameObject PrefabOf(int row)
    {
        if (Prefabs.TryGetValue(row, out var kept) && kept != null) return kept;

        var skin = Skins.Of(row) ?? throw new InvalidOperationException($"Row {row} isn't a skin");
        var prefab = BattleResource.LoadPrefabWithFallback(ModelFolder + skin.Model);

        if (prefab == null) throw new InvalidOperationException($"The game has no model at {skin.Model}");

        Prefabs[row] = prefab;

        return prefab;
    }

    // The game made a character's model and set it up. Its look goes on now, so it never shows the old one. A look that
    // failed on the character's last model is tried again on this one.
    private static void ShowOnNewModel(LeadingRole __instance)
    {
        try
        {
            if (!Wanted.TryGetValue(__instance.InstanceId, out var row)) return;

            Failed.Remove((__instance.InstanceId, row));
            ShowOn(__instance.InstanceId, row);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Showing, ex);
        }
    }

    // The game keeps a destroyed model to reuse for the next character made from it, so the swap comes off first.
    private static void PutBackBeforeKeeping(AgentModel __instance)
    {
        try
        {
            if (ShownOn.Count == 0 || BodyShownOn(__instance) is not { } body) return;

            PutBack(body);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(PuttingBack, ex);
        }
    }

    private static long? BodyShownOn(AgentModel model)
    {
        foreach (var (body, shown) in ShownOn)
        {
            if (shown.Model.Pointer == model.Pointer) return body;
        }

        return null;
    }

    private sealed record Shown(int Row, AgentModel Model, Swap? Swap);

    /// <summary>One model wearing another model's moving part, and what it takes to put its moving part back.</summary>
    private sealed class Swap
    {
        private readonly AgentModel _model;
        private readonly ModelAnimator _parts;
        private readonly Animator _own;
        private readonly Animator _worn;
        private readonly SkinnedMeshRenderer[] _ownSkinneds;
        private readonly MeshRenderer[] _ownRenderers;
        private bool _isWorn;

        private Swap(AgentModel model, ModelAnimator parts, Animator own, Animator worn)
        {
            _model = model;
            _parts = parts;
            _own = own;
            _worn = worn;
            _ownSkinneds = ToArray(parts.Skinneds);
            _ownRenderers = ToArray(parts.Renderers);
        }

        public static Swap Make(AgentModel model, GameObject prefab)
        {
            var parts = model._Animator_k__BackingField;

            if (parts == null || parts.AnimatorPlayer is not { } own || own == null) throw new InvalidOperationException("The model has no Animator");

            var root = model.Obj.transform;

            if (own.transform.parent != root) throw new InvalidOperationException($"The model's Animator is on {own.name}, not a child of {root.name}");

            var copy = Object.Instantiate(MovingPartOf(prefab).gameObject, root, false);
            Swap? swap = null;

            try
            {
                swap = new Swap(model, parts, own, copy.GetComponent<Animator>());
                swap.Dress(copy.transform);
                swap.WearCopy();

                return swap;
            }
            catch
            {
                if (swap is null) Discard(copy);
                else swap.UndoAfterFailure();

                throw;
            }
        }

        public void Undo()
        {
            // The game destroyed the moving part the model came with. The copy is what the model moves with now, so it stays.
            if (_own == null) return;

            _own.name = MovingPart;
            _own.gameObject.SetActive(true);
            _own.enabled = true;

            if (_isWorn && _worn != null)
            {
                MoveLike(_worn.transform, _own.transform);
                CopyState(_worn, _own);
            }

            if (_parts != null)
            {
                _parts.AnimatorPlayer = _own;
                Refill(_parts.Skinneds, _ownSkinneds);
                Refill(_parts.Renderers, _ownRenderers);
            }

            if (_worn != null) Discard(_worn.gameObject);

            Refresh(hidden: null);
            ShowLikeModel(_own.transform);
            CatchUp(_own);
        }

        /// <summary>Takes back a swap that broke halfway, keeping the error that broke it.</summary>
        private void UndoAfterFailure()
        {
            try
            {
                Undo();
            }
            catch (Exception e)
            {
                UndoFailures.Note("take back a skin that failed", e.Message);
            }
        }

        /// <summary>Takes the copy off the model first, so a model the game keeps holds none of it while it waits to be destroyed.</summary>
        private static void Discard(GameObject copy)
        {
            copy.transform.SetParent(null, false);
            copy.SetActive(false);
            Object.Destroy(copy);
        }

        /// <summary>Makes the copy look like part of the model: its layer, its outline and rain bits, its place and its pose.</summary>
        private void Dress(Transform copy)
        {
            var layer = _own.gameObject.layer;

            foreach (var part in copy.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;

            if (_own.GetComponentInChildren<Renderer>(true) is { } ownLook && ownLook != null)
            {
                foreach (var look in copy.GetComponentsInChildren<Renderer>(true)) look.renderingLayerMask = ownLook.renderingLayerMask;
            }

            MoveLike(_own.transform, copy);

            _worn.enabled = true;
            _worn.runtimeAnimatorController = _own.runtimeAnimatorController;
            _worn.applyRootMotion = _own.applyRootMotion;
            _worn.cullingMode = _own.cullingMode;
            _worn.updateMode = _own.updateMode;
            _worn.speed = _own.speed;
            _worn.keepAnimatorStateOnDisable = _own.keepAnimatorStateOnDisable;
            CopyState(_own, _worn);
        }

        /// <summary>Hides the model's moving part and points the model at the copy.</summary>
        private void WearCopy()
        {
            var ownPart = _own.transform;

            _isWorn = true;
            _own.name = HiddenPart;
            _own.gameObject.SetActive(false);
            _worn.name = MovingPart;
            _parts.AnimatorPlayer = _worn;
            Refill(_parts.Skinneds, Kept(_ownSkinneds, ownPart, _worn.GetComponentsInChildren<SkinnedMeshRenderer>(true)));
            Refill(_parts.Renderers, Kept(_ownRenderers, ownPart, _worn.GetComponentsInChildren<MeshRenderer>(true)));
            Refresh(hidden: ownPart);
            ShowLikeModel(_worn.transform);
            CatchUp(_worn);
        }

        /// <summary>
        /// Points the model's floor visibility, rain and action effects at the parts it shows now. The game gathers
        /// these once when the model is made.
        /// </summary>
        private void Refresh(Transform? hidden)
        {
            var shown = new List<Renderer>();

            foreach (var look in _model.CollectRenderersForFloorVisibility())
            {
                if (look != null && (hidden == null || !look.transform.IsChildOf(hidden))) shown.Add(look);
            }

            _model._renderers = new Il2CppReferenceArray<Renderer>(shown.ToArray());
            _model._roleRainRenderers?.Clear();

            if (_model._roleRainWet > 0) _model.ApplyRoleRainWet(_model._roleRainWet);

            // Found again from the new head the next time an action shows an effect.
            _model.actionVfxFollowBone = null;
        }

        /// <summary>Shows or hides the part's renderers the way the model's are, for a character on another floor.</summary>
        private void ShowLikeModel(Transform part)
        {
            foreach (var look in part.GetComponentsInChildren<Renderer>(true)) look.enabled = _model._renderersVisible;
        }

        /// <summary>Poses the animator now, even when the game is paused and it won't run, then lets the game turn it on or off.</summary>
        private void CatchUp(Animator animator)
        {
            animator.enabled = true;
            animator.Update(0f);
            _model.SyncAnimatorEnabled();
        }

        private static Transform MovingPartOf(GameObject prefab)
        {
            var root = prefab.transform;

            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);

                if (child.GetComponent<Animator>() != null) return child;
            }

            throw new InvalidOperationException($"{prefab.name} has no child with an Animator");
        }

        /// <summary>
        /// Puts <paramref name="to"/> where <paramref name="from"/> is now, since the game moves the moving part for
        /// some poses, like sleeping. Each model keeps its size.
        /// </summary>
        private static void MoveLike(Transform from, Transform to)
        {
            to.localPosition = from.localPosition;
            to.localRotation = from.localRotation;
        }

        /// <summary>Copies what the animator is doing: its values and each layer's state, weight and time.</summary>
        private static void CopyState(Animator from, Animator to)
        {
            try
            {
                foreach (var value in from.parameters)
                {
                    switch (value.type)
                    {
                        case AnimatorControllerParameterType.Float:
                            to.SetFloat(value.nameHash, from.GetFloat(value.nameHash));
                            break;
                        case AnimatorControllerParameterType.Int:
                            to.SetInteger(value.nameHash, from.GetInteger(value.nameHash));
                            break;
                        case AnimatorControllerParameterType.Bool:
                            to.SetBool(value.nameHash, from.GetBool(value.nameHash));
                            break;
                    }
                }

                var layers = Math.Min(from.layerCount, to.layerCount);

                for (var layer = 0; layer < layers; layer++)
                {
                    var state = from.GetCurrentAnimatorStateInfo(layer);

                    to.SetLayerWeight(layer, from.GetLayerWeight(layer));
                    to.Play(state.fullPathHash, layer, state.normalizedTime);
                }
            }
            catch (Exception e)
            {
                // The new part still works without it: it starts from the controller's first state for a moment.
                AnimatorFailures.Note("copy what the animator was doing", e.Message);
            }
        }

        /// <summary>The renderers the model had outside its moving part, then the copy's.</summary>
        private static T[] Kept<T>(T[] own, Transform ownPart, IEnumerable<T> copy) where T : Renderer
        {
            var kept = new List<T>();

            foreach (var look in own)
            {
                if (look != null && !look.transform.IsChildOf(ownPart)) kept.Add(look);
            }

            kept.AddRange(copy);

            return kept.ToArray();
        }

        private static T[] ToArray<T>(Il2CppSystem.Collections.Generic.List<T>? list) where T : Object
        {
            if (list == null) return Array.Empty<T>();

            var items = new T[list.Count];

            for (var i = 0; i < items.Length; i++) items[i] = list[i];

            return items;
        }

        private static void Refill<T>(Il2CppSystem.Collections.Generic.List<T>? list, T[] items) where T : Object
        {
            if (list == null) return;

            list.Clear();

            foreach (var item in items) list.Add(item);
        }
    }
}
