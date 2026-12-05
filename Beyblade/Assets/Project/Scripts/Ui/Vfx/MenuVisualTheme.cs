using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        private MenuBackdropVfx menuVisualBackdrop;
        private bool menuReducedMotion;
        private bool menuBackdropMotion = true;

        private void InstallMenuBackdropVfx(Image backdrop)
        {
            menuVisualBackdrop = backdrop.gameObject.AddComponent<MenuBackdropVfx>();
            menuVisualBackdrop.Initialize(backdrop);
            menuVisualBackdrop.SetPresentation(highContrast, menuReducedMotion, menuBackdropMotion);
        }

        private void InstallMenuButtonVfx(Button button)
        {
            var effect = button.gameObject.AddComponent<MenuButtonVfx>();
            effect.Initialize(button, highContrast, menuReducedMotion);
        }

        // Called by the existing accessibility coordinator. This is a session presentation
        // setting, not a second preference or a separate persistence path.
        private void SetMenuReducedMotion(bool enabled)
        {
            if (menuReducedMotion == enabled) return;
            menuReducedMotion = enabled;
            RefreshMenuVisualAccessibility();
        }

        private void RefreshMenuVisualAccessibility()
        {
            if (menuVisualBackdrop)
                menuVisualBackdrop.SetPresentation(highContrast, menuReducedMotion, menuBackdropMotion);
            foreach (var button in buttons)
                if (button && button.TryGetComponent<MenuButtonVfx>(out var effect))
                    effect.SetAccessibility(highContrast, menuReducedMotion);
        }

        // Result layout uses the actual arena as its background. When false, the
        // shader returns exactly the existing Image tint/alpha with no decoration.
        private void SetMenuBackdropMotion(bool enabled)
        {
            menuBackdropMotion = enabled;
            if (menuVisualBackdrop)
                menuVisualBackdrop.SetPresentation(highContrast, menuReducedMotion, enabled);
        }
    }
}
