using System;
using System.Collections.Generic;
using System.IO;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Show;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Multiplayer.Core;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using UiText = UnityEngine.UI.Text;

namespace Multiplayer.Adapters;

/// <summary>
/// Draws the plate over each other player's character. A plate is a child of the character's head bar, so the game
/// moves it with the character, hides it with the bar on another floor or in a cutscene, and destroys it with the model.
/// </summary>
internal sealed class PlayerPlates
{
    private readonly Action<string> _log;
    private readonly Failures _failures;
    private readonly Dictionary<long, View> _views = new();
    private readonly HashSet<long> _wanted = new();
    private readonly List<long> _gone = new();
    private Art? _art;

    public PlayerPlates(Action<string> log)
    {
        _log = log;
        _failures = new Failures(log);
    }

    /// <summary>Puts each of <paramref name="plates"/> over its character, and takes away the ones no longer listed.</summary>
    public void Show(IReadOnlyList<Plate> plates, int sizePercent)
    {
        _wanted.Clear();

        foreach (var plate in plates)
        {
            _wanted.Add(plate.Body);
            ShowOne(plate, sizePercent);
        }

        _gone.Clear();

        foreach (var body in _views.Keys)
        {
            if (!_wanted.Contains(body)) _gone.Add(body);
        }

        foreach (var body in _gone) Remove(body);
    }

    /// <summary>Takes away every plate. The next session logs its own failures.</summary>
    public void Clear()
    {
        foreach (var view in _views.Values) view.Destroy();

        _views.Clear();
        _failures.Reset();
    }

    private void ShowOne(Plate plate, int sizePercent)
    {
        try
        {
            // A character on another map has no model here, and a head bar can still be loading its picture.
            if (HeadBarOf(plate.Body) is not { _RectTransform_k__BackingField: { } bar } headBar || bar == null)
            {
                Remove(plate.Body);
                return;
            }

            if (!_views.TryGetValue(plate.Body, out var view) || !view.IsOn(bar) || view.SizePercent != sizePercent)
            {
                view?.Destroy();
                view = View.Make(bar, FontOf(headBar), ArtNow(), sizePercent);
                _views[plate.Body] = view;
            }

            view.Fill(plate);
        }
        catch (Exception e)
        {
            Remove(plate.Body);

            _failures.Note($"show the plate over {plate.Name}", e);
        }
    }

    private void Remove(long body)
    {
        if (!_views.Remove(body, out var view)) return;

        view.Destroy();
    }

    private Art ArtNow()
    {
        if (_art is not { IsAlive: true }) _art = Art.Load();

        return _art;
    }

    private static UnitHeadBar? HeadBarOf(long body) =>
        GameSingleton.Existing<BattleShowWorld>()?._AgentModelManager?.GetAgentModelByLogicInstanceId(body)?._headBar_k__BackingField?.TryCast<UnitHeadBar>();

    /// <summary>The font of the head bar's action text, so names in any language draw the way the game draws its own.</summary>
    private static Font FontOf(UnitHeadBar headBar) =>
        headBar._Text_ActionName_k__BackingField?.font is { } font && font != null ? font : throw new InvalidOperationException("The head bar has no action text to take a font from");

    /// <summary>One plate: a dark rounded box with the name, a row of the four bars, and a row with the bag and the ping.</summary>
    private sealed class View
    {
        // The head bar's action text reaches 61 above the bar's middle, so the plate starts just over it.
        private const float Bottom = 62;

        private static readonly Color Back = new(0.07f, 0.08f, 0.10f, 0.72f);
        private static readonly Color Shade = new(0f, 0f, 0f, 0.6f);
        private static readonly Color Number = new(0.86f, 0.88f, 0.90f, 1f);
        private static readonly Color Good = new(0.55f, 0.85f, 0.45f, 1f);
        private static readonly Color Fair = new(0.95f, 0.80f, 0.35f, 1f);
        private static readonly Color Bad = new(1f, 0.42f, 0.38f, 1f);

