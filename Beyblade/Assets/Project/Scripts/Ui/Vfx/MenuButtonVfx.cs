using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeybladeCombat
{
    /// <summary>Cosmetic emphasis only. Leaves the Selectable, dispatch, hit rectangle,
    /// label, keyboard navigation and original accessible state palette intact.</summary>
    internal sealed class MenuButtonVfx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        Button _button;
        MenuButtonGlassGraphic _glass;
        bool _hover, _pressed, _selected, _highContrast, _reducedMotion;
        float _emphasis;
        internal float Emphasis => _emphasis;

        internal void Initialize(Button button, bool highContrast, bool reducedMotion)
        {
            _button = button;
            if (_glass) return;
            var node = new GameObject("Menu button glass", typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)node.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.SetAsFirstSibling(); // Below text, existing stripe and chrome.
            _glass = node.AddComponent<MenuButtonGlassGraphic>();
            _glass.raycastTarget = false;
            SetAccessibility(highContrast, reducedMotion);
        }

        internal void SetAccessibility(bool highContrast, bool reducedMotion)
        {
            _highContrast = highContrast;
            _reducedMotion = reducedMotion;
            if (_glass) _glass.SetContrast(highContrast);
            Advance(0f, true);
        }

        float Target()
        {
            if (!_button || !_button.IsInteractable() || !_button.isActiveAndEnabled) return 0f;
            if (_pressed) return 1f;
            if (_selected) return .85f;
            if (_hover) return .60f;
            return _highContrast ? 0f : .18f;
        }

        internal void Advance(float dt, bool immediate = false)
        {
            if (!_glass) return;
            var events = EventSystem.current;
            _selected = events != null && events.currentSelectedGameObject == gameObject;
            float target = Target();
            // Reduced motion and high contrast keep all visual state transitions immediate.
            float amount = immediate || _highContrast || _reducedMotion ? target :
                Mathf.MoveTowards(_emphasis, target, Mathf.Max(0f, dt) * 9f);
            if (Mathf.Abs(amount - _emphasis) > .0001f || immediate ||
                Mathf.Abs(_glass.canvasRenderer.GetAlpha() - amount) > .0001f)
            {
                _emphasis = amount;
                _glass.canvasRenderer.SetAlpha(amount);
            }
        }

        void LateUpdate() => Advance(Time.unscaledDeltaTime);

        void Changed()
        {
            if (_highContrast || _reducedMotion) Advance(0f, true);
        }

        public void OnPointerEnter(PointerEventData eventData) { _hover = true; Changed(); }
        public void OnPointerExit(PointerEventData eventData) { _hover = _pressed = false; Changed(); }
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _pressed = true;
            Changed();
        }
        public void OnPointerUp(PointerEventData eventData) { _pressed = false; Changed(); }
        public void OnSelect(BaseEventData eventData) { _selected = true; Changed(); }
        public void OnDeselect(BaseEventData eventData) { _selected = _pressed = false; Changed(); }

        void OnDisable()
        {
            _hover = _pressed = _selected = false;
            _emphasis = 0f;
            if (_glass) _glass.canvasRenderer.SetAlpha(0f);
        }
    }
}
