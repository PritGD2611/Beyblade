// Read-only Unity CLI Roslyn evaluator. Run from project root after the lead binds Prestige content:
// unity command script eval --file Documentation/QA/Validate-PrestigeContent.cs --json
// No import/reimport, SaveAssets, scene changes, profile writes or catalog mutations.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using BeybladeCombat;
using Fusion;

const string originalRoot = "Assets/Project/Models/Original/";
const string prestigeRoot = "Assets/Project/Models/Prestige/";
const string materialRoot = "Assets/Project/Art/PrestigeMaterials/";
const string windows8Digest = "e697ae782ba3d541e508b8315051bbc366d541c1d95e2566e84a2b0af421ecf8";
// Captured directly from all 35 retained original FBX files before ninth-pass catalog binding.
// SHA256 of ordinal filename-sorted UTF8 lines "filename lowercase-file-SHA256", LF separated, no trailing LF.
// This is a pre-binding retention baseline, not a separately archived Windows8 FBX byte manifest.
const string originalBaseline = "d2e2638077c09de272a985323a073d076c284d11221dfe82aecae0eb7b1df06a";
var errors = new List<string>();
var paths = new HashSet<string>(StringComparer.Ordinal);
var prestigePaths = new HashSet<string>(StringComparer.Ordinal);
int refs = 0, originalRefs = 0, prestigeRefs = 0;
void Check(bool condition, string message) { if (!condition) errors.Add(message); }
string Hash(byte[] bytes) {
    using var sha = SHA256.Create();
    return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
}
string[] Imported(string root) => AssetDatabase.FindAssets("t:Model",new[]{root.TrimEnd('/')})
    .Select(AssetDatabase.GUIDToAssetPath).Where(p=>p.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase))
    .Distinct().OrderBy(p=>p,StringComparer.Ordinal).ToArray();

var ids = new[]{"blade_ember","blade_aegis","blade_zephyr","blade_nova","ratchet_standard","ratchet_anchor",
    "ratchet_feather","tip_flat","tip_ball","tip_needle","blade_inferno","blade_tempest","blade_obsidian",
    "blade_solaris","blade_frostbite","blade_venom"};
var models = new[]{"Blade_Ember","Blade_Aegis","Blade_Zephyr","Blade_Nova","Ratchet_Core","Ratchet_Anchor",
    "Ratchet_Feather","Tip_Rush","Tip_Orbit","Tip_Glide","Blade_Inferno","Blade_Tempest","Blade_Obsidian",
    "Blade_Solaris","Blade_Frostbite","Blade_Venom"};
var prices = new[]{0,0,0,320,0,180,160,0,0,0,220,250,260,300,240,230};
var archetypes = new[]{0,3,1,3,1,2};
var physical = new[]{"Mass","Radius","Height","Grip","Attack","Defense","Stamina","Balance","BurstResistance"};
// Exact Windows8 non-part bindings, read from serialized catalog and model metadata before Prestige binding.
var legacyFields = new Dictionary<string,string>(StringComparer.Ordinal) {
    {"Launcher","Launcher_Ripcord"},{"ArenaEnvironment","Arena_Environment"},{"ArenaPodium","Arena_Podium"},
    {"ImpactRing","VFX_ImpactRing"},{"SparkBurst","VFX_SparkBurst"},{"ImpactFlash","VFX_ImpactFlash"},
    {"EnergyTrail","VFX_EnergyTrail"},{"ArenaLightTower","Arena_LightTower"},{"ArenaBannerPanel","Arena_BannerPanel"},
    {"ArenaConsole","Arena_Console"},{"ArenaFloorAccents","Arena_FloorAccents"},{"ArenaRimBeacon","Arena_RimBeacon"},
    {"LaunchPulse","VFX_LaunchPulse"},{"VictoryCrown","VFX_VictoryCrown"},{"SpinHalo","VFX_SpinHalo"},
    {"CircuitRail","Arena_CircuitRail"},{"RiftPylon","Arena_RiftPylon"},{"VortexFin","Arena_VortexFin"},
    {"CometWake","VFX_CometWake"},{"PrismIgnition","VFX_PrismIgnition"},{"AuroraCoronation","VFX_AuroraCoronation"}
};
var stadiumModels = new Dictionary<string,string> {
    {"standard","Stadium_Classic"},{"attack","Stadium_Apex"},{"bank","Stadium_Vortex"}
};
var cosmeticModels = new Dictionary<string,string> {
    {"cosmetic_ion","VFX_EnergyTrail"},{"cosmetic_ember","VFX_SpinHalo"},{"cosmetic_launch","VFX_LaunchPulse"},
    {"cosmetic_victory","VFX_VictoryCrown"},{"cosmetic_comet","VFX_CometWake"},
    {"cosmetic_prism","VFX_PrismIgnition"},{"cosmetic_aurora","VFX_AuroraCoronation"}
};
var palette = new HashSet<string>(new[]{"Steel","DarkSteel","Gold","Titanium","Red","Blue","Cyan",
    "Violet","Teal","Orange","White"}.Select(s=>"Prestige_"+s),StringComparer.Ordinal);
var catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>("Assets/Project/Resources/CombatCatalog.asset");
if (!catalog) throw new Exception("Serialized CombatCatalog missing");

void Model(GameObject model, string label, string expected, bool prestige) {
    refs++;
    if (prestige) prestigeRefs++; else originalRefs++;
    if (!model) { errors.Add(label+": missing model"); return; }
    string path = AssetDatabase.GetAssetPath(model);
    Check(path == expected,label+": expected "+expected+", got "+path);
    paths.Add(path);
    if (prestige) Check(prestigePaths.Add(path),label+": duplicate Prestige model");
    Check(model.transform.localPosition.sqrMagnitude < 1e-8f,label+": nonzero root pivot");
    var filters=model.GetComponentsInChildren<MeshFilter>(true);
    var renderers=model.GetComponentsInChildren<MeshRenderer>(true);
    Check(filters.Length>0,label+": missing mesh filters");
    Check(renderers.Length>0,label+": missing renderers");
    foreach(var filter in filters) {
        var mesh=filter.sharedMesh;
        Check(mesh && mesh.vertexCount>0 && mesh.subMeshCount>0 && mesh.bounds.size.sqrMagnitude>0f,label+": empty geometry");
        if(mesh) {
            foreach(float v in new[]{mesh.bounds.size.x,mesh.bounds.size.y,mesh.bounds.size.z})
                Check(!float.IsNaN(v)&&!float.IsInfinity(v)&&v>=0f&&(!prestige||v>0f),label+": nonfinite/empty dimension");
            var renderer=filter.GetComponent<MeshRenderer>();
            Check(renderer && renderer.sharedMaterials.Length>=mesh.subMeshCount,label+": missing submesh material");
        }
    }
    foreach(var renderer in renderers) {
        Check(renderer.sharedMaterials.Length>0,label+": no material slots");
        foreach(var m in renderer.sharedMaterials) {
            Check(m && m.shader && m.shader.name.StartsWith("Universal Render Pipeline/",StringComparison.Ordinal),label+": missing/non-URP material");
            if(prestige && m) {
                Check(palette.Contains(m.name),label+": unexpected Prestige material "+m.name);
                Check(AssetDatabase.GetAssetPath(m)==materialRoot+m.name+".mat",label+": not bound to authored Prestige material");
            }
        }
    }
}

var parts = catalog.Parts ?? Array.Empty<TopPart>();
Check(parts.Length==16,"Expected 16 modular parts");
Check(parts.Where(p=>p).Select(p=>p.Id).SequenceEqual(ids),"Part IDs/order differ from exact legacy-prefix+new-six order");
Check(parts.Count(p=>p&&p.Kind==PartKind.Blade)==10,"Expected ten blades");
Check(parts.Count(p=>p&&p.Kind==PartKind.Ratchet)==3,"Expected three ratchets");
Check(parts.Count(p=>p&&p.Kind==PartKind.Tip)==3,"Expected three tips");
for(int i=0;i<parts.Length;i++) {
    var part=parts[i];
    if(!part || i>=ids.Length) { errors.Add("Null/unexpected part index "+i); continue; }
    Model(part.Model,part.Id,prestigeRoot+models[i]+".fbx",true);
    Check(part.Price==prices[i] && part.RequiredLevel==1,part.Id+": price/level changed");
    Check(part.AuthoredVisualRadius>0f && !float.IsNaN(part.AuthoredVisualRadius) && !float.IsInfinity(part.AuthoredVisualRadius),part.Id+": invalid measured visual radius");
}
if(parts.Length==16 && parts.All(p=>p)) {
    for(int i=0;i<6;i++) {
        var part=parts[10+i];var archetype=parts[archetypes[i]];
        Check(part.Kind==archetype.Kind,part.Id+": wrong archetype kind");
        foreach(var name in physical) {
            var field=typeof(TopPart).GetField(name);
            Check(object.Equals(field.GetValue(part),field.GetValue(archetype)),part.Id+": physical mismatch "+name);
        }
        foreach(var direction in new[]{SpinDirection.Right,SpinDirection.Left})
            for(int r=4;r<=6;r++)for(int t=7;t<=9;t++)
                Check(catalog.Assemble(part,parts[r],parts[t],direction).Equals(catalog.Assemble(archetype,parts[r],parts[t],direction)),
                    part.Id+": assembled physical spec differs");
    }
}
foreach(var field in typeof(CombatCatalog).GetFields(BindingFlags.Public|BindingFlags.Instance).Where(f=>f.FieldType==typeof(GameObject))) {
    if(field.Name=="ShowcasePedestal") Model((GameObject)field.GetValue(catalog),field.Name,prestigeRoot+"Showcase_Pedestal.fbx",true);
    else if(legacyFields.TryGetValue(field.Name,out var expected)) Model((GameObject)field.GetValue(catalog),field.Name,originalRoot+expected+".fbx",false);
    else errors.Add("Unexpected GameObject field "+field.Name);
}
var stadiums=catalog.Stadiums??Array.Empty<StadiumDefinition>();
Check(stadiums.Where(s=>s).Select(s=>s.Id).SequenceEqual(new[]{"standard","attack","bank"}),"Legacy stadium order changed");
foreach(var s in stadiums) {
    if(!s||!stadiumModels.TryGetValue(s.Id,out var expected)) {errors.Add("Missing/unexpected stadium");continue;}
    Model(s.Model,s.Id,originalRoot+expected+".fbx",false);
}
var cosmetics=catalog.Cosmetics??Array.Empty<CosmeticDefinition>();
Check(cosmetics.Where(c=>c).Select(c=>c.Id).SequenceEqual(new[]{"cosmetic_ion","cosmetic_ember","cosmetic_launch",
    "cosmetic_victory","cosmetic_comet","cosmetic_prism","cosmetic_aurora"}),"Legacy cosmetics order changed");
