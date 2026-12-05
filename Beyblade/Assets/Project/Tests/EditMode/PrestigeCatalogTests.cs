using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class PrestigeCatalogTests
    {
        const string OldDigest = "e697ae782ba3d541e508b8315051bbc366d541c1d95e2566e84a2b0af421ecf8";
        const string Models = "Assets/Project/Models/Prestige/";
        const string Materials = "Assets/Project/Art/PrestigeMaterials/";
        static readonly string[] Ids = {
            "blade_ember","blade_aegis","blade_zephyr","blade_nova",
            "ratchet_standard","ratchet_anchor","ratchet_feather","tip_flat","tip_ball","tip_needle",
            "blade_inferno","blade_tempest","blade_obsidian","blade_solaris","blade_frostbite","blade_venom"
        };
        static readonly string[] Names = {
            "Blade_Ember","Blade_Aegis","Blade_Zephyr","Blade_Nova",
            "Ratchet_Core","Ratchet_Anchor","Ratchet_Feather","Tip_Rush","Tip_Orbit","Tip_Glide",
            "Blade_Inferno","Blade_Tempest","Blade_Obsidian","Blade_Solaris","Blade_Frostbite","Blade_Venom"
        };
        static readonly int[] Archetype = {0,3,1,3,1,2};
        static readonly int[] Prices = {0,0,0,320,0,180,160,0,0,0,220,250,260,300,240,230};
        static readonly string[] Physical = {"Mass","Radius","Height","Grip","Attack","Defense","Stamina","Balance","BurstResistance"};
        static readonly string[] Starter = {"blade_ember","blade_aegis","blade_zephyr","ratchet_standard","tip_flat","tip_ball","tip_needle"};
        static ScriptableObject Catalog() {
            var catalog = AssetDatabase.LoadAssetAtPath("Assets/Project/Resources/CombatCatalog.asset", GameApi.Type("CombatCatalog")) as ScriptableObject;
            Assert.That(catalog, Is.Not.Null, "Serialized catalog must be bound, not fallback");
            return catalog;
        }
        static object[] Parts(object catalog) => ((Array)GameApi.Get(catalog,"Parts")).Cast<object>().ToArray();
        static string Fingerprint(object catalog) => (string)GameApi.Call(GameApi.Type("OnlineCompatibility"),"ComputeFingerprint",catalog);
        static void Model(GameObject model, string name) {
            Assert.That(model, Is.Not.Null, name);
            Assert.That(AssetDatabase.GetAssetPath(model), Is.EqualTo(Models+name+".fbx"));
            Assert.That(model.transform.localPosition.sqrMagnitude, Is.LessThan(1e-8f), name+" pivot");
            var filters=model.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters.Length, Is.GreaterThan(0), name);
            foreach(var filter in filters) {
                Assert.That(filter.sharedMesh, Is.Not.Null, name);
                Assert.That(filter.sharedMesh.vertexCount, Is.GreaterThan(0), name);
                Assert.That(filter.sharedMesh.bounds.size.sqrMagnitude, Is.GreaterThan(0f), name);
            }
            var renderers=model.GetComponentsInChildren<MeshRenderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0), name);
            foreach(var renderer in renderers) {
                Assert.That(renderer.sharedMaterials.Length, Is.GreaterThan(0), name);
                foreach(var material in renderer.sharedMaterials) {
                    Assert.That(material, Is.Not.Null, name);
                    Assert.That(material.shader, Is.Not.Null, name);
                    Assert.That(material.shader.name, Does.StartWith("Universal Render Pipeline/"), name);
                    Assert.That(AssetDatabase.GetAssetPath(material), Does.StartWith(Materials), name);
                    Assert.That(material.name, Does.StartWith("Prestige_"), name);
                }
            }
        }

        [Test]
        public void SerializedCatalogKeepsLegacyIndicesAndProtocol4DigestOfLegacySubset()
        {
            var catalog=Catalog();
            var parts=Parts(catalog);
            Assert.That(parts.Select(p=>GameApi.Get<string>(p,"Id")), Is.EqualTo(Ids));
            Assert.That(parts.Count(p=>GameApi.Get(p,"Kind").ToString()=="Blade"), Is.EqualTo(10));
            Assert.That(parts.Count(p=>GameApi.Get(p,"Kind").ToString()=="Ratchet"), Is.EqualTo(3));
            Assert.That(parts.Count(p=>GameApi.Get(p,"Kind").ToString()=="Tip"), Is.EqualTo(3));
            Assert.That(parts.Select(p=>GameApi.Get<int>(p,"Price")), Is.EqualTo(Prices));
            // The current protocol changes with the simulation; the legacy
            // discriminator must retain the historical physical catalog digest.
            var compatibility = GameApi.Type("OnlineCompatibility");
            var protocol4Digest = compatibility.GetMethod("ComputeDigestForProtocol",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(protocol4Digest, Is.Not.Null);
            // Clone only the container. Never edit an actual serialized part or catalog.
            var legacy=Object.Instantiate(catalog);
            try {
                var array=Array.CreateInstance(GameApi.Type("TopPart"),10);
                for(int i=0;i<10;i++)array.SetValue(parts[i],i);
                GameApi.Type("CombatCatalog").GetField("Parts").SetValue(legacy,array);
                var digest = (byte[])protocol4Digest.Invoke(null, new object[] { legacy, 4 });
                string legacyFingerprint = BitConverter.ToString(digest).Replace("-", "").ToLowerInvariant();
                Assert.That(legacyFingerprint, Is.EqualTo(OldDigest), "Protocol 4 legacy physical specs/order and stadium specs");
                var expanded=Fingerprint(catalog);
                Assert.That(expanded, Does.Match("^[0-9a-f]{64}$"));
                Assert.That(expanded, Is.Not.EqualTo(OldDigest));
                TestContext.WriteLine("Prestige fingerprint="+expanded);
            }
            finally { Object.DestroyImmediate(legacy); }
        }

        [Test]
        public void SixNewBladesExactlyMatchTheirLegacyPhysicalArchetype()
        {
            var catalog=Catalog();
            var parts=Parts(catalog);
            for(int i=0;i<6;i++) {
                object a=parts[10+i], b=parts[Archetype[i]];
                Assert.That(GameApi.Get(a,"Kind"), Is.EqualTo(GameApi.Get(b,"Kind")));
                foreach(var field in Physical)
                    Assert.That(GameApi.Get<float>(a,field), Is.EqualTo(GameApi.Get<float>(b,field)), Ids[10+i]+" "+field);
                foreach(string direction in new[]{"Left","Right"}) {
                    for(int r=4;r<=6;r++)for(int t=7;t<=9;t++) {
                        object d=GameApi.Enum("SpinDirection",direction);
                        Assert.That(GameApi.Call(catalog,"Assemble",a,parts[r],parts[t],d),
                            Is.EqualTo(GameApi.Call(catalog,"Assemble",b,parts[r],parts[t],d)), Ids[10+i]+" assembled spec");
                    }
                }
            }
        }

        [Test]
        public void EveryModularPartAndPedestalUsesDistinctImportedPrestigeGeometryAndUrpMaterials()
        {
            var catalog=Catalog();var parts=Parts(catalog);
            Assert.That(parts.Length, Is.EqualTo(16));
            for(int i=0;i<parts.Length;i++) Model(GameApi.Get<GameObject>(parts[i],"Model"),Names[i]);
            Model(GameApi.Get<GameObject>(catalog,"ShowcasePedestal"),"Showcase_Pedestal");
            var files=AssetDatabase.FindAssets("t:Model",new[]{Models.TrimEnd('/')})
                .Select(AssetDatabase.GUIDToAssetPath).Where(p=>p.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase)).Distinct();
            Assert.That(files, Is.EquivalentTo(Names.Append("Showcase_Pedestal").Select(n=>Models+n+".fbx")));
        }

        [Test]
        public void RetainedWindows8StarterSaveLoadsWithoutLosingItsOriginalState()
        {
            const string fixture="Documentation/QA/Evidence/Windows8/IsolatedOfflineData/MigrationFixtures/v3.json";
            Assert.That(File.Exists(fixture),Is.True,"Retained Windows8 schema-3 fixture required");
            string dir=Path.Combine(Path.GetTempPath(),"PrestigeLegacySave-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"profile.json");
            var rules=ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
            try {
                File.Copy(fixture,path);
                var profile=GameApi.New("ProfileService",path,rules);
                Assert.That(GameApi.Get<bool>(profile,"IsReadOnly"),Is.False);
                Assert.That(GameApi.Get<int>(profile,"Balance"),Is.EqualTo(345));
                Assert.That(GameApi.Get<int>(profile,"Experience"),Is.EqualTo(75));
                Assert.That(GameApi.Get<int>(profile,"Wins"),Is.EqualTo(1));
                Assert.That(GameApi.Get<string[]>(profile,"Inventory"),Is.EquivalentTo(Starter));
                Assert.That(GameApi.Get<string[]>(profile,"Equipped"),Is.EqualTo(new[]{"blade_aegis","ratchet_standard","tip_ball"}));
                Assert.That(GameApi.Get(profile,"EquippedDirection").ToString(),Is.EqualTo("Left"));
                Assert.That(File.ReadAllBytes(path),Is.EqualTo(File.ReadAllBytes(fixture)),"Read must not rewrite retained schema-3 save");
                var part=Parts(Catalog())[10];
                Assert.That(GameApi.Call(profile,"Purchase",Ids[10],GameApi.Get<int>(part,"Price")),Is.True);
                profile=GameApi.New("ProfileService",path,rules);
                Assert.That(GameApi.Get<int>(profile,"Balance"),Is.EqualTo(345-Prices[10]));
                Assert.That(GameApi.Get<string[]>(profile,"Inventory"),Is.EquivalentTo(Starter.Append(Ids[10])));
                Assert.That(GameApi.Get<string[]>(profile,"Equipped"),Is.EqualTo(new[]{"blade_aegis","ratchet_standard","tip_ball"}));
            }
            finally { Object.DestroyImmediate(rules); Directory.Delete(dir,true); }
        }

        [Test]
        public void StarterOwnershipAndEquipmentReloadAndAllNewBladesArePurchasable()
        {
            var parts=Parts(Catalog());
            string dir=Path.Combine(Path.GetTempPath(),"PrestigeCatalogTests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"profile.json");
            var rules=ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
            try {
                object Open()=>GameApi.New("ProfileService",path,rules);
                bool Owns(object p,string id)=>(bool)GameApi.Call(p,"Owns",id);
                object p=Open();
                Assert.That(GameApi.Get<string[]>(p,"Inventory"), Is.EquivalentTo(Starter));
                Assert.That(GameApi.Call(p,"Equip","blade_aegis","ratchet_standard","tip_ball",GameApi.Enum("SpinDirection","Left")),Is.True);
                p=Open();
                Assert.That(GameApi.Get<string[]>(p,"Equipped"), Is.EqualTo(new[]{"blade_aegis","ratchet_standard","tip_ball"}));
                Assert.That(GameApi.Get(p,"EquippedDirection").ToString(),Is.EqualTo("Left"));
                foreach(var id in Starter) Assert.That(Owns(p,id),Is.True,id);
                for(int i=10;i<16;i++) {
                    string id=Ids[i];int price=GameApi.Get<int>(parts[i],"Price");
                    Assert.That(price,Is.GreaterThan(0));Assert.That(Owns(p,id),Is.False);
                    Assert.That(GameApi.Get<int>(parts[i],"RequiredLevel"),Is.EqualTo(1));
                    Assert.That(GameApi.Call(p,"Equip",id,"ratchet_standard","tip_ball",GameApi.Enum("SpinDirection","Right")),Is.False);
                }
                // Fund only with actual offline reward transactions, not a save or currency override.
                for(int i=0;i<20;i++) Assert.That(GameApi.Call(p,"RecordMatch","prestige-earned-"+i,true,1f,false,GameApi.Enum("MatchMode","SinglePlayer")),Is.True);
                for(int i=10;i<16;i++) {
                    int price=GameApi.Get<int>(parts[i],"Price"), before=GameApi.Get<int>(p,"Balance");
                    Assert.That(GameApi.Call(p,"Purchase",Ids[i],price),Is.True,Ids[i]);
                    Assert.That(GameApi.Get<int>(p,"Balance"),Is.EqualTo(before-price));
                    Assert.That(GameApi.Call(p,"Purchase",Ids[i],price),Is.False);
                    p=Open();Assert.That(Owns(p,Ids[i]),Is.True);
                    Assert.That(GameApi.Call(p,"Equip",Ids[i],"ratchet_standard","tip_ball",GameApi.Enum("SpinDirection","Right")),Is.True);
                    p=Open();Assert.That(GameApi.Get<string[]>(p,"Equipped")[0],Is.EqualTo(Ids[i]));
                }
                foreach(var id in Starter) Assert.That(Owns(p,id),Is.True,id);
            }
            finally { Object.DestroyImmediate(rules); Directory.Delete(dir,true); }
        }
    }
}
