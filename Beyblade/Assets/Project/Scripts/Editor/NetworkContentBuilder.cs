#if UNITY_EDITOR
using System;
using Fusion;
using UnityEditor;
using UnityEngine;

namespace BeybladeCombat
{
    public static class NetworkContentBuilder
    {
        public const string PrefabPath = "Assets/Project/Resources/OnlineMatchState.prefab";

        [MenuItem("Beyblade/Build Network Content")]
        public static void BuildMenu() => Build();

        /// <summary>Generate a Fusion spawnable resource prefab without changing project settings.</summary>
        public static NetworkObject Build()
        {
            const string folder = "Assets/Project/Resources";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Project", "Resources");

            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing)
            {
                var component = existing.GetComponent<NetworkObject>();
                if (!component || !existing.GetComponent<OnlineMatchState>())
                    throw new InvalidOperationException($"Existing prefab at {PrefabPath} is incompatible.");
                // Re-bake in place when the network behaviour's woven layout changes.
                // Keep the prefab GUID and Fusion spawnable identity stable.
                var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                try
                {
                    new NetworkObjectBaker().Bake(contents);
                    if (!PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath))
                        throw new InvalidOperationException("Failed to rebake online match prefab.");
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
                AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
                return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<NetworkObject>();
            }

            var root = new GameObject("OnlineMatchState");
            try
            {
                root.AddComponent<NetworkObject>();
                root.AddComponent<OnlineMatchState>();
                // Pre-bake the behaviour list; Fusion's postprocessor labels and re-bakes the saved prefab.
                new NetworkObjectBaker().Bake(root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (!prefab) throw new InvalidOperationException("Failed to save online match prefab.");
                AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
                return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<NetworkObject>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
