using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    /// <summary>Static, batched presentation geometry outside the solver's playable rim.
    /// All owned resources and illumination follow the lifetime of the arena stage.</summary>
    internal sealed class ArenaVenue : MonoBehaviour
    {
        // ModelPreview owns layer 31; this layer contains only the optional arena volume.
        internal const int VolumeLayer = 30;
        internal const int GeometryLayer = 0;
        const float Floor = -1.72f;
        readonly List<Mesh> meshes = new();
        readonly List<Material> materials = new();
        Cubemap reflection;
        VolumeBlender _post;
        Light _rimLight;
        internal VolumeBlender Post => _post;
        internal static float InnerRadius(float radius) => Mathf.Max(6.25f, radius + 1.35f);

        internal void Initialize(Camera camera, float radius, bool hasAuthoredEnvironment,ArenaSurfaceVfx surface)
        {
            radius = Mathf.Max(.5f, radius);
            var steel = new Batch();
            var cyan = new Batch();
            var amber = new Batch();
            var ice = new Batch();
            float rim = InnerRadius(radius);
            // A shallow layered plinth and LED ribbons. All near-field decoration
            // is below Y=0 and beyond the playable bowl, including ring-outs.
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f, b = a + 13.1f;
                steel.Arc(rim, rim + .48f, Floor - .055f, a, b);
                steel.Wall(rim + .48f, Floor - .25f, Floor - .055f, a, b);
                (i % 4 == 0 ? amber : cyan).Arc(rim + .05f, rim + .15f, Floor, a, b);
                ice.Arc(rim + .32f, rim + .35f, Floor, a + .6f, b - .6f);
                (i % 4 == 0 ? amber : cyan).Wall(rim + .46f, Floor - .18f, Floor - .08f, a, b);
                steel.Arc(rim + .72f, rim + 1.15f, Floor - .06f, a, b);
                (i % 4 == 2 ? amber : cyan).Arc(rim + .88f, rim + 1.02f, Floor, a + 1f, b - 1f);
                for (int j = 0; j < 3; j++)
                    ice.Arc(rim + 1.25f, rim + 1.42f, Floor - .02f, a + j * 3.1f, a + j * 3.1f + .7f);
            }
            steel.Arc(rim + 1.55f, rim + 1.87f, Floor - .065f, 0, 360);
            cyan.Arc(rim + 1.62f, rim + 1.67f, Floor, 0, 360);
            // Procedural rear amphitheatre: low rows, static spectator-light dots
            // and luminous rail lines. No individual crowd actors or moving props.
            float stands = Mathf.Max(12.35f, rim + 4.3f);
            for (int row = 0; row < 4; row++)
            {
                float r = stands + row * .85f;
                float y = Floor + .32f + row * .55f;
                for (int section = 0; section < 8; section++)
                {
                    float a = 18f + section * 18f, b = a + 15.6f;
                    steel.Arc(r, r + .74f, y, a, b);
                    steel.Wall(r, y - .54f, y, a, b);
                    (section % 3 == 0 ? amber : cyan).Wall(r - .016f, y - .16f, y - .08f, a, b);
                    for (int seat = 0; seat < 11; seat++)
                    {
                        float t = a + .7f + seat * 1.3f;
                        var light = (row + section + seat) % 7 == 0 ? amber :
                            (row + section + seat) % 3 == 0 ? ice : cyan;
                        // Small inward-facing light panels suggest a crowd without
                        // characters, transparency, or a high draw-call count.
                        light.Wall(r + .47f, y + .055f, y + .18f, t, t + .42f);
                    }
                }
            }
            // Rear-only roof trim, segmented like an esports scoreboard fascia.
            for (int i = 0; i < 8; i++)
            {
                float a = 18f + i * 18f, b = a + 15.5f;
                float r = stands + 3.55f;
                float y = Floor + 2.70f;
                steel.Wall(r, y - .48f, y, a, b);
                ice.Wall(r - .015f, y - .10f, y - .045f, a, b);
                (i % 3 == 0 ? amber : cyan).Wall(r - .02f, y - .37f, y - .25f, a + 1, b - 1);
            }
            // A plain fallback floor for missing environment art. Never cover
            // the authored arena or alter the actual bowl mesh.
            if (!hasAuthoredEnvironment)
                steel.Arc(0, Mathf.Max(15f, rim + 3), Floor - .12f, 0, 360);
            // Extra recessed panel marks and fastener-like light ticks use the existing four batches.
            for(int i=0;i<24;i++)
            {
                float a=i*15f+2f;
                steel.Arc(rim+.20f,rim+.29f,Floor+.012f,a,a+1.1f);
                steel.Arc(rim+.20f,rim+.29f,Floor+.012f,a+8f,a+9.1f);
                ice.Arc(rim+1.08f,rim+1.14f,Floor+.008f,a+3f,a+4.2f);
            }
            Create("Venue • dark alloy stage and stands", steel, new Color(.035f,.067f,.10f), Color.black, .65f, .58f,surface.MaterialFor(1));
            Create("Venue • primary LED circuits", cyan, new Color(.035f,.23f,.32f), new Color(.035f,.70f,1.0f)*2.1f, .3f, .25f,surface.MaterialFor(3));
            Create("Venue • secondary LED circuits", amber, new Color(.39f,.16f,.025f), new Color(1f,.32f,.025f)*1.8f, .3f, .25f,surface.MaterialFor(2));
            Create("Venue • ice white micro accents", ice, new Color(.18f,.32f,.42f), new Color(.53f,.79f,1f)*1.25f, .2f, .25f);
            // Finite-range lights cannot illuminate the remote equipment preview.
            // Culling mask also excludes the reserved preview layer.
            // Compensate for distance attenuation in the ten-times visual world:
            // the bowl receives a comparable accent intensity across stadium sizes.
            float lightScale = radius*radius;
            Spot("Venue • blue key", new Vector3(-radius*1.35f, radius*1.55f, -radius*.85f),
                new Color(.59f,.83f,1f), 2.3f*lightScale, radius*4.7f, 68f);
            _rimLight = Spot("Venue • amber rim", new Vector3(radius*1.55f, radius*1.34f, radius*.65f),
                new Color(1f,.76f,.48f), 1.15f*lightScale, radius*4.7f, 68f);
            Spot("Venue • neutral overhead fill", new Vector3(0,radius*1.75f,-radius*.16f),
                new Color(.96f,.98f,1f), 2.2f*lightScale, radius*4.4f, 75f);
            CreateReflection(radius);
            // Stage-scoped post on the actual HDR gameplay camera, including the
            // runtime-created fallback camera. Restore prior settings on hide.
            // No pipeline asset or global RenderSettings changes; no post on previews.
            _post = gameObject.AddComponent<VolumeBlender>();
            _post.Initialize(camera, VolumeLayer, VfxRenderProfile.Battle);
            ApplyQuality();
        }

        Light Spot(string label, Vector3 position, Color tint, float intensity, float range, float angle)
        {
            var go = new GameObject(label,typeof(Light));
            go.layer = GeometryLayer;
            go.transform.SetParent(transform,false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.LookRotation(-position,Vector3.up);
            var light = go.GetComponent<Light>();
            light.type = LightType.Spot;
            light.color = tint;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle*.65f;
            light.cullingMask = 1 << GeometryLayer;
            light.renderingLayerMask = 1;
            light.shadows = LightShadows.None;
            return light;
        }

        void ApplyQuality()
        {
            if (_rimLight) _rimLight.enabled = VfxQualitySettings.Tier != VfxQualityTier.Low;
        }

        void OnEnable()
        {
            VfxQualitySettings.Changed += ApplyQuality;
            ApplyQuality();
        }

        void OnDisable() => VfxQualitySettings.Changed -= ApplyQuality;

        void CreateReflection(float radius)
        {
            // A tiny original low-frequency environment, not a realtime six-face
            // camera capture. The custom probe is confined to the central venue.
            const int size=32;
            bool hdr=SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf);
            reflection=new Cubemap(size,hdr?TextureFormat.RGBAHalf:TextureFormat.RGBA32,true)
            {
                name="Arena blue-amber reflection",filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp
            };
            Vector3 blue=new Vector3(-.85f,.65f,-.25f).normalized;
            Vector3 amber=new Vector3(.85f,.60f,.32f).normalized;
            Vector3 ceiling=new Vector3(0,1,-.2f).normalized;
            var pixels=new Color[size*size];
            var halfPixels=hdr?new ushort[size*size*4]:null;
            for(int face=0;face<6;face++)
            {
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float u=(x+.5f)*2f/size-1f,v=(y+.5f)*2f/size-1f;
                    Vector3 d;
                    switch((CubemapFace)face)
                    {
                        case CubemapFace.PositiveX:d=new Vector3(1,v,-u);break;
                        case CubemapFace.NegativeX:d=new Vector3(-1,v,u);break;
                        case CubemapFace.PositiveY:d=new Vector3(u,1,-v);break;
                        case CubemapFace.NegativeY:d=new Vector3(u,-1,v);break;
                        case CubemapFace.PositiveZ:d=new Vector3(u,v,1);break;
                        default:d=new Vector3(-u,v,-1);break;
                    }
                    d.Normalize();
                    float k=Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d,blue)),12f);
                    float r=Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d,amber)),14f);
                    float f=Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d,ceiling)),9f);
                    // Broad studio panels give metal readable directional reflections;
                    // narrow lobes add highlights without a realtime cubemap render.
                    float strip=Mathf.Pow(Mathf.Clamp01(d.y),3f)*Mathf.Pow(1f-Mathf.Abs(d.x),18f);
                    Color c=new Color(.07f,.10f,.15f)+new Color(.23f,.67f,1.3f)*k+
                        new Color(1.4f,.53f,.12f)*r+new Color(.75f,.83f,.95f)*f+
                        new Color(.70f,.86f,1.15f)*strip;
                    int pixel=y*size+x;
                    if(hdr)
                    {
                        int index=pixel*4;
                        halfPixels[index]=Mathf.FloatToHalf(c.r);
                        halfPixels[index+1]=Mathf.FloatToHalf(c.g);
                        halfPixels[index+2]=Mathf.FloatToHalf(c.b);
                        halfPixels[index+3]=Mathf.FloatToHalf(1f);
                    }
                    else pixels[pixel]=new Color(Mathf.Clamp01(c.r),Mathf.Clamp01(c.g),Mathf.Clamp01(c.b),1);
                }
                if(hdr)reflection.SetPixelData(halfPixels,0,(CubemapFace)face);
                else reflection.SetPixels(pixels,(CubemapFace)face);
            }
            reflection.Apply(true,true);
            var node=new GameObject("Venue • local static reflection");
            node.layer=GeometryLayer;
            node.transform.SetParent(transform,false);
            node.transform.localPosition=Vector3.up;
            var probe=node.AddComponent<ReflectionProbe>();
            probe.mode=ReflectionProbeMode.Custom;
            probe.customBakedTexture=reflection;
            probe.size=new Vector3(radius*2+5f,8f,radius*2+5f);
            probe.blendDistance=1f;
            probe.importance=20;
            probe.intensity=.93f;
            probe.boxProjection=false;
            probe.cullingMask=1<<GeometryLayer;
        }

        void Create(string label, Batch batch, Color color, Color emission, float metallic, float smoothness,Material themed=null)
        {
            if (batch.vertices.Count == 0) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!shader) return;
            var mat = themed?themed:new Material(shader) { name = label, color = color };
            if(!themed) {
            materials.Add(mat);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",smoothness);
            if (emission.maxColorComponent > 0 && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            }
            var mesh = new Mesh { name = label };
            mesh.SetVertices(batch.vertices);
            mesh.SetTriangles(batch.indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var obj = new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            obj.layer = GeometryLayer;
            obj.transform.SetParent(transform,false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }

        void OnDestroy()
        {
            if(reflection)Destroy(reflection);
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            foreach (var mat in materials) if (mat) Destroy(mat);
            meshes.Clear();
            materials.Clear();
        }

        sealed class Batch
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<int> indices = new();
            static Vector3 P(float r,float y,float angle)
            {
                float t = angle*Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(t)*r,y,Mathf.Sin(t)*r);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }
            public void Arc(float inner,float outer,float y,float start,float end)
            {
                int count = Mathf.Max(1,Mathf.CeilToInt((end-start)/4f));
                for(int i=0;i<count;i++)
                {
                    float a = Mathf.Lerp(start,end,(float)i/count), b = Mathf.Lerp(start,end,(float)(i+1)/count);
                    Quad(P(inner,y,a),P(inner,y,b),P(outer,y,b),P(outer,y,a));
                }
            }
            public void Wall(float r,float low,float high,float start,float end)
            {
                int count = Mathf.Max(1,Mathf.CeilToInt((end-start)/4f));
                for(int i=0;i<count;i++)
                {
                    float a = Mathf.Lerp(start,end,(float)i/count), b = Mathf.Lerp(start,end,(float)(i+1)/count);
                    Quad(P(r,low,a),P(r,low,b),P(r,high,b),P(r,high,a));
                }
            }
        }
    }
}
