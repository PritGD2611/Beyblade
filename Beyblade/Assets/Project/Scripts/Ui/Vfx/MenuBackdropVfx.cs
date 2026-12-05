using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    /// <summary>Stage-independent, original menu decoration on the existing backdrop Image.
    /// Shader animation needs no per-frame C# work and respects the Image's normal visibility.</summary>
    internal sealed class MenuBackdropVfx : MonoBehaviour
    {
        static readonly int Decorate = Shader.PropertyToID("_Decorate");
        static readonly int Motion = Shader.PropertyToID("_Motion");
        static readonly int Contrast = Shader.PropertyToID("_HighContrast");
        Image _image;
        Material _material, _previous;
        internal bool Ready => _material;
        internal bool DecorationEnabled { get; private set; }
        internal bool MotionEnabled { get; private set; }

        internal void Initialize(Image image)
        {
            if (_material || !image) return;
            _image = image;
            var shader = Resources.Load<Shader>("BCSMenuBackdrop");
            if (!shader || !shader.isSupported) return;
            _previous = image.material;
            _material = new Material(shader) { name = "Menu backdrop (HUD instance)" };
            image.material = _material;
        }

        internal void SetPresentation(bool highContrast, bool reducedMotion, bool visible)
        {
            DecorationEnabled = visible && !highContrast;
            MotionEnabled = DecorationEnabled && !reducedMotion;
            if (!_material) return;
            _material.SetFloat(Decorate, DecorationEnabled ? 1f : 0f);
            _material.SetFloat(Motion, MotionEnabled ? 1f : 0f);
            _material.SetFloat(Contrast, highContrast ? 1f : 0f);
        }

        void OnDestroy()
        {
            if (_image && _image.material == _material) _image.material = _previous;
            if (_material) Destroy(_material);
        }
    }
}
