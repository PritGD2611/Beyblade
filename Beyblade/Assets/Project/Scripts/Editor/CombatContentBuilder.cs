using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeybladeCombat
{
    public static class CombatContentBuilder
    {
        const string ResourcePath="Assets/Project/Resources";
        const string ModelPath="Assets/Project/Models/Original";
        const string ScenePath="Assets/Project/Scenes/CombatSimulator.unity";

        [MenuItem("Beyblade Combat/Generate or Update Game Content")]
        public static void Build()
        {
            Directory.CreateDirectory(ResourcePath);
            AssetDatabase.Refresh();
            var defaults=CombatCatalog.CreateStarter();
            var catalog=AssetDatabase.LoadAssetAtPath<CombatCatalog>(ResourcePath+"/CombatCatalog.asset");
            if(!catalog){catalog=ScriptableObject.CreateInstance<CombatCatalog>();AssetDatabase.CreateAsset(catalog,ResourcePath+"/CombatCatalog.asset");}
            catalog.Parts=defaults.Parts.Select(p=>SavePart(p)).ToArray();
            catalog.Stadiums=defaults.Stadiums.Select(s=>SaveStadium(s)).ToArray();
            catalog.Launcher=LoadModel("Launcher_Ripcord");
            catalog.ArenaEnvironment=LoadModel("Arena_Environment");
            catalog.ArenaPodium=LoadModel("Arena_Podium");
            catalog.ImpactRing=LoadModel("VFX_ImpactRing");
            catalog.SparkBurst=LoadModel("VFX_SparkBurst");
            catalog.ImpactFlash=LoadModel("VFX_ImpactFlash");
            catalog.EnergyTrail=LoadModel("VFX_EnergyTrail");
            catalog.ArenaLightTower=LoadModel("Arena_LightTower")??catalog.ArenaLightTower;
            catalog.ArenaBannerPanel=LoadModel("Arena_BannerPanel")??catalog.ArenaBannerPanel;
            catalog.ArenaConsole=LoadModel("Arena_Console")??catalog.ArenaConsole;
            catalog.ArenaFloorAccents=LoadModel("Arena_FloorAccents")??catalog.ArenaFloorAccents;
            catalog.ArenaRimBeacon=LoadModel("Arena_RimBeacon")??catalog.ArenaRimBeacon;
            catalog.LaunchPulse=LoadModel("VFX_LaunchPulse")??catalog.LaunchPulse;
            catalog.VictoryCrown=LoadModel("VFX_VictoryCrown")??catalog.VictoryCrown;
            catalog.SpinHalo=LoadModel("VFX_SpinHalo")??catalog.SpinHalo;
            catalog.CircuitRail=LoadModel("Arena_CircuitRail")??catalog.CircuitRail;
            catalog.RiftPylon=LoadModel("Arena_RiftPylon")??catalog.RiftPylon;
            catalog.VortexFin=LoadModel("Arena_VortexFin")??catalog.VortexFin;
            catalog.CometWake=LoadModel("VFX_CometWake")??catalog.CometWake;
            catalog.PrismIgnition=LoadModel("VFX_PrismIgnition")??catalog.PrismIgnition;
            catalog.AuroraCoronation=LoadModel("VFX_AuroraCoronation")??catalog.AuroraCoronation;
            catalog.Cosmetics=defaults.Cosmetics.Select(c=>SaveCosmetic(c,catalog)).ToArray();
            // Repeated content generation must not silently revert the prestige models.
            if(PrestigeContentBuilder.IsCollectionPresent)PrestigeContentBuilder.Bind(catalog);
            EditorUtility.SetDirty(catalog);
            if(!AssetDatabase.LoadAssetAtPath<RewardRules>(ResourcePath+"/RewardRules.asset"))
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RewardRules>(),ResourcePath+"/RewardRules.asset");
            NetworkContentBuilder.Build();
            AudioContentBuilder.Build();
            var oldScene=SceneManager.GetActiveScene();
            if(!File.Exists(ScenePath))
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                new GameObject("Combat Simulator",typeof(CombatGame));
                EditorSceneManager.SaveScene(scene,ScenePath);
                EditorSceneManager.CloseScene(scene,true);
                if(oldScene.IsValid()&&oldScene.isLoaded)SceneManager.SetActiveScene(oldScene);
            }
            var existing=EditorBuildSettings.scenes.Where(x=>x.path!=ScenePath).ToArray();
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}.Concat(existing).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Beyblade Combat content and startup scene generated.");
        }

        static TopPart SavePart(TopPart source)
        {
            var path=ResourcePath+"/"+source.Id+".asset";
            var p=AssetDatabase.LoadAssetAtPath<TopPart>(path);
            if(!p){p=source;AssetDatabase.CreateAsset(p,path);}
            string model=source.Id switch {
                "blade_ember"=>"Blade_Striker", "blade_aegis"=>"Blade_Guardian", "blade_zephyr"=>"Blade_Endurance",
                "blade_nova"=>"Blade_Cyclone", "ratchet_standard"=>"Ratchet_Balance", "ratchet_anchor"=>"Ratchet_Bastion",
                "ratchet_feather"=>"Ratchet_Assault", "tip_flat"=>"Tip_Rush", "tip_ball"=>"Tip_Anchor","tip_needle"=>"Tip_Drift",_=>null };
            var asset=LoadModel(model);if(asset){p.Model=asset;EditorUtility.SetDirty(p);}
            return p;
        }
        static StadiumDefinition SaveStadium(StadiumDefinition source)
        {
            var path=ResourcePath+"/"+source.Id+".asset";
            var s=AssetDatabase.LoadAssetAtPath<StadiumDefinition>(path);
            if(!s){s=source;AssetDatabase.CreateAsset(s,path);}
            string model=source.Id=="standard"?"Stadium_Classic":source.Id=="attack"?"Stadium_Apex":"Stadium_Vortex";
            var asset=LoadModel(model);if(asset){s.Model=asset;EditorUtility.SetDirty(s);}
            return s;
        }
        static CosmeticDefinition SaveCosmetic(CosmeticDefinition source,CombatCatalog catalog)
        {
            var path=ResourcePath+"/"+source.Id+".asset";
            var c=AssetDatabase.LoadAssetAtPath<CosmeticDefinition>(path);
            if(!c){c=source;AssetDatabase.CreateAsset(c,path);}
            // Assign only the new visual selector; preserve existing authored prices, names and tints.
            c.Visual=source.Visual;
            var model=catalog.CosmeticModel(c);
            if(model)c.Model=model;
            EditorUtility.SetDirty(c);return c;
        }
        static GameObject LoadModel(string name)
        {
            if(string.IsNullOrEmpty(name))return null;
            string path=ModelPath+"/"+name+".fbx";
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            if(!model||!importer)return model;
            bool changed=false;
            var map=importer.GetExternalObjectMap();
            foreach(var material in model.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct())
            {
                var target=AssetDatabase.LoadAssetAtPath<Material>("Assets/Project/Art/OriginalMaterials/"+material.name+".mat");
                if(!target||target==material)continue;
                var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),material.name);
                if(map.TryGetValue(id,out var current)&&current==target)continue;
                importer.AddRemap(id,target);changed=true;
            }
            if(changed){importer.SaveAndReimport();model=AssetDatabase.LoadAssetAtPath<GameObject>(path);}
            return model;
        }
    }
}
