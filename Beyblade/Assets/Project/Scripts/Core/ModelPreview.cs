using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    /// <summary>Render-scoped equipment studio. The live arena camera, lights and volume
    /// settings are never modified; only the preview camera sees the private mesh stage.</summary>
    public sealed class ModelPreview : MonoBehaviour
    {
        const int Layer = PreviewShowcaseGeometry.ObjectLayer;
        const float HoverAmplitude = .045f;
        const float PedestalScale = .68f;
        const float InitialYaw = 22f;
        Camera _camera;
        VolumeBlender _menuPost;
        RenderTexture _texture;
        // Preserve the live rotating assembly with direct physical part holders.
        // Decorations and lamps are siblings, never part of the equipment hierarchy.
        Transform _stage, _root, _hologram;
        MeshRenderer[] _renderers = System.Array.Empty<MeshRenderer>();
        // A finite set of authored studio ring meshes/materials is reused across
        // selectors; imported meshes are shared, not copied into owned buffers.
        readonly Dictionary<string, Mesh> _studioMeshes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Material> _studioMaterials = new Dictionary<string, Material>();
        readonly PreviewStudioVfx _studioVfx = new PreviewStudioVfx();
        TopPart[] _lastParts;
        GameObject[] _lastPartModels;
        Vector3[] _lastPartDimensions;
        GameObject _lastModel, _lastPedestal;
        Material _metal, _trim, _bright, _dim, _halo;
        Light _key, _rim, _fill;
        Cubemap _studioEnvironment;
        GameObject _pedestal;
        Bounds _frameBounds;
        float _showcaseRadius, _showcaseHalfHeight;
        Vector3 _restPosition, _scaledCenter;
        float _aspect = 4f / 3f, _phase, _yaw, _ringYaw;
        SpinDirection _spinDirection=SpinDirection.Right;
        bool _reducedMotion, _highContrast, _visible, _showcase, _renderScope, _partsPreview;
        VfxQualityTier _previewTier = VfxQualityTier.High;
        bool _textureQualityDirty;
        RawImage _boundPreview;
        int _pixelWidth, _pixelHeight;
        readonly Vector3[] _pixelCorners = new Vector3[4];
        public Texture Texture => _texture;

        /// <summary>Bind a live preview image after its HUD layout is created. The
        /// original texture remains owned by this studio and is resized in place.</summary>
        public void BindPreview(RawImage image)
        {
            if (!image || !_texture || image.texture != _texture) return;
            _boundPreview = image;
            var fitter = image.GetComponent<AspectRatioFitter>();
            if (fitter) fitter.enabled = false;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            RefreshBoundSize();
        }

        void RefreshBoundSize()
        {
            if (!_visible || !_boundPreview || !_boundPreview.isActiveAndEnabled ||
                _boundPreview.texture != _texture) return;
            var canvas = _boundPreview.canvas;
            if (!canvas) return;
            _boundPreview.rectTransform.GetWorldCorners(_pixelCorners);
            Camera screenCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 origin = RectTransformUtility.WorldToScreenPoint(screenCamera, _pixelCorners[0]);
            Vector2 right = RectTransformUtility.WorldToScreenPoint(screenCamera, _pixelCorners[3]);
            Vector2 up = RectTransformUtility.WorldToScreenPoint(screenCamera, _pixelCorners[1]);
            int width = Mathf.RoundToInt(Vector2.Distance(origin, right));
            int height = Mathf.RoundToInt(Vector2.Distance(origin, up));
            if (width <= 1 || height <= 1 || (width == _pixelWidth && height == _pixelHeight)) return;
            _pixelWidth = width;
            _pixelHeight = height;
            ResizeTexture();
            if (_stage) Frame();
        }

        public void SetShowcase(GameObject pedestal, bool highContrast = false)
        {
            // Applies the optional pedestal on the next assembled-top preview.
            _pedestal = pedestal;
            SetHighContrast(highContrast);
        }

        public void SetHighContrast(bool enabled)
        {
            _highContrast = enabled;
            _studioVfx.SetContrast(enabled);
            ApplyPalette();
        }

        public void SetReducedMotion(bool enabled)
        {
            _reducedMotion = enabled;
            if (enabled)
            {
                _phase = 0f;
                _yaw = InitialYaw;
                _ringYaw = 0f;
                Pose();
                _studioVfx.Tick(0f, true);
            }
        }

        /// <summary>Choose the visible rotation direction without recreating the assembled preview.</summary>
        public void SetSpinDirection(SpinDirection direction) => _spinDirection=direction;

        /// <summary>Optional display aspect. Keeps the same Texture object on resize so
        /// existing RawImage references remain valid. Defaults to 4:3.</summary>
        public void SetPreviewAspect(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            aspect = Mathf.Clamp(aspect, .65f, 2.4f);
            if (Mathf.Abs(aspect - _aspect) < .001f) return;
            _aspect = aspect;
            if (!_texture) return;
            ResizeTexture();
            if (_stage) Frame();
        }

        void OnEnable()
        {
            VfxQualitySettings.Changed += ApplyQuality;
            RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
            RenderPipelineManager.endCameraRendering += EndCameraRendering;
            ApplyQuality();
        }

        void OnDisable()
        {
            VfxQualitySettings.Changed -= ApplyQuality;
            RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= EndCameraRendering;
            Hide();
        }

        void BeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            // Keep the assembly active and inspectable between frames, but only allow
            // rendering/lighting during the preview camera's own render scope.
            SetRenderScope(_visible && camera == _camera);
        }

        void EndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera) SetRenderScope(false);
        }

        void SetRenderScope(bool enabled)
        {
            if (_renderScope == enabled) return;
            _renderScope = enabled;
            foreach (var renderer in _renderers)
                if (renderer) renderer.forceRenderingOff = !enabled;
            if (_key) _key.enabled = enabled;
            if (_rim) _rim.enabled = enabled && _previewTier != VfxQualityTier.Low;
            if (_fill) _fill.enabled = enabled;
        }

        void Ensure()
        {
            if (_camera) return;
            _texture = new RenderTexture(1024, 768, 24, RenderTextureFormat.ARGB32)
            {
                name = "Equipment preview", filterMode = FilterMode.Bilinear,
                useMipMap = false, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp
            };
            var go = new GameObject("Equipment preview camera", typeof(Camera));
            go.transform.SetParent(transform, false);
            _camera = go.GetComponent<Camera>();
            _camera.enabled = false;
            _camera.targetTexture = _texture;
            _camera.cullingMask = 1 << Layer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.orthographic = true;
            _camera.nearClipPlane = .05f;
            _camera.farClipPlane = 40f;
            _camera.depth = -100f;
            _camera.allowHDR = true;
            _camera.allowMSAA = true;
            _camera.useOcclusionCulling = false;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.volumeLayerMask = 0;
            // Studio geometry and soft effects need no sampled scene color
            // or depth texture. Keep these extra arena copies disabled.
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.requiresColorOption = CameraOverrideOption.Off;
            _menuPost = go.AddComponent<VolumeBlender>();
            _menuPost.SetPresentationEnabled(false);
            _menuPost.Initialize(_camera, Layer, VfxRenderProfile.Menu);
            ResizeTexture();
            ApplyPalette();
        }

        void ResizeTexture()
        {
            _textureQualityDirty = false;
            // At 4:3 use 1024x768; widen to 1280 or increase height for portrait.
            int width = Mathf.Clamp(Mathf.RoundToInt(768f * _aspect), 640, 1280);
            int height = Mathf.Clamp(Mathf.RoundToInt(width / _aspect), 320, 1024);
            if (_pixelWidth > 0 && _pixelHeight > 0)
            {
                width = _pixelWidth;
                height = _pixelHeight;
            }
            float scale = VfxQualitySettings.Scale(.667f, .833f, 1f, 1f);
            int cap = Mathf.Max(1, Mathf.Min(4096, SystemInfo.maxTextureSize));
            scale = Mathf.Min(scale, cap / (float)Mathf.Max(width, height));
            width = Mathf.Max(1, Mathf.RoundToInt(width * scale));
            height = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
            { msaaSamples = VfxQualitySettings.Budget(1, 2, 4, 4), useMipMap = false, autoGenerateMips = false };
            int samples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
            if (_texture.IsCreated() && _texture.width == width && _texture.height == height &&
                _texture.antiAliasing == samples)
            {
                _camera.aspect = width / (float)height;
                return;
            }
            _texture.Release();
            _texture.width = width; _texture.height = height;
            _texture.antiAliasing = samples;
            _texture.Create();
            _camera.aspect = width / (float)height;
        }

        void ApplyQuality()
        {
            // Post-only changes are handled by VolumeBlender independently.
            var tier = VfxQualitySettings.Tier;
            if (_previewTier == tier) return;
            _previewTier = tier;
            _studioVfx.ApplyQuality();
            if (_rim) _rim.enabled = _renderScope && tier != VfxQualityTier.Low;
            _textureQualityDirty = true;
            if (!_texture || !_visible) return;
            ResizeTexture();
            if (_stage) Frame();
        }

        Transform Node(string name, Transform parent)
        {
            var node = new GameObject(name).transform;
            node.gameObject.layer = Layer;
            node.SetParent(parent, false);
            return node;
        }

        void BeginStage(bool showcase)
        {
            Ensure();
            Hide();
            ReleaseStage();
            _showcase = showcase;
            _stage = Node("Equipment preview stage", transform);
            _stage.gameObject.SetActive(false);
            // Measure the centimetre-scale imported parts close to the origin;
            // relocate only after normalization to avoid precision loss.
            _stage.position = Vector3.zero;
            _stage.rotation = Quaternion.identity;
            _root = Node("Preview model", _stage);
            _phase = 0f;
            _yaw = InitialYaw;
            _ringYaw = 0f;
            _restPosition = Vector3.zero;
            _scaledCenter = Vector3.zero;
            BuildLights();
        }

        static bool CompleteAssembly(TopPart[] parts)
        {
            if (parts == null || parts.Length != 3) return false;
            int kinds = 0;
            foreach (var part in parts)
            {
                if (!part || !part.Model) return false;
                kinds |= 1 << (int)part.Kind;
            }
            return kinds == 7;
        }

        public Texture ShowParts(TopPart[] parts) => ShowParts(parts, CompleteAssembly(parts));

        public Texture ShowParts(TopPart[] parts, bool showcase)
        {
            showcase = showcase && CompleteAssembly(parts);
            if (MatchesParts(parts, showcase)) return ResumeStage();
            // Hide() is also called by ordinary menu refreshes. Compare actual
            // equipment before releasing the old stage, not the visibility flag.
            bool swap = showcase && _showcase && _partsPreview && _stage &&
                EquipmentChanged(parts);
            float oldYaw = _yaw, oldPhase = _phase, oldRingYaw = _ringYaw;
            BeginStage(showcase);
            _partsPreview = true;
            RememberParts(parts);
            float height = 0f;
            if (parts != null)
            {
                // Stack physical tip, ratchet, blade. Fit each real imported mesh to
                // the catalog dimensions; correct its lateral and vertical authored pivot.
                for (int kind = (int)PartKind.Tip; kind >= (int)PartKind.Blade; kind--)
                foreach (var part in parts)
                {
                    if (!part || !part.Model || (int)part.Kind != kind) continue;
                    var holder = Node(part.DisplayName, _root);
                    holder.localPosition = Vector3.up * height;
                    var mesh = PreviewShowcaseGeometry.CopyMeshes(part.Model, holder);
                    if (mesh && PreviewShowcaseGeometry.TryBounds(holder, mesh, out var bounds))
                    {
                        // Authored radial envelope is measured about the assembly axis
                        // in the imported model's units. A diagonal lobe can have a
                        // much smaller X/Z AABB extent than its actual outer radius.
                        bool authored = PreviewShowcaseGeometry.ValidAuthoredRadius(part.AuthoredVisualRadius, bounds);
                        float radial = authored ? part.AuthoredVisualRadius : Mathf.Max(bounds.extents.x, bounds.extents.z);
                        float horizontal = Mathf.Max(.001f, part.Radius) / Mathf.Max(radial, .00001f);
                        holder.localScale = new Vector3(horizontal,
                            Mathf.Max(.001f, part.Height) / Mathf.Max(bounds.size.y, .00001f), horizontal);
                        mesh.localPosition -= authored ? Vector3.up * bounds.min.y :
                            new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    }
                    height += Mathf.Max(.001f, part.Height);
                }
            }
            if (swap && !_reducedMotion)
            {
                _yaw = oldYaw;
                _phase = oldPhase;
                _ringYaw = oldRingYaw;
            }
            FinishStage();
            if (swap && !_reducedMotion && !_highContrast) _studioVfx.TriggerSwap();
            return _texture;
        }

        public Texture ShowModel(GameObject model)
        {
            if (_stage && !_partsPreview && _lastModel == model) return ResumeStage();
            BeginStage(false);
            _lastModel = model;
            PreviewShowcaseGeometry.CopyMeshes(model, _root);
            FinishStage();
            return _texture;
        }

        // The coordinator hides the preview before every UI Show(), even when
        // changing only a label, spin direction, difficulty or lab input.
        // Reuse the current real mesh stage when its visual inputs are unchanged.
        bool MatchesParts(TopPart[] parts, bool showcase)
        {
            if (!_stage || !_partsPreview || _showcase != showcase ||
                (showcase && _lastPedestal != _pedestal) ||
                parts == null || _lastParts == null || parts.Length != _lastParts.Length) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                if (p != _lastParts[i] || (p && (p.Model != _lastPartModels[i] ||
                    !Dimensions(p).Equals(_lastPartDimensions[i])))) return false;
            }
            return true;
        }

        static Vector3 Dimensions(TopPart p) => new Vector3(p.Radius, p.Height, p.AuthoredVisualRadius);

        bool EquipmentChanged(TopPart[] parts)
        {
            if (parts == null || _lastParts == null || parts.Length != _lastParts.Length) return false;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != _lastParts[i] ||
                    (parts[i] && parts[i].Model != _lastPartModels[i])) return true;
            return false;
        }

        void RememberParts(TopPart[] parts)
        {
            _lastPedestal = _pedestal;
            if (parts == null) return;
            _lastParts = (TopPart[])parts.Clone();
            _lastPartModels = new GameObject[parts.Length];
            _lastPartDimensions = new Vector3[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (parts[i])
                {
                    _lastPartModels[i] = parts[i].Model;
                    _lastPartDimensions[i] = Dimensions(parts[i]);
                }
        }

        Texture ResumeStage()
        {
            ApplyQuality();
            if (_textureQualityDirty || !_texture.IsCreated())
            {
                ResizeTexture();
                Frame();
            }
            _visible = true;
            _stage.gameObject.SetActive(true);
            _camera.enabled = isActiveAndEnabled;
            if (_menuPost) _menuPost.SetPresentationEnabled(_camera.enabled);
            return _texture;
        }

        void FinishStage()
        {
            Bounds centered = new Bounds(Vector3.zero, Vector3.one * .1f);
            if (PreviewShowcaseGeometry.TryBounds(_root, _root, out var raw))
            {
                float largest = Mathf.Max(raw.size.y, Mathf.Max(raw.size.x, raw.size.z));
                float scale = (_showcase ? 3.0f : 2.8f) / Mathf.Max(largest, .00001f);
                _root.localScale = Vector3.one * scale;
                _scaledCenter = raw.center * scale;
                centered = new Bounds(Vector3.zero, raw.size * scale);
            }
            if (_showcase)
            {
                BuildPedestal();
                // Close the unused floating gap, keeping the tip above every reticle
                // even at the bottom of its hover cycle.
                _restPosition = Vector3.up * (.59f * PedestalScale + .10f + centered.extents.y);
                _showcaseRadius = Mathf.Sqrt(centered.extents.x * centered.extents.x +
                    centered.extents.z * centered.extents.z);
                _showcaseHalfHeight = centered.extents.y + HoverAmplitude;
                Color accent = Color.cyan;
                if (_lastParts != null)
                    foreach (var part in _lastParts)
                        if (part && part.Kind == PartKind.Blade) { accent = part.Accent; break; }
                _studioVfx.Build(_stage, accent);
            }
            _frameBounds = PreviewShowcaseGeometry.SweptBounds(centered, _restPosition, _showcase ? HoverAmplitude : 0);
            if (_showcase)
            {
                // A fixed envelope includes every hologram yaw and the entire pedestal.
                _frameBounds.Encapsulate(new Bounds(new Vector3(0, .29f, 0) * PedestalScale,
                    new Vector3(3.55f, .72f, 3.55f) * PedestalScale));
            }
            Pose();
            _stage.position = new Vector3(1000, 0, 1000);
            BuildStudioReflection();
            LiftImportedMaterialReadability();
            if (_textureQualityDirty || !_texture.IsCreated()) ResizeTexture();
            Frame();
            ApplyPalette();
            _visible = true;
            _renderers = _stage.GetComponentsInChildren<MeshRenderer>(true);
            // Newly created components default to rendering enabled; force the
            // initial transition even if the previous stage was already hidden.
            _renderScope = true;
            SetRenderScope(false);
            _stage.gameObject.SetActive(true);
            _camera.enabled = isActiveAndEnabled;
            if (_menuPost) _menuPost.SetPresentationEnabled(_camera.enabled);
        }

        void BuildLights()
        {
            _key = Lamp("Studio key", new Vector3(-2.6f, 4.4f, -3.1f), new Color(.98f, .98f, 1f), 48f);
            _rim = Lamp("Studio rim", new Vector3(2.5f, 3.5f, 3.0f), new Color(.58f, .79f, 1f), 34f);
            _fill = Lamp("Studio fill", new Vector3(2.7f, 3.4f, -2.6f), new Color(1f, .94f, .84f), 32f);
        }

        void BuildStudioReflection()
        {
            if (!_studioEnvironment) _studioEnvironment = PreviewShowcaseGeometry.StudioEnvironment();
            if (!_studioEnvironment) return;
            // A local custom probe, never a scene-wide sky or reflection override.
            var node = Node("Studio reflection", _stage);
            node.localPosition = Vector3.up;
            var probe = node.gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = _studioEnvironment;
            probe.size = new Vector3(10, 10, 10);
            probe.blendDistance = 0f;
            probe.importance = 100;
            probe.intensity = 1.45f;
            probe.boxProjection = false;
            probe.cullingMask = 1 << Layer;
            foreach (var renderer in _stage.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
                renderer.probeAnchor = node;
            }
        }

        // Keep the actual imported shared materials and all authored textures.
        // A private per-submesh property block lifts very metallic dark surfaces
        // into a readable studio presentation and prevents emissive inlays from
        // obscuring their sculpted edges. The battle and catalog assets are untouched.
        void LiftImportedMaterialReadability()
        {
            var block = new MaterialPropertyBlock();
            foreach (var renderer in _stage.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool model = renderer.transform.IsChildOf(_root);
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || _studioMaterials.ContainsValue(material)) continue;
                    block.Clear();
                    renderer.GetPropertyBlock(block, i);
                    if (model && material.HasProperty("_Metallic"))
                        block.SetFloat("_Metallic", Mathf.Min(.70f, material.GetFloat("_Metallic")));
                    if (material.HasProperty("_EmissionColor"))
                    {
                        var emission = material.GetColor("_EmissionColor");
                        float max = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b));
                        float limit = model ? .85f : .30f;
                        if (max > limit) block.SetColor("_EmissionColor", emission * (limit / max));
                    }
                    renderer.SetPropertyBlock(block, i);
                }
            }
        }

        Light Lamp(string name, Vector3 position, Color color, float intensity)
        {
            var t = Node(name, _stage);
            t.localPosition = position;
            var light = t.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = 12f;
            light.shadows = LightShadows.None;
            light.cullingMask = 1 << Layer;
            // URP reads UniversalAdditionalLightData.renderingLayers, not just
            // Light.renderingLayerMask; synchronize both to the studio renderers.
            light.GetUniversalAdditionalLightData().renderingLayers = PreviewShowcaseGeometry.LightLayer;
            light.renderingLayerMask = (int)PreviewShowcaseGeometry.LightLayer;
            return light;
        }

        Material StudioMaterial(string name, bool luminous)
        {
            if (_studioMaterials.TryGetValue(name, out var cached) && cached) return cached;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", luminous ? .05f : .65f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", luminous ? .45f : .72f);
            if (luminous) m.EnableKeyword("_EMISSION");
            _studioMaterials[name] = m;
            return m;
        }

        void Ring(string name, Transform parent, Material material, float radius, float inner,
            float y, float thickness, int segments, float coverage)
        {
            var node = Node(name, parent);
            node.localPosition = Vector3.up * y;
            // Every name is a fixed studio ring with immutable dimensions.
            if (!_studioMeshes.TryGetValue(name, out var mesh) || !mesh)
            {
                mesh = PreviewShowcaseGeometry.Annulus(radius, inner, thickness, segments, coverage);
                mesh.UploadMeshData(true);
                _studioMeshes[name] = mesh;
            }
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            PreviewShowcaseGeometry.Configure(renderer);
        }

        void BuildPedestal()
        {
            _metal = StudioMaterial("Preview dark alloy", false);
            _trim = StudioMaterial("Preview brushed trim", false);
            _bright = StudioMaterial("Preview luminous cyan", true);
            _dim = StudioMaterial("Preview luminous blue", true);
            _halo = StudioMaterial("Preview halo edge", true);

            // Low six-sided foundation extends around the original pedestal;
            // the existing imported asset and its transform are retained.
            var hex = Node("Hex showcase foundation", _stage);
            if (!_studioMeshes.TryGetValue("Hex showcase foundation", out var hexMesh) || !hexMesh)
            {
                hexMesh = PreviewStudioVfx.HexSkirt();
                hexMesh.UploadMeshData(true);
                _studioMeshes["Hex showcase foundation"] = hexMesh;
            }
            hex.gameObject.AddComponent<MeshFilter>().sharedMesh = hexMesh;
            var hexRenderer = hex.gameObject.AddComponent<MeshRenderer>();
            hexRenderer.sharedMaterial = _trim;
            PreviewShowcaseGeometry.Configure(hexRenderer);
            var trace = Node("Hex luminous perimeter", _stage);
            if (!_studioMeshes.TryGetValue("Hex luminous perimeter", out var traceMesh) || !traceMesh)
            {
                traceMesh = PreviewStudioVfx.HexTrace();
                traceMesh.UploadMeshData(true);
                _studioMeshes["Hex luminous perimeter"] = traceMesh;
            }
            trace.gameObject.AddComponent<MeshFilter>().sharedMesh = traceMesh;
            var traceRenderer = trace.gameObject.AddComponent<MeshRenderer>();
            traceRenderer.sharedMaterial = _bright;
            PreviewShowcaseGeometry.Configure(traceRenderer);

            var baseRoot = Node("Showcase pedestal", _stage);
            bool authored = false;
            if (_pedestal)
            {
                var model = PreviewShowcaseGeometry.CopyMeshes(_pedestal, baseRoot);
                if (model && PreviewShowcaseGeometry.TryBounds(baseRoot, model, out var bounds))
                {
                    float diameter = Mathf.Max(bounds.size.x, bounds.size.z);
                    if (diameter > .00001f && bounds.size.y > .00001f)
                    {
                        model.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                        baseRoot.localScale = new Vector3(3.1f / diameter, .34f / bounds.size.y, 3.1f / diameter);
                        authored = true;
                    }
                }
                if (!authored && model) model.gameObject.SetActive(false);
            }
            if (!authored)
            {
                Ring("Lower alloy disc", baseRoot, _metal, 1.53f, 0, 0, .13f, 16, 1);
                Ring("Raised brushed rim", baseRoot, _trim, 1.46f, 0, .13f, .08f, 16, 1);
                Ring("Pedestal upper deck", baseRoot, _metal, 1.33f, 0, .21f, .12f, 16, 1);
                Ring("Inset luminous core", baseRoot, _dim, .73f, .60f, .332f, .016f, 12, 1);
            }
            // Real segmented meshes, stacked luminous bands; no post-process bloom
            // or transparent particles are needed for a readable holographic silhouette.
            Ring("Pedestal perimeter trace", _stage, _bright, 1.55f, 1.51f, .135f, .018f, 16, .91f);
            Ring("Deck luminous trace", _stage, _bright, 1.24f, 1.20f, .355f, .018f, 12, .82f);
            _hologram = Node("Segmented holographic rings", _stage);
            Ring("Outer hologram", _hologram, _dim, 1.68f, 1.61f, .40f, .014f, 12, .72f);
            Ring("Outer halo", _hologram, _halo, 1.71f, 1.69f, .40f, .008f, 12, .72f);
            Ring("Inner hologram", _hologram, _bright, 1.05f, 1.00f, .48f, .018f, 8, .68f);
            Ring("Central suspended reticle", _hologram, _dim, .43f, .39f, .57f, .012f, 4, .65f);
            // Scale only decoration siblings, never the physical part holders.
            baseRoot.localScale *= PedestalScale;
            _hologram.localScale *= PedestalScale;
            foreach (string name in new[] { "Pedestal perimeter trace", "Deck luminous trace" })
            {
                var ring = _stage.Find(name);
                ring.localPosition *= PedestalScale;
                ring.localScale *= PedestalScale;
            }
        }

        static void Tint(Material material, Color color, float emission = 0f)
        {
            if (!material) return;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * emission);
        }

        void ApplyPalette()
        {
            if (_camera) _camera.backgroundColor = _highContrast ? new Color(.006f, .012f, .025f) : new Color(.025f, .045f, .085f);
            Tint(_metal, _highContrast ? new Color(.15f, .20f, .28f) : new Color(.045f, .075f, .12f));
            Tint(_trim, new Color(.25f, .36f, .48f));
            Tint(_bright, _highContrast ? new Color(.24f, .65f, .78f) : new Color(.045f, .36f, .55f), .65f);
            Tint(_dim, _highContrast ? new Color(.10f, .35f, .62f) : new Color(.025f, .16f, .36f), .45f);
            Tint(_halo, _highContrast ? new Color(.075f, .23f, .38f) : new Color(.02f, .09f, .19f), .25f);
            if (_key) _key.intensity = _highContrast ? 55f : 48f;
            if (_fill) _fill.intensity = _highContrast ? 38f : 32f;
        }

        void Frame()
        {
            float pitch = !_showcase ? 3.6f : Mathf.Lerp(6.4f, 3.8f, Mathf.InverseLerp(.72f, 2.4f, _camera.aspect));
            var rotation = Quaternion.LookRotation(new Vector3(-3.1f, -pitch, 5.5f));
            float radius = Mathf.Max(.1f, _frameBounds.extents.magnitude);
            Vector3 localCenter = _frameBounds.center;
            if (_showcase)
            {
                // Project the two separate yaw-swept cylinders, not an oversized
                // box that combines the highest top and widest pedestal corners.
                // Mesh AABB corners are conservatively contained for every yaw.
                float baseRadius = 1.775f * Mathf.Sqrt(2f) * PedestalScale;
                Vector3 up = rotation * Vector3.up;
                float horizontalUp = Mathf.Sqrt(up.x * up.x + up.z * up.z);
                float low = Mathf.Min(-baseRadius * horizontalUp,
                    (_restPosition.y - _showcaseHalfHeight) * up.y - _showcaseRadius * horizontalUp);
                float high = Mathf.Max(.65f * PedestalScale * up.y + baseRadius * horizontalUp,
                    (_restPosition.y + _showcaseHalfHeight) * up.y + _showcaseRadius * horizontalUp);
                float centerY = (low + high) * .5f;
                localCenter += up * (centerY - Vector3.Dot(localCenter, up));
                _camera.orthographicSize = Mathf.Max((high - low) * .5f,
                    Mathf.Max(baseRadius, _showcaseRadius) / _camera.aspect) * 1.055f;
            }
            else _camera.orthographicSize = PreviewShowcaseGeometry.OrthographicSize(_frameBounds, rotation, _camera.aspect, 1.08f);
            Vector3 center = _stage.TransformPoint(localCenter);
            _camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * (radius * 3f + 3f), rotation);
        }

        void Pose()
        {
            if (!_root) return;
            _root.localRotation = Quaternion.Euler(0, _yaw, 0);
            // Rotate about the measured centre while preserving the authored direct
            // holder hierarchy and each part's original stack height.
            _root.localPosition = _restPosition - _root.localRotation * _scaledCenter +
                Vector3.up * (_showcase ? Mathf.Sin(_phase) * HoverAmplitude : 0);
            if (_hologram) _hologram.localRotation = Quaternion.Euler(0, _ringYaw, 0);
        }

        public void Hide()
        {
            _visible = false;
            _boundPreview = null;
            if (_pixelWidth > 0 || _pixelHeight > 0)
            {
                _pixelWidth = _pixelHeight = 0;
                _textureQualityDirty = true;
            }
            _studioVfx.ClearSwap();
            if (_menuPost) _menuPost.SetPresentationEnabled(false);
            if (_camera) _camera.enabled = false;
            SetRenderScope(false);
            if (_stage) _stage.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!_visible || _reducedMotion || !_root) return;
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            _yaw = Mathf.Repeat(_yaw + (_showcase ? 19f : 24f) * dt * (_spinDirection==SpinDirection.Left?-1f:1f), 360f);
            _phase = Mathf.Repeat(_phase + dt * 1.7f, Mathf.PI * 2f);
            _ringYaw = Mathf.Repeat(_ringYaw - 6.65f * dt, 360f);
            Pose();
            if (_showcase) _studioVfx.Tick(Time.unscaledDeltaTime, false);
        }

        void LateUpdate() => RefreshBoundSize();

        void ReleaseStage()
        {
            _studioVfx.ClearStage();
            if (_stage)
            {
                _stage.gameObject.SetActive(false);
                Destroy(_stage.gameObject);
            }
            _stage = _root = _hologram = null;
            _renderers = System.Array.Empty<MeshRenderer>();
            _metal = _trim = _bright = _dim = _halo = null;
            _key = _rim = _fill = null;
            _lastParts = null;
            _lastPartModels = null;
            _lastPartDimensions = null;
            _lastModel = _lastPedestal = null;
            _partsPreview = false;
        }

        void OnDestroy()
        {
            Hide();
            ReleaseStage();
            if (_camera) { _camera.targetTexture = null; Destroy(_camera.gameObject); }
            if (_texture) { _texture.Release(); Destroy(_texture); }
            if (_studioEnvironment) Destroy(_studioEnvironment);
            _studioVfx.Dispose();
            foreach (var mesh in _studioMeshes.Values) if (mesh) Destroy(mesh);
            foreach (var material in _studioMaterials.Values) if (material) Destroy(material);
            _studioMeshes.Clear();
            _studioMaterials.Clear();
        }
    }
}
