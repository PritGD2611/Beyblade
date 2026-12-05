using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        /// <summary>The connected lobby uses generated color tags for the stable competitor slots.</summary>
        public void SetOnlineRosterColors(bool enabled)
        {
            Initialize(dispatch);
            menuBody.supportRichText = enabled;
        }

        /// <summary>Uses the existing responsive preview surface with two independent studio textures.</summary>
        public void ShowOnlineLoadout(ModelPreview equipment, ModelPreview arena, TopSpec spec,
            TopSpec? previous, string arenaName, int selectorCount, bool flash)
        {
            Initialize(dispatch);
            ClearPreview();
            if (screen != Screen.Menu || !equipment || !arena || !equipment.Texture || !arena.Texture) return;

            preview = Region(menuSafe, "Online loadout preview", Vector2.zero, Vector2.one);
            var size = preview.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 450f;
            Image(preview, Panel, false);
            AddChrome(preview, false);
            Image(Region(preview, "Online preview accent", new Vector2(0, 1), Vector2.one,
                new Vector2(0, -4), Vector2.zero), Cyan, false);

            // Both live previews remain in the same responsive surface; the arena
            // preview has its own bound studio so part swaps do not reset it.
            var equipmentImage = OnlinePreviewTile(preview, "ASSEMBLED TOP", equipment.Texture,
                new Vector2(0, .51f), new Vector2(.63f, 1));
            var arenaImage = OnlinePreviewTile(preview, arenaName, arena.Texture,
                new Vector2(.63f, .51f), Vector2.one);

            var stats = Region(preview, "Assembled statistics", Vector2.zero, new Vector2(1, .51f),
                new Vector2(12, 10), new Vector2(-12, -4));
            Image(stats, Dark, false);
            var header = Label(Region(stats, "Statistics heading", new Vector2(0, .84f), Vector2.one,
                new Vector2(10, 0), new Vector2(-10, 0)), "STATS  /  CHANGE FROM PREVIOUS", 21, Ink, TextAnchor.MiddleLeft, true);
            FitText(header, 15, 21);

            var prior = previous ?? spec;
            float scale = Mathf.Max(2f, Mathf.Max(Mathf.Max(spec.Attack, spec.Defense), Mathf.Max(spec.Stamina, spec.Balance)));
            scale = Mathf.Max(scale, Mathf.Max(Mathf.Max(prior.Attack, prior.Defense), Mathf.Max(prior.Stamina, prior.Balance)));
            float[] values = { spec.Attack, spec.Defense, spec.Stamina, spec.Balance };
            float[] before = { prior.Attack, prior.Defense, prior.Stamina, prior.Balance };
            string[] names = { "ATTACK", "DEFENSE", "STAMINA", "BALANCE" };
            for (int i = 0; i < names.Length; i++)
                OnlineStatRow(stats, names[i], values[i], before[i], scale, i, flash && previous.HasValue);

            var p = BattleTuning.Current.GetProfile(spec);
            float massDelta = (spec.Mass - prior.Mass) * 1000f;
            string massChange = Mathf.Abs(massDelta) >= .05f ? $" {DeltaArrow(massDelta, "0.#")} g" : "";
            var foot = Label(Region(stats, "Mass and launch range", Vector2.zero, new Vector2(1, .19f),
                new Vector2(10, 0), new Vector2(-10, 0)),
                $"{spec.Mass * 1000f:0.#} g{massChange} • {spec.Direction} spin • {BattleTuning.GetArchetype(spec)}\n{p.MinRpm:N0}–{p.MaxRpm:N0} RPM launch range",
                20, Ink, TextAnchor.MiddleLeft, true);
            FitText(foot, 15, 20);

            Canvas.ForceUpdateCanvases();
            LayoutPreview(true);
            // On compact screens the preview and selectors share the scroll flow;
            // keep the primary selectors accessible in the dock whenever space allows.
            if (!previewSide) preview.SetSiblingIndex(menuBody.transform.GetSiblingIndex());
            if (selectorCount > 0 && (previewSide || menuSafe.rect.height >= 720f))
                PinPrimaryActions(previewSide ? selectorCount : Mathf.Min(4, selectorCount));
            Canvas.ForceUpdateCanvases();
            equipment.BindPreview(equipmentImage);
            arena.BindPreview(arenaImage);
        }

        RawImage OnlinePreviewTile(RectTransform parent, string caption, Texture texture, Vector2 min, Vector2 max)
        {
            var tile = Region(parent, caption + " tile", min, max, new Vector2(8, 4), new Vector2(-8, -8));
            Image(tile, Dark, false);
            FitText(Label(Region(tile, "Preview caption", new Vector2(0, 1), Vector2.one,
                new Vector2(8, -36), new Vector2(-8, -4)), caption, 22, Ink, TextAnchor.MiddleCenter, true), 15, 22);
            var frame = Region(tile, "Preview frame", Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -39));
            var raw = Region(frame, "Preview texture", Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            raw.texture = texture;
            raw.raycastTarget = false;
            return raw;
        }

        void OnlineStatRow(RectTransform parent, string name, float value, float previous, float scale, int index, bool flash)
        {
            float top = .84f - index * .16f;
            var row = Region(parent, name + " row", new Vector2(0, top - .16f), new Vector2(1, top),
                new Vector2(10, 1), new Vector2(-10, -1));
            float delta = value - previous;
            bool changed = Mathf.Abs(delta) >= .005f;
            Color color = changed ? (delta > 0f ? TargetGreen : Orange) : Cyan;
            var nameLabel = Label(Region(row, "Stat name", Vector2.zero, new Vector2(.30f, 1)), name, 19, Ink, TextAnchor.MiddleLeft, true);
            FitText(nameLabel, 15, 19);
            var track = Region(row, "Stat bar (0 to " + scale.ToString("0.##") + ")", new Vector2(.31f, .29f), new Vector2(.68f, .71f));
            Image(track, Line, false);
            var fill = Image(Region(track, "Current value", Vector2.zero,
                new Vector2(Mathf.Clamp01(value / scale), 1)), color, false);
            string valueText = $"{value:F2}" + (changed ? " " + DeltaArrow(delta, "0.00") : "");
            var number = Label(Region(row, "Stat value and delta", new Vector2(.69f, 0), Vector2.one),
                valueText, 19, changed ? color : Ink, TextAnchor.MiddleRight, true);
            FitText(number, 15, 19);
            if (flash && changed && !PresentationReducedMotion && !highContrast) StartCoroutine(FlashOnlineDelta(fill, color));
        }

        static string DeltaArrow(float delta, string format) =>
            (delta > 0f ? "▲ +" : "▼ −") + Mathf.Abs(delta).ToString(format);

        IEnumerator FlashOnlineDelta(Image image, Color color)
        {
            float start = Time.unscaledTime;
            while (image && Time.unscaledTime - start < .45f)
            {
                if (PresentationReducedMotion || highContrast) break;
                image.color = Color.Lerp(Ink, color, (Time.unscaledTime - start) / .45f);
                yield return null;
            }
            if (image) image.color = Theme(color);
        }
    }
}
