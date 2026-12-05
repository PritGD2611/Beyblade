using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Shared source of assembled part statistics for every loadout screen.</summary>
    public interface PartStatsProvider
    {
        TopSpec Assemble(TopPart blade, TopPart ratchet, TopPart tip, SpinDirection direction);
    }

    [CreateAssetMenu(menuName = "Beyblade Combat/Catalog")]
    public sealed class CombatCatalog : ScriptableObject, PartStatsProvider
    {
        public TopPart[] Parts;
        public StadiumDefinition[] Stadiums;
        public GameObject Launcher, ArenaEnvironment, ArenaPodium;
        public GameObject ImpactRing, SparkBurst, ImpactFlash, EnergyTrail;
        public GameObject ArenaLightTower, ArenaBannerPanel, ArenaConsole, ArenaFloorAccents, ArenaRimBeacon;
        public GameObject LaunchPulse, VictoryCrown, SpinHalo;
        public GameObject CircuitRail, RiftPylon, VortexFin;
        public GameObject CometWake, PrismIgnition, AuroraCoronation;
        // Optional presentation-only studio asset. Not part of the physics fingerprint.
        public GameObject ShowcasePedestal;
        public CosmeticDefinition[] Cosmetics=Array.Empty<CosmeticDefinition>();

        public TopPart[] PartsOf(PartKind kind) => Array.FindAll(Parts, part => part != null && part.Kind == kind);
        // Preview and runtime selectors share the same authored variant and legacy fallback.
        public GameObject CosmeticModel(CosmeticDefinition cosmetic)
        {
            if(!cosmetic)return null;
            switch(cosmetic.Kind)
            {
                case CosmeticKind.Trail:
                    if(cosmetic.EffectiveVisual==CosmeticVisual.CometWake&&CometWake)return CometWake;
                    if(cosmetic.EffectiveVisual==CosmeticVisual.SpinHalo&&SpinHalo)return SpinHalo;
                    return EnergyTrail?EnergyTrail:SpinHalo;
                case CosmeticKind.Launch:
                    if(cosmetic.EffectiveVisual==CosmeticVisual.PrismIgnition&&PrismIgnition)return PrismIgnition;
                    return LaunchPulse?LaunchPulse:ImpactFlash;
                case CosmeticKind.Victory:
                    if(cosmetic.EffectiveVisual==CosmeticVisual.AuroraCoronation&&AuroraCoronation)return AuroraCoronation;
                    return VictoryCrown?VictoryCrown:ImpactFlash;
                default:return null;
            }
        }
        public TopSpec Assemble(TopPart blade, TopPart ratchet, TopPart tip, SpinDirection direction)
        {
            if (blade == null || ratchet == null || tip == null ||
                blade.Kind != PartKind.Blade || ratchet.Kind != PartKind.Ratchet || tip.Kind != PartKind.Tip)
                throw new ArgumentException("A compatible blade, ratchet and tip are required.");
            float mass = blade.Mass + ratchet.Mass + tip.Mass;
            return new TopSpec {
                Mass = mass, Radius = blade.Radius, CenterOfMass =
                    (blade.Mass * (tip.Height + ratchet.Height + blade.Height * .5f) +
                     ratchet.Mass * (tip.Height + ratchet.Height * .5f) + tip.Mass * tip.Height * .5f) / mass,
                Grip = tip.Grip, Attack = blade.Attack * ratchet.Attack,
                Defense = blade.Defense * ratchet.Defense, Stamina = blade.Stamina * ratchet.Stamina * tip.Stamina,
                Balance = blade.Balance * ratchet.Balance * tip.Balance,
                BurstResistance = ratchet.BurstResistance * tip.BurstResistance, Direction = direction
            };
        }

        public static CombatCatalog Load() => Resources.Load<CombatCatalog>("CombatCatalog") ?? CreateStarter();

        // Starter balancing data also serves as the authoring source for real ScriptableObject assets.
        public static CombatCatalog CreateStarter()
        {
            var c = CreateInstance<CombatCatalog>();
            c.Parts = new[] {
                Part("blade_ember","Ember Talon",PartKind.Blade,0,.022f,.037f,.009f,1,1.35f,.85f,.9f,.9f,1,new Color(.96f,.24f,.15f),"Three sweeping attack edges."),
                Part("blade_aegis","Aegis Ring",PartKind.Blade,0,.026f,.035f,.009f,1,.83f,1.35f,.98f,1.05f,1,new Color(.18f,.55f,.95f),"Dense defensive perimeter."),
                Part("blade_zephyr","Zephyr Halo",PartKind.Blade,0,.020f,.036f,.009f,1,.83f,.92f,1.25f,1.14f,1,new Color(.16f,.82f,.58f),"Balanced mass distribution for endurance."),
                Part("blade_nova","Nova Prism",PartKind.Blade,320,.024f,.036f,.009f,1,1.12f,1.08f,1.02f,1.02f,1,new Color(.85f,.56f,.96f),"Versatile impact profile."),
                Part("ratchet_standard","Core 60",PartKind.Ratchet,0,.013f,.023f,.006f,1,1,1,1,1,1,Color.gray,"Standard locking assembly."),
                Part("ratchet_anchor","Anchor 55",PartKind.Ratchet,180,.018f,.024f,.0055f,1,.95f,1.12f,.95f,1.05f,1.25f,Color.gray,"Low centre of mass; reinforced lock."),
                Part("ratchet_feather","Feather 70",PartKind.Ratchet,160,.010f,.023f,.007f,1,1.05f,.95f,1.15f,.95f,.9f,Color.gray,"Lightweight endurance assembly."),
                Part("tip_flat","Rush Flat",PartKind.Tip,0,.005f,.009f,.009f,1.35f,1,1,.84f,.92f,.95f,Color.white,"High-grip movement and aggressive banking."),
                Part("tip_ball","Orbit Ball",PartKind.Tip,0,.006f,.009f,.009f,.85f,1,1,1.06f,1.08f,1,Color.white,"Controlled movement and recovery."),
                Part("tip_needle","Glide Needle",PartKind.Tip,0,.004f,.008f,.01f,.48f,1,1,1.23f,.95f,1,Color.white,"Low contact loss; limited mobility."),
                // Keep the original ten indices and physical values stable. These additional
                // visual variants use established archetypes rather than selling stronger stats.
                Part("blade_inferno","Inferno Vex",PartKind.Blade,220,.022f,.037f,.009f,1,1.35f,.85f,.9f,.9f,1,new Color(1,.35f,.08f),"Forged fire-red armor. Ember attack archetype; identical combat stats."),
                Part("blade_tempest","Tempest Fang",PartKind.Blade,250,.024f,.036f,.009f,1,1.12f,1.08f,1.02f,1.02f,1,new Color(.12f,.62f,1),"Layered storm-blue fins. Nova balanced archetype; identical combat stats."),
                Part("blade_obsidian","Obsidian Bastion",PartKind.Blade,260,.026f,.035f,.009f,1,.83f,1.35f,.98f,1.05f,1,new Color(.62f,.38f,1),"Dark machined armor. Aegis defense archetype; identical combat stats."),
                Part("blade_solaris","Solaris Crest",PartKind.Blade,300,.024f,.036f,.009f,1,1.12f,1.08f,1.02f,1.02f,1,new Color(1,.78f,.18f),"Radiant gold crest. Nova balanced archetype; identical combat stats."),
                Part("blade_frostbite","Frostbite Alloy",PartKind.Blade,240,.026f,.035f,.009f,1,.83f,1.35f,.98f,1.05f,1,new Color(.36f,.86f,1),"Icy metallic facets. Aegis defense archetype; identical combat stats."),
                Part("blade_venom","Venom Coil",PartKind.Blade,230,.020f,.036f,.009f,1,.83f,.92f,1.25f,1.14f,1,new Color(.21f,.96f,.44f),"Emerald sweeping coils. Zephyr endurance archetype; identical combat stats.")
            };
            c.Stadiums = new[] {
                Stadium("standard","Circuit","Balanced shallow bowl.",.48f,.055f,1,9,.62f,2.1f),
                Stadium("attack","Rift","Steeper banking and low escape threshold.",.43f,.035f,.82f,17,.78f,1.5f),
                Stadium("bank","Vortex","Broad, high bank with energy-absorbing wall.",.56f,.075f,1.2f,23,.42f,2.6f)
            };
            c.Cosmetics = new[]{
                Cosmetic("cosmetic_ion","Ion trace","Cyan energy ribbon.",CosmeticKind.Trail,120,1,new Color(.1f,.85f,1)),
                Cosmetic("cosmetic_ember","Ember trace","Amber energy ribbon.",CosmeticKind.Trail,180,1,new Color(1,.4f,.06f),CosmeticVisual.SpinHalo),
                Cosmetic("cosmetic_launch","Nova ignition","Violet launch flash.",CosmeticKind.Launch,150,1,new Color(.7f,.25f,1)),
                Cosmetic("cosmetic_victory","Champion flare","Gold victory flash.",CosmeticKind.Victory,220,2,new Color(1,.75f,.15f)),
                Cosmetic("cosmetic_comet","Comet wake","Swept mint comet ribbons with satellite glints.",CosmeticKind.Trail,260,2,new Color(.16f,1,.63f),CosmeticVisual.CometWake),
                Cosmetic("cosmetic_prism","Prism ignition","Six rising icy crystalline launch flares.",CosmeticKind.Launch,280,3,new Color(.42f,.85f,1),CosmeticVisual.PrismIgnition),
                Cosmetic("cosmetic_aurora","Aurora coronation","Six luminous aurora curtains crown a victory.",CosmeticKind.Victory,380,4,new Color(.68f,.43f,1),CosmeticVisual.AuroraCoronation)
            };
            return c;
        }
        static CosmeticDefinition Cosmetic(string id,string name,string description,CosmeticKind kind,int price,int level,Color tint,CosmeticVisual visual=CosmeticVisual.Default)
        {
            var c=CreateInstance<CosmeticDefinition>();c.name=id;c.Id=id;c.DisplayName=name;c.Description=description;
            c.Kind=kind;c.Price=price;c.RequiredLevel=level;c.Tint=tint;c.Visual=visual;return c;
        }
        static TopPart Part(string id,string name,PartKind kind,int price,float mass,float radius,float height,float grip,float attack,float defense,float stamina,float balance,float burst,Color accent,string description)
        {
            var p = CreateInstance<TopPart>(); p.name=id; p.Id=id; p.DisplayName=name; p.Kind=kind; p.Price=price;
            p.Mass=mass; p.Radius=radius; p.Height=height; p.Grip=grip; p.Attack=attack; p.Defense=defense;
            p.Stamina=stamina; p.Balance=balance; p.BurstResistance=burst; p.Accent=accent; p.Description=description;
            return p;
        }
        static StadiumDefinition Stadium(string id,string name,string description,float radius,float wall,float friction,float bank,float restitution,float escape)
        {
            var s=CreateInstance<StadiumDefinition>(); s.name=id; s.Id=id; s.DisplayName=name; s.Description=description;
            s.Spec=new StadiumSpec {Radius=radius,WallHeight=wall,Friction=friction,Banking=bank,Restitution=restitution,EscapeSpeed=escape};
            return s;
        }
    }
}
