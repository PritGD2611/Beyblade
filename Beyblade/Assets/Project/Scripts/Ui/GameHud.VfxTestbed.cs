using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        bool _vfxTestbedLayout;
        // Keep the ordinary masked, keyboard-navigable action instances in the
        // controls pane. Tall displays use a full-width pane below the arena.
        internal void SetVfxTestbedLayout(bool enabled)
        {
            _vfxTestbedLayout = enabled;
            if (!menuBackdrop || !menuShell) return;
            if (enabled)
            {
                menuBackdrop.color = Color.clear;
                SetMenuBackdropMotion(false);
                RefreshVfxTestbedLayout();
            }
            else
            {
                menuBackdrop.color = Theme(new Color32(7, 13, 23, 218));
                SetMenuBackdropMotion(true);
                RestoreMenuShell();
            }
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        // No layout work while the anchors are unchanged. Also repairs a generic
        // menu-shell resize reset without modifying the shared result/menu paths.
        internal void RefreshVfxTestbedLayout()
        {
            if (!_vfxTestbedLayout || !menuShell || screen != Screen.Menu) return;
            if (!ApplyVfxTestbedPane()) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        bool ApplyVfxTestbedPane()
        {
            if (!_vfxTestbedLayout || !menuSafe || !menuShell) return false;
            // ArenaAspect returns the controls in safe-area-local anchors and
            // the paired camera rect in screen coordinates, from one contract.
            ArenaAspect.TestbedLayout(centralSafeArea, lastWidth, lastHeight, out _, out Rect panel);
            Vector2 min = panel.min, max = panel.max;
            if (menuShell.anchorMin == min && menuShell.anchorMax == max) return false;
            menuShell.anchorMin = min;
            menuShell.anchorMax = max;
            return true;
        }

        // Only the status line/body changes after a preview. Reusing the real
        // action objects keeps keyboard selection, scrolling and dispatch intact.
        internal void SetVfxTestbedBody(string body)
        {
            if (!_vfxTestbedLayout || !menuBody) return;
            currentBody = body ?? string.Empty;
            SetText(menuBody, currentBody);
        }
    }
}