foreach(var c in cosmetics) {
    if(!c||!cosmeticModels.TryGetValue(c.Id,out var expected)) {errors.Add("Missing/unexpected cosmetic");continue;}
    Model(c.Model,c.Id,originalRoot+expected+".fbx",false);
}
var original=Imported(originalRoot);var prestige=Imported(prestigeRoot);
Check(original.Length==35,"Expected 35 imported original FBXs");
Check(prestige.SequenceEqual(models.Append("Showcase_Pedestal").Select(n=>prestigeRoot+n+".fbx").OrderBy(p=>p,StringComparer.Ordinal)),
    "Expected exact 17 imported Prestige FBXs");
Check(prestigePaths.SetEquals(prestige),"Every Prestige FBX must have one catalog binding");
Check(refs==48 && originalRefs==31 && prestigeRefs==17,"Expected 48 model references (31 old non-part + 17 Prestige)");
Check(paths.Count==41,"Expected 41 distinct directly referenced FBXs (24 original + 17 Prestige)");
var diskOriginal=Directory.GetFiles(originalRoot,"*.fbx").OrderBy(p=>Path.GetFileName(p),StringComparer.Ordinal).ToArray();
var originalDigest=Hash(Encoding.UTF8.GetBytes(string.Join("\n",diskOriginal.Select(p=>Path.GetFileName(p)+" "+Hash(File.ReadAllBytes(p))))));
Check(diskOriginal.Length==35 && originalDigest==originalBaseline,"Original FBX byte set changed from pre-binding baseline");
foreach(var name in palette) {
    var m=AssetDatabase.LoadAssetAtPath<Material>(materialRoot+name+".mat");
    Check(m && m.shader && m.shader.name=="Universal Render Pipeline/Lit","Missing authored URP Lit material "+name);
}
var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Resources/OnlineMatchState.prefab");
Check(prefab && prefab.GetComponent<NetworkObject>() && prefab.GetComponent<OnlineMatchState>(),"Missing Fusion network prefab components");
const string scenePath="Assets/Project/Scenes/CombatSimulator.unity";
Check(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath),"Missing startup scene");
Check(EditorBuildSettings.scenes.FirstOrDefault(s=>s.enabled)?.path==scenePath,"Startup scene is not first enabled scene");
string fingerprint="",legacySubsetDigest="";
try {
    fingerprint=OnlineCompatibility.ComputeFingerprint(catalog);
    Check(OnlineCompatibility.ProtocolVersion==4,"Protocol version changed");
    Check(fingerprint.Length==64 && fingerprint!=windows8Digest,"Expanded catalog fingerprint must differ from Windows8");
    if(parts.Length>=10) {
        var legacy=UnityEngine.Object.Instantiate(catalog);
        try {
            legacy.Parts=parts.Take(10).ToArray();
            legacySubsetDigest=OnlineCompatibility.ComputeFingerprint(legacy);
            Check(legacySubsetDigest==windows8Digest,"Legacy ordered physical subset digest differs from Windows8");
        }
        finally {UnityEngine.Object.DestroyImmediate(legacy);}
    }
}
catch(Exception e){errors.Add("Fingerprint validation: "+e.Message);}
return new { originalFbx=original.Length, prestigeFbx=prestige.Length, modelReferences=refs, originalRefs, prestigeRefs,
    distinctReferencedFbx=paths.Count, notDirectlyReferencedOriginal=original.Where(p=>!paths.Contains(p)).ToArray(),
    originalDigest, originalBaseline, protocol=OnlineCompatibility.ProtocolVersion, fingerprint, legacySubsetDigest,
    windows8Digest, errors=errors.ToArray() };
