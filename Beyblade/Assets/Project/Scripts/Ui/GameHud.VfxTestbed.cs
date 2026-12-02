using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        bool _vfxTestbedLayout;
        static readonly Vector2 VfxTestbedAnchorMin = new Vector2(.625f, .025f);
        static readonly Vector2 VfxTestbedAnchorMax = new Vector2(.995f, .975f);

        // The actual arena camera uses the left 62% of the output. Keep the
        // ordinary masked, keyboard-navigable menu and action instances on the right.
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
            if (menuShell.anchorMin == VfxTestbedAnchorMin && menuShell.anchorMax == VfxTestbedAnchorMax) return;
            menuShell.anchorMin = VfxTestbedAnchorMin;
            menuShell.anchorMax = VfxTestbedAnchorMax;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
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
