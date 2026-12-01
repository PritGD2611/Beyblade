using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        private RectTransform careerRival;

        // A non-interactive briefing card; the existing dock and scroll retain ownership of input.
        public void ShowCareerBrief(string heading, string detail)
        {
            ClearCareerRival();
            if (screen != Screen.Menu) return;
            careerRival = Region(content, "Career mission briefing", Vector2.zero, Vector2.one);
            careerRival.SetSiblingIndex(menuBody.transform.GetSiblingIndex());
            var sizing = careerRival.gameObject.AddComponent<LayoutElement>();
            sizing.minHeight = sizing.preferredHeight = 104;
            var surface = HomePanel(careerRival, "Mission surface", Vector2.zero, Vector2.one);
            HomeText(surface, "Mission heading", heading, new Vector2(.03f,.57f), new Vector2(.97f,.98f), 29, Gold, TextAnchor.MiddleLeft, true);
            HomeText(surface, "Mission detail", detail, new Vector2(.03f,.04f), new Vector2(.97f,.57f), 22, Ink, TextAnchor.MiddleLeft, false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
        }

        // A deliberate reveal rather than another setup caption. The imported assembly
        // animates in the existing motion-aware preview; all overlay elements are static.
        public void ShowCareerRivalIntro(string rival, string encounter, string equipment, string venue)
        {
            ClearCareerRival();
            if (screen != Screen.Menu) return;
            careerRival = Region(content, "Career rival reveal", Vector2.zero, Vector2.one);
            careerRival.SetSiblingIndex(menuBody.transform.GetSiblingIndex());
            var sizing = careerRival.gameObject.AddComponent<LayoutElement>();
            sizing.minHeight = sizing.preferredHeight = 190;
            var surface = HomePanel(careerRival, "Rival reveal surface", Vector2.zero, Vector2.one);
            Image(Region(surface, "Rival gold rail", new Vector2(.01f,.09f), new Vector2(.018f,.91f)), Gold, false);
            HomeText(surface, "Rival reveal kicker", "CIRCUIT  /  RIVAL REVEAL", new Vector2(.045f,.77f), new Vector2(.96f,.98f), 23, Cyan, TextAnchor.MiddleLeft, true);
            HomeText(surface, "Rival hero name", rival.ToUpperInvariant(), new Vector2(.045f,.44f), new Vector2(.96f,.78f), 45, Gold, TextAnchor.MiddleLeft, true);
            Image(Region(surface, "Rival equipment divider", new Vector2(.045f,.43f), new Vector2(.96f,.44f)), Gold, false);
            HomeText(surface, "Rival round", encounter, new Vector2(.045f,.24f), new Vector2(.96f,.43f), 24, Ink, TextAnchor.MiddleLeft, true);
            HomeText(surface, "Rival loadout and venue", equipment + "  •  " + venue, new Vector2(.045f,.025f), new Vector2(.96f,.24f), 20, Muted, TextAnchor.MiddleLeft, false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
        }

        private void ClearCareerRival()
        {
            if (!careerRival) return;
            careerRival.gameObject.SetActive(false);
            Destroy(careerRival.gameObject);
            careerRival = null;
        }
    }
}