        private readonly GameObject _root;
        private readonly UiText _name;
        private readonly GameObject _bars;
        private readonly UiText[] _barTexts;
        private readonly GameObject _extras;
        private readonly GameObject _bag;
        private readonly UiText _bagText;
        private readonly GameObject _ping;
        private readonly UiText _pingText;
        private Plate? _filled;

        private View(RectTransform root, Font font, Art art, int sizePercent)
        {
            var scale = sizePercent / 100f;
            int Scaled(float pixels) => Math.Max(1, (int)Math.Round(pixels * scale));

            _root = root.gameObject;
            SizePercent = sizePercent;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, Bottom);

            // First, so the game's icons and talk bubbles over the head draw on top of the plate.
            root.SetAsFirstSibling();

            var back = _root.AddComponent<Image>();

            back.sprite = art.Box;
            back.type = Image.Type.Sliced;
            back.color = Back;
            back.raycastTarget = false;

            var column = _root.AddComponent<VerticalLayoutGroup>();

            column.padding = new RectOffset { left = Scaled(8), right = Scaled(8), top = Scaled(4), bottom = Scaled(5) };
            column.spacing = Scaled(1);
            column.childAlignment = TextAnchor.UpperCenter;
            Stack(column);

            var fit = _root.AddComponent<ContentSizeFitter>();

            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _name = Label(root, font, Scaled(17), FontStyle.Bold, TextAnchor.MiddleCenter);
            _name.color = Color.white;

            var shadow = _name.gameObject.AddComponent<Shadow>();

            shadow.effectColor = Shade;
            shadow.effectDistance = new Vector2(1f, -1f);

            var bars = Row(root, Scaled(8));

            _bars = bars.gameObject;
            _barTexts = new UiText[art.Bars.Length];

            for (var i = 0; i < art.Bars.Length; i++) _barTexts[i] = Cell(bars, art.Bars[i], font, Scaled(15), Scaled(13), Scaled(2)).Text;

            var extras = Row(root, Scaled(10));

            _extras = extras.gameObject;
            (_bag, _bagText) = Cell(extras, art.Bag, font, Scaled(15), Scaled(13), Scaled(2));
            (_ping, _pingText) = Cell(extras, art.Ping, font, Scaled(15), Scaled(13), Scaled(2));
            _bagText.color = Number;
        }

        public int SizePercent { get; }

        /// <summary>Builds a plate on <paramref name="headBar"/>, or leaves nothing behind when building fails.</summary>
        public static View Make(RectTransform headBar, Font font, Art art, int sizePercent)
        {
            var root = Node("Multiplayer plate", headBar);

            try
            {
                return new View(root, font, art, sizePercent);
            }
            catch
            {
                Object.Destroy(root.gameObject);
                throw;
            }
        }

        /// <summary>False once the game destroyed the head bar under this plate, or gave the character a new one.</summary>
        public bool IsOn(RectTransform headBar) => _root != null && _root.transform.parent == headBar;

        public void Fill(Plate plate)
        {
            if (plate == _filled) return;

            _filled = plate;
            _name.text = plate.Name;
            _bars.SetActive(plate.Stats != null);
            _bag.SetActive(plate.Stats != null);
            _ping.SetActive(plate.PingMs != null);
            _extras.SetActive(plate.Stats != null || plate.PingMs != null);

            if (plate.Stats is { } stats)
            {
                FillBar(_barTexts[0], stats.Satiety);
                FillBar(_barTexts[1], stats.Morale);
                FillBar(_barTexts[2], stats.Stamina);
                FillBar(_barTexts[3], stats.Vitality);
                _bagText.text = stats.BagItems.ToString();
            }

            if (plate.PingMs is not { } ms) return;

            _pingText.text = Plates.PingText(ms);
            _pingText.color = Plates.LevelOf(ms) switch
            {
                PingLevel.Good => Good,
                PingLevel.Fair => Fair,
                _ => Bad,
            };
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
        }

        private static void FillBar(UiText text, StatBar bar)
        {
            text.text = Plates.BarText(bar);
            text.color = Plates.IsLow(bar) ? Bad : Number;
        }

        private static RectTransform Node(string name, Transform parent)
        {
            var node = new GameObject(name);
            var rect = node.AddComponent<RectTransform>();

            node.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);

