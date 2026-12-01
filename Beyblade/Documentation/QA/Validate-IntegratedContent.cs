// Read-only Unity CLI Roslyn script; execute from the existing project.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using BeybladeCombat;
using Fusion;

var errors = new List<string>();
var modelPaths = new HashSet<string>(StringComparer.Ordinal);
const string root = "Assets/Project/Models/Original/";
var catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>("Assets/Project/Resources/CombatCatalog.asset");
if (!catalog) throw new Exception("Serialized CombatCatalog missing");
int references = 0;
void Check(bool condition, string message) { if (!condition) errors.Add(message); }
void Model(GameObject model, string label) {
    references++;
    if (!model) { errors.Add(label + ": missing model"); return; }
    string path = AssetDatabase.GetAssetPath(model);
    Check(path.StartsWith(root, StringComparison.Ordinal) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase), label + ": not an original FBX");
    modelPaths.Add(path);
    Check(model.transform.localPosition.sqrMagnitude < 1e-8f, label + ": nonzero root pivot");
    var meshes = model.GetComponentsInChildren<MeshFilter>(true);
    Check(meshes.Length > 0, label + ": no mesh filters");
    foreach (var filter in meshes) {
        var mesh = filter.sharedMesh;
        Check(mesh && mesh.vertexCount > 0 && mesh.bounds.size.sqrMagnitude > 0f, label + ": empty mesh/bounds");
        if (mesh) foreach (float value in new[]{mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z})
            Check(!float.IsNaN(value) && !float.IsInfinity(value), label + ": nonfinite bounds");
    }
    var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
    Check(renderers.Length > 0, label + ": missing renderers");
    foreach (var renderer in renderers) {
        Check(renderer.sharedMaterials.Length > 0, label + ": no materials");
        foreach (var mat in renderer.sharedMaterials)
            Check(mat && mat.shader && mat.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal), label + ": missing or non-URP material");
    }
}
foreach (var field in typeof(CombatCatalog).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.FieldType == typeof(GameObject)))
    Model((GameObject)field.GetValue(catalog), field.Name);
foreach (var part in catalog.Parts) { if (!part) errors.Add("Null part"); else Model(part.Model, part.Id); }
foreach (var stadium in catalog.Stadiums) { if (!stadium) errors.Add("Null stadium"); else Model(stadium.Model, stadium.Id); }
foreach (var cosmetic in catalog.Cosmetics) { if (!cosmetic) errors.Add("Null cosmetic"); else Model(cosmetic.Model, cosmetic.Id); }
var original = AssetDatabase.FindAssets("t:Model", new[]{root.TrimEnd('/')}).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
Check(original.Length == 35, "Expected 35 imported original FBXs");
Check(references == 41, "Expected 41 catalog model entries");
var notDirectlyReferenced = original.Where(p => !modelPaths.Contains(p)).ToArray();
var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Resources/OnlineMatchState.prefab");
Check(prefab && prefab.GetComponent<NetworkObject>() && prefab.GetComponent<OnlineMatchState>(), "Missing Fusion network prefab components");
const string scenePath = "Assets/Project/Scenes/CombatSimulator.unity";
Check(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath), "Missing startup scene");
Check(EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled)?.path == scenePath, "CombatSimulator is not first enabled build scene");
string fingerprint = OnlineCompatibility.ComputeFingerprint(catalog);
Check(OnlineCompatibility.ProtocolVersion == 4 && fingerprint == "e697ae782ba3d541e508b8315051bbc366d541c1d95e2566e84a2b0af421ecf8", "Protocol/catalog fingerprint changed");
return new { originalFbx = original.Length, modelReferences = references, distinctReferencedFbx = modelPaths.Count, notDirectlyReferenced, protocol = OnlineCompatibility.ProtocolVersion, fingerprint, errors = errors.ToArray() };
