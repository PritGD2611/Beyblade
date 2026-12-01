using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Imports the new original Blender collection without rebuilding scenes, audio or Fusion assets.</summary>
    public static class PrestigeContentBuilder
    {
        public const string MeshRoot="Assets/Project/Models/Prestige/";
        public const string MaterialRoot="Assets/Project/Art/PrestigeMaterials/";
        const string ResourcesRoot="Assets/Project/Resources/";
        static readonly Dictionary<string,string> Models=new()
        {
            {"blade_ember","Blade_Ember"},{"blade_aegis","Blade_Aegis"},
            {"blade_zephyr","Blade_Zephyr"},{"blade_nova","Blade_Nova"},
            {"ratchet_standard","Ratchet_Core"},{"ratchet_anchor","Ratchet_Anchor"},
            {"ratchet_feather","Ratchet_Feather"},{"tip_flat","Tip_Rush"},
            {"tip_ball","Tip_Orbit"},{"tip_needle","Tip_Glide"},
            {"blade_inferno","Blade_Inferno"},{"blade_tempest","Blade_Tempest"},
            {"blade_obsidian","Blade_Obsidian"},{"blade_solaris","Blade_Solaris"},
            {"blade_frostbite","Blade_Frostbite"},{"blade_venom","Blade_Venom"}
        };
        static readonly Dictionary<string,(Color color,float metallic,float smoothness,float emission)> Palette=new()
        {
            {"Steel",(new Color(.71f,.77f,.83f),.92f,.83f,0)},
            {"DarkSteel",(new Color(.075f,.10f,.16f),.84f,.73f,0)},
            {"Gold",(new Color(1f,.61f,.14f),.87f,.82f,0)},
            {"Titanium",(new Color(.29f,.40f,.52f),.86f,.80f,0)},
            {"Red",(new Color(.80f,.025f,.045f),.60f,.80f,0)},
            {"Blue",(new Color(.025f,.21f,.83f),.65f,.82f,0)},
            {"Cyan",(new Color(.025f,.72f,1f),.30f,.70f,1.5f)},
            {"Violet",(new Color(.55f,.075f,.85f),.62f,.76f,0)},
            {"Teal",(new Color(.025f,.70f,.40f),.60f,.76f,.30f)},
            {"Orange",(new Color(1f,.21f,.025f),.54f,.75f,.50f)},
            {"White",(new Color(.92f,.96f,1f),.32f,.81f,0)}
        };
        public static bool IsCollectionPresent => Models.Values.Append("Showcase_Pedestal")
            .All(name=>File.Exists(MeshRoot+name+".fbx"));

        [MenuItem("Beyblade Combat/Apply Prestige Blender Collection")]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            var catalog=AssetDatabase.LoadAssetAtPath<CombatCatalog>(ResourcesRoot+"CombatCatalog.asset");
            if(!catalog)throw new InvalidOperationException("Existing catalog required; no project creation.");
            Bind(catalog);
            AssetDatabase.SaveAssets();
        }

        public static void Bind(CombatCatalog catalog)
        {
            if(!IsCollectionPresent)throw new InvalidOperationException("Prestige collection incomplete; existing content has not been rebound.");
            Directory.CreateDirectory(MaterialRoot);
            AssetDatabase.Refresh();
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)throw new InvalidOperationException("URP Lit shader unavailable.");
            var materials=new Dictionary<string,Material>(StringComparer.OrdinalIgnoreCase);
            foreach(var kv in Palette)
            {
                string name="Prestige_"+kv.Key,path=MaterialRoot+name+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){mat=new Material(shader){name=name};AssetDatabase.CreateAsset(mat,path);}
                var p=kv.Value;
                mat.shader=shader;
                mat.SetColor("_BaseColor",p.color);mat.SetFloat("_Metallic",p.metallic);mat.SetFloat("_Smoothness",p.smoothness);
                mat.SetColor("_EmissionColor",p.color*p.emission);
                if(p.emission>0){mat.EnableKeyword("_EMISSION");mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;}
                else {mat.DisableKeyword("_EMISSION");mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.EmissiveIsBlack;}
                EditorUtility.SetDirty(mat);materials[name]=mat;
            }
            var imported=new Dictionary<string,GameObject>();
            var radii=new Dictionary<string,float>();
            foreach(var name in Models.Values.Append("Showcase_Pedestal"))
            {
                string path=MeshRoot+name+".fbx";
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var importer=AssetImporter.GetAtPath(path) as ModelImporter;
                if(!model||!importer||model.GetComponentsInChildren<MeshFilter>(true).Length==0)
                    throw new InvalidOperationException("Missing imported geometry: "+path);
                importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;
                // Measure the actual Unity-imported geometry once, rather than guessing
                // the FBX unit conversion or reading vertices in a running match.
                importer.isReadable=true;
                var names=model.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                    .Where(m=>m).Select(m=>m.name).Distinct().ToArray();
                foreach(var source in names)
                {
                    string key=source.Split('.')[0];
                    if(!materials.TryGetValue(key,out var material))
                        throw new InvalidOperationException("Unrecognized material "+source+" in "+path);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),source),material);
                }
                importer.SaveAndReimport();
                model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(model.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                    .Any(m=>!m||!AssetDatabase.GetAssetPath(m).StartsWith(MaterialRoot,StringComparison.Ordinal)))
                    throw new InvalidOperationException("Prestige material remap incomplete: "+path);
                float radius=0,minY=float.PositiveInfinity,maxY=float.NegativeInfinity;
                foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!filter.sharedMesh)continue;
                    var matrix=filter.transform.localToWorldMatrix;
                    foreach(var vertex in filter.sharedMesh.vertices)
                    {
                        var v=matrix.MultiplyPoint3x4(vertex);
                        radius=Mathf.Max(radius,Mathf.Sqrt(v.x*v.x+v.z*v.z));
                        minY=Mathf.Min(minY,v.y);maxY=Mathf.Max(maxY,v.y);
                    }
                }
                float expected=name.StartsWith("Blade_",StringComparison.Ordinal)?.037f:name switch
                {
                    "Ratchet_Core"=>.023369424f, "Ratchet_Anchor"=>.023853721f, "Ratchet_Feather"=>.023095671f,
                    "Tip_Rush"=>.008900001f, "Tip_Orbit"=>.008600001f, "Tip_Glide"=>.008300001f,
                    "Showcase_Pedestal"=>.058000002f, _=>0f
                };
                if(expected<=0||!float.IsFinite(radius)||Mathf.Abs(radius-expected)>.0001f||
                    !float.IsFinite(minY)||!float.IsFinite(maxY)||Mathf.Abs(minY)>.0001f||maxY<=minY)
                    throw new InvalidOperationException($"Imported meter/axis/pivot mismatch: {name}, radius={radius:R}, Y={minY:R}..{maxY:R}, expected radius={expected:R}");
                radii[name]=radius;
                Debug.Log($"Prestige measured {name}: radius={radius:F7} m, height={(maxY-minY):F7} m");
                importer.isReadable=false;
                importer.SaveAndReimport();
                model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                imported[name]=model;
            }
            var defaults=CombatCatalog.CreateStarter();
            var actual=new List<TopPart>();
            try
            {
                foreach(var def in defaults.Parts)
                {
                    var path=ResourcesRoot+def.Id+".asset";
                    var part=AssetDatabase.LoadAssetAtPath<TopPart>(path);
                    if(!part)
                    {
                        part=UnityEngine.Object.Instantiate(def);
                        part.name=def.Id;
                        AssetDatabase.CreateAsset(part,path);
                    }
                    // Preserve existing authored gameplay stats and identities.
                    part.Model=imported[Models[def.Id]];
                    part.AuthoredVisualRadius=radii[Models[def.Id]];
                    EditorUtility.SetDirty(part);actual.Add(part);
                }
                // Keep legacy indices and any unrelated user-authored parts.
                actual.AddRange(catalog.Parts.Where(p=>p&&actual.All(a=>a.Id!=p.Id)));
                catalog.Parts=actual.ToArray();
                catalog.ShowcasePedestal=imported["Showcase_Pedestal"];
                EditorUtility.SetDirty(catalog);
                Debug.Log($"Prestige content bound: {actual.Count(p=>p.Kind==PartKind.Blade)} blades, {actual.Count} modular parts, {imported.Count} actual FBX references.");
            }
            finally
            {
                foreach(var p in defaults.Parts)UnityEngine.Object.DestroyImmediate(p);
                foreach(var s in defaults.Stadiums)UnityEngine.Object.DestroyImmediate(s);
                foreach(var c in defaults.Cosmetics)UnityEngine.Object.DestroyImmediate(c);
                UnityEngine.Object.DestroyImmediate(defaults);
            }
        }
    }
}