            return rect;
        }

        /// <summary>A row that lines its children up side by side, each at the size it needs.</summary>
        private static RectTransform Row(Transform parent, float spacing)
        {
            var row = Node("Row", parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();

            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            Stack(layout);

            return row;
        }

        /// <summary>An icon with its number beside it.</summary>
        private static (GameObject Cell, UiText Text) Cell(Transform row, Sprite icon, Font font, int iconSize, int textSize, int gap)
        {
            var cell = Row(row, gap);
            var image = Node("Icon", cell).gameObject.AddComponent<Image>();

            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;

            var size = image.gameObject.AddComponent<LayoutElement>();

            size.minWidth = size.preferredWidth = iconSize;
            size.minHeight = size.preferredHeight = iconSize;

            return (cell.gameObject, Label(cell, font, textSize, FontStyle.Normal, TextAnchor.MiddleLeft));
        }

        private static UiText Label(Transform parent, Font font, int size, FontStyle style, TextAnchor alignment)
        {
            var text = Node("Text", parent).gameObject.AddComponent<UiText>();

            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;

            return text;
        }

        /// <summary>Sizes each child to what it needs, without stretching it to fill the row.</summary>
        private static void Stack(HorizontalOrVerticalLayoutGroup layout)
        {
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }
    }

    /// <summary>
    /// The pictures every plate shares, made once. The game frees pictures nothing uses when a scene changes, so these
    /// are marked to stay, and made again if they were freed anyway.
    /// </summary>
    private sealed class Art
    {
        private const int CornerRadius = 6;
        private const int IconSide = 32;

        private readonly List<Object> _made = new();

        private Art()
        {
            try
            {
                var corner = RoundedBox.Size(CornerRadius);

                Box = Picture(RoundedBox.Pixels(CornerRadius), corner, new Vector4(CornerRadius, CornerRadius, CornerRadius, CornerRadius), hasMips: false);
                Bars = new[] { Icon("meat_on_bone"), Icon("brain"), Icon("high_voltage"), Icon("shield") };
                Bag = Icon("backpack");
                Ping = Icon("antenna_bars");
            }
            catch
            {
                // The pictures made before the failure are marked to stay, so nothing else would ever free them.
                Destroy();

                throw;
            }
        }

        public Sprite Box { get; }

        /// <summary>Satiety, Morale, Stamina and Life, in the order the HUD shows them.</summary>
        public Sprite[] Bars { get; }

        public Sprite Bag { get; }

        public Sprite Ping { get; }

        public bool IsAlive => _made.TrueForAll(made => made != null);

        public static Art Load() => new();

        private void Destroy()
        {
            foreach (var made in _made)
            {
                if (made != null) Object.Destroy(made);
            }

            _made.Clear();
        }

        private Sprite Icon(string name)
        {
            using var stream = typeof(PlayerPlates).Assembly.GetManifestResourceStream($"Multiplayer.Icons.{name}.rgba")
                ?? throw new InvalidOperationException($"The {name} icon is missing from the mod");
            using var bytes = new MemoryStream();

            stream.CopyTo(bytes);

            if (bytes.Length != IconSide * IconSide * 4) throw new InvalidOperationException($"The {name} icon has {bytes.Length} bytes, not {IconSide * IconSide * 4}");

            return Picture(bytes.ToArray(), IconSide, Vector4.zero, hasMips: true);
        }

        /// <summary>A sprite from RGBA bytes, rows from the bottom up. <paramref name="border"/> is the part that doesn't stretch.</summary>
        private Sprite Picture(byte[] rgba, int side, Vector4 border, bool hasMips)
        {
            var colors = new Il2CppStructArray<Color32>(side * side);

            for (var i = 0; i < colors.Length; i++) colors[i] = new Color32(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]);

            var texture = new Texture2D(side, side, TextureFormat.RGBA32, hasMips)
            {
                filterMode = hasMips ? FilterMode.Trilinear : FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };

            texture.SetPixels32(colors);
            texture.Apply(hasMips, true);

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, side, side), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);

            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _made.Add(texture);
            _made.Add(sprite);

            return sprite;
        }
    }
}
