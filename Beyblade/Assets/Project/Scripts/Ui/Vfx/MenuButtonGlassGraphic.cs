using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    /// <summary>Masked decorative mesh. Geometry updates only on rect/style changes;
    /// animated emphasis changes the CanvasRenderer alpha, not the mesh or layout.</summary>
    internal sealed class MenuButtonGlassGraphic : MaskableGraphic
    {
        bool _contrast;

        internal void SetContrast(bool value)
        {
            if (_contrast == value) return;
            _contrast = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width < 12f || r.height < 8f) return;
            float left = r.xMin + 5f, right = r.xMax - 5f;
            float top = r.yMax - 2f, bottom = r.yMin + 2f;
            float span = Mathf.Max(0f, right - left);
            float height = top - bottom;
            Color32 glint = _contrast ? new Color32(255,255,255,225) : new Color32(190,236,250,160);
            Color32 fade = new Color32(glint.r, glint.g, glint.b, 0);
            if (!_contrast)
            {
                // A subtle glass highlight under the existing caption, with no
                // texture dependency or extra material instances.
                Color32 glass = new Color32(214,242,255,19);
                Quad(mesh, left, top - height * .38f, right, top, fade, fade, glass, glass);
            }
            float line = _contrast ? 2.5f : 1.6f;
            Quad(mesh, left, top - line, left + span * .30f, top, glint, fade, fade, glint);
            Quad(mesh, right - span * .20f, bottom, right, bottom + line, fade, glint, glint, fade);
            // Visible corners remain away from the label and do not change its contrast.
            Quad(mesh, left, top - Mathf.Min(12f, height * .35f), left + line, top, fade, fade, glint, glint);
            Quad(mesh, right - line, bottom, right, bottom + Mathf.Min(12f, height * .35f), glint, glint, fade, fade);
        }

        static void Quad(VertexHelper mesh, float x0, float y0, float x1, float y1,
            Color32 bl, Color32 br, Color32 tr, Color32 tl)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x0,y0), bl, Vector2.zero);
            mesh.AddVert(new Vector3(x1,y0), br, Vector2.zero);
            mesh.AddVert(new Vector3(x1,y1), tr, Vector2.zero);
            mesh.AddVert(new Vector3(x0,y1), tl, Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }
    }
}
