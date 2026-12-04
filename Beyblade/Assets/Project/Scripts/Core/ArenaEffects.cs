using System.Collections.Generic;
using UnityEngine;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    /// <summary>Bounded pool of original authored effect meshes; never modifies combat state.</summary>
    public sealed class ArenaEffects : MonoBehaviour
    {
        sealed class Effect
        {
            public GameObject Object;
            public Transform Transform;
            public Vector3 BaseScale,Velocity;
            public Quaternion BaseRotation;
            public Renderer[] Renderers;
            public float Age,Duration,Size;
            public Color Tint;
            public float Growth,Gravity;
        }
        readonly List<Effect> _rings=new(),_sparks=new(),_flashes=new(),_launchPulses=new(),_victoryCrowns=new();
        readonly List<Effect> _prismIgnitions=new(),_auroraCoronations=new();
        MaterialPropertyBlock _block;
        Effect _trail,_spinHalo,_cometWake;
        bool _reducedMotion;
        ArenaEnergyVfx _energy;
        BurstTopMotionVfx _topMotion;
        int _localSlot;
        VfxQualityTier _legacyTier=VfxQualityTier.High;
        // Display palettes are presentation-only, independent of loadout stats.
        public static Color SlotTint(int slot)=>slot==1?new Color(1f,.58f,.12f):new Color(.16f,.78f,1f);
        public Color TintForSlot(int slot)=>SlotTint(slot==_localSlot?0:1);
        public void SetLocalSlot(int slot)
        {
            int next=slot==1?1:0;
            if(_localSlot==next)return;
            _localSlot=next;
            Clear();
        }
        public bool EnergyEffectsReady=>_energy!=null&&_energy.Ready;
        public void Initialize(CombatCatalog catalog)
        {
            _block=new MaterialPropertyBlock();
            CreatePool(_rings,catalog.ImpactRing,8);
            CreatePool(_sparks,catalog.SparkBurst,12);
            CreatePool(_flashes,catalog.ImpactFlash,4);
            CreatePool(_launchPulses,catalog.LaunchPulse,2);
            CreatePool(_victoryCrowns,catalog.VictoryCrown,2);
            CreatePool(_prismIgnitions,catalog.PrismIgnition,2);
            CreatePool(_auroraCoronations,catalog.AuroraCoronation,2);
            if(catalog.EnergyTrail)_trail=Create(catalog.EnergyTrail);
            if(catalog.SpinHalo)_spinHalo=Create(catalog.SpinHalo);
            if(catalog.CometWake)_cometWake=Create(catalog.CometWake);
            _energy=new ArenaEnergyVfx(transform);
        }
        Effect Create(GameObject model)
        {
            var obj=Instantiate(model,transform);obj.SetActive(false);
            return new Effect{Object=obj,Transform=obj.transform,BaseScale=obj.transform.localScale,
                BaseRotation=obj.transform.localRotation,Renderers=obj.GetComponentsInChildren<Renderer>(true)};
        }
        void CreatePool(List<Effect> pool,GameObject model,int count)
        {
            if(!model)return;for(int i=0;i<count;i++)pool.Add(Create(model));
        }
        void Emit(List<Effect> pool,Vector3 position,float size,float duration,Color color,Vector3 velocity,
            float growth=1.4f,float gravity=0f,float yaw=0f)
        {
            RefreshLegacyQuality();
            int limit=LegacyBudget(pool);
            if(limit==0)return;
            Effect effect=pool[0];
            for(int i=0;i<limit;i++)
            {
                var candidate=pool[i];
                if(!candidate.Object.activeSelf){effect=candidate;break;}
                if(candidate.Age/candidate.Duration>effect.Age/effect.Duration)effect=candidate;
            }
            effect.Age=0;effect.Duration=duration;effect.Size=size;effect.Velocity=velocity;
            effect.Tint=color;effect.Growth=growth;effect.Gravity=gravity;
            effect.Transform.position=position;
            effect.Transform.rotation=Quaternion.Euler(0,yaw,0)*effect.BaseRotation;
            effect.Transform.localScale=effect.BaseScale*size;
            Tint(effect,color);effect.Object.SetActive(true);
        }
        int LegacyBudget(List<Effect> pool)
        {
            if(pool==_rings)return Mathf.Min(pool.Count,VfxQualitySettings.Budget(3,5,8,8));
            if(pool==_sparks)return Mathf.Min(pool.Count,VfxQualitySettings.Budget(3,6,12,12));
            if(pool==_flashes)return Mathf.Min(pool.Count,VfxQualitySettings.Budget(1,2,4,4));
            return Mathf.Min(pool.Count,VfxQualitySettings.Budget(1,1,2,2));
        }
        void TrimLegacy(List<Effect> pool)
        {
            for(int i=LegacyBudget(pool);i<pool.Count;i++)pool[i].Object.SetActive(false);
        }
        void RefreshLegacyQuality()
        {
            if(_legacyTier==VfxQualitySettings.Tier)return;
            _legacyTier=VfxQualitySettings.Tier;
            TrimLegacy(_rings);TrimLegacy(_sparks);TrimLegacy(_flashes);
            TrimLegacy(_launchPulses);TrimLegacy(_victoryCrowns);
            TrimLegacy(_prismIgnitions);TrimLegacy(_auroraCoronations);
        }
        void Tint(Effect effect,Color color)
        {
            _block.Clear();_block.SetColor("_BaseColor",color);_block.SetColor("_EmissionColor",color*1.5f);
            foreach(var renderer in effect.Renderers)renderer.SetPropertyBlock(_block);
        }
        public void Impact(Vector3 position,float impulse)
            =>Impact(position,impulse,Vector3.forward,false);
        public void Impact(Vector3 position,float impulse,Vector3 direction,bool wall)
            =>Impact(position,impulse,direction,wall,-1);
        public void Impact(Vector3 position,float impulse,Vector3 direction,bool wall,int slot)
        {
            if(!ArenaEnergyVfx.Valid(position)||float.IsNaN(impulse)||float.IsInfinity(impulse)||impulse<.003f)return;
            if(!ArenaEnergyVfx.Valid(direction))direction=Vector3.forward;
            float strength=Mathf.Clamp01(impulse/.14f);
            Color ring=slot==0||slot==1?TintForSlot(slot):wall?SlotTint(0):SlotTint(1);
            Color secondary=wall?ring:slot==0||slot==1?TintForSlot(1-slot):SlotTint(0);
            if(_reducedMotion)
            {
                if(impulse>=.025f)Emit(_rings,position,5+strength*4,.20f,ring*.65f,Vector3.zero,0);
                return;
            }
            // Keep the original authored meshes as compact contact accents; the
            // expanding energy is transparent and fades rather than covering tops.
            Emit(_rings,position,2.5f+strength*6,.18f+strength*.12f,ring,Vector3.zero,.8f);
            direction.y=0;
            if(direction.sqrMagnitude<.00001f)direction=Vector3.forward;
            direction.Normalize();
            float yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            if(impulse>=.012f)
            {
                Color spark=Color.Lerp(ring,Color.white,.28f);
                Vector3 velocity=direction*(.45f+strength*1.6f)+Vector3.up*(.35f+strength*.8f);
                Emit(_sparks,position+Vector3.up*.06f,3+strength*6,.16f+strength*.14f,spark,velocity,.3f,2.8f,yaw);
                if(!wall&&impulse>=.075f&&VfxQualitySettings.Tier!=VfxQualityTier.Low)
                    Emit(_sparks,position+Vector3.up*.06f,3+strength*5,.24f,Color.Lerp(secondary,Color.white,.28f),
                        -direction*(.55f+strength)+Vector3.up*.7f,.25f,2.8f,yaw+180);
            }
            _energy?.Impact(position,strength,direction,ring,secondary,wall);
        }
        public void RenderSpinEffects(int slot,Vector3 position,float radius,float rotation,float rpm,float stability,Color tint,bool live)
            =>_energy?.Spin(slot,position,radius,rotation,rpm,stability,tint,live&&!_reducedMotion);
        /// <summary>Presentation-only motion history sampled from an authoritative top snapshot.</summary>
        public void RenderSpinMotion(int slot,Vector3 position,Vector3 groundPosition,float radius,float rotation,float signedRpm,float stability,Vector2 velocity,bool grounded,Color tint,bool live)
            =>_energy?.SpinMotion(slot,position,groundPosition,radius,rotation,signedRpm,stability,velocity,grounded,tint,live&&!_reducedMotion);
        /// <summary>Allocate the bounded motion pool for the actual arena roster at construction.</summary>
        public void ConfigureTopMotion(int capacity)
        {
            if(!_topMotion)_topMotion=gameObject.AddComponent<BurstTopMotionVfx>();
            _topMotion.Initialize(capacity);
            _energy?.StopSpin(0);_energy?.StopSpin(1);
        }
        /// <summary>All-slot battle motion effects driven by the supplied snapshot, with momentum feedback.</summary>
        public void RenderSpinMotion(int slot,Vector3 position,Vector3 groundPosition,float radius,float rotation,float signedRpm,float stability,Vector2 velocity,bool grounded,Color tint,bool live,float momentum,LineRenderer marker=null)
        {
            if(_topMotion)_topMotion.Observe(slot,position,groundPosition,radius,rotation,signedRpm,stability,velocity,grounded,tint,live&&!_reducedMotion,momentum,marker);
        }
        /// <summary>Discard motion history without interrupting contact or launch transients.</summary>
        public void ClearSpinEffects()
        {
            _energy?.StopSpin(0);_energy?.StopSpin(1);
            if(_topMotion)_topMotion.Clear();
        }
        public void LaunchIgnition(Vector3 position,int slot,float radius)
        {
            if(_reducedMotion||float.IsNaN(radius)||float.IsInfinity(radius))return;
            _energy?.Launch(position,Mathf.Clamp(radius,.12f,.85f),TintForSlot(slot));
        }
        public void VictoryCelebration(Vector3 position,int slot,float radius)
        {
            if(_reducedMotion||float.IsNaN(radius)||float.IsInfinity(radius))return;
            _energy?.Victory(position,Mathf.Clamp(radius,.12f,.85f),TintForSlot(slot));
        }
        public void Flash(Vector3 position,Color tint)
        {
            if(_reducedMotion)
                Emit(_rings,position,8,.28f,tint*.65f,Vector3.zero,0);
            else Emit(_flashes,position,13,.26f,tint,Vector3.up*.18f,.65f);
        }
        public void LaunchPulse(Vector3 position,Color tint)
        {
            if(_launchPulses.Count==0){Flash(position,tint);return;}
            Emit(_launchPulses,position,10,_reducedMotion?.25f:.42f,
                _reducedMotion?tint*.65f:tint,Vector3.zero,_reducedMotion?0:1.2f);
        }
        public void LaunchPulse(Vector3 position,CosmeticDefinition cosmetic)
        {
            if(!cosmetic||cosmetic.Kind!=CosmeticKind.Launch)return;
            if(cosmetic.EffectiveVisual!=CosmeticVisual.PrismIgnition||_prismIgnitions.Count==0)
            {LaunchPulse(position,cosmetic.Tint);return;}
            Emit(_prismIgnitions,position,10,_reducedMotion?.25f:.56f,
                _reducedMotion?cosmetic.Tint*.65f:cosmetic.Tint,
                _reducedMotion?Vector3.zero:Vector3.up*.18f,_reducedMotion?0:.9f);
        }
        public void VictoryCrown(Vector3 position,Color tint)
        {
            if(_victoryCrowns.Count==0){Flash(position,tint);return;}
            Emit(_victoryCrowns,position,10,_reducedMotion?.35f:.90f,
                _reducedMotion?tint*.65f:tint,_reducedMotion?Vector3.zero:Vector3.up*.45f,
                _reducedMotion?0:.35f);
        }
        public void VictoryCrown(Vector3 position,CosmeticDefinition cosmetic)
        {
            if(!cosmetic||cosmetic.Kind!=CosmeticKind.Victory)return;
            if(cosmetic.EffectiveVisual!=CosmeticVisual.AuroraCoronation||_auroraCoronations.Count==0)
            {VictoryCrown(position,cosmetic.Tint);return;}
            Emit(_auroraCoronations,position,10,_reducedMotion?.35f:1.15f,
                _reducedMotion?cosmetic.Tint*.65f:cosmetic.Tint,
                _reducedMotion?Vector3.zero:Vector3.up*.32f,_reducedMotion?0:.45f);
        }
        public void Burst(Vector3 position,Color tint)
        {
            if(!ArenaEnergyVfx.Valid(position))return;
            Flash(position,tint);
            if(_reducedMotion)return;
            Emit(_rings,position,9,.38f,tint,Vector3.zero,1.1f);
            int count=VfxQualitySettings.Budget(1,2,3,3);
            for(int i=0;i<count;i++)
            {
                float angle=i*2*Mathf.PI/count;
                Vector3 direction=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                Emit(_sparks,position+Vector3.up*.12f,8,.36f,Color.Lerp(tint,Color.white,.4f),
                    direction*1.8f+Vector3.up*1.3f,.15f,3.5f,angle*Mathf.Rad2Deg);
            }
            _energy?.Burst(position,tint);
        }
        public void Burst(Vector3 position,int slot)
        {
            _energy?.StopSpin(slot);
            Burst(position,TintForSlot(slot));
        }
        public void SetReducedMotion(bool enabled)
        {
            if(_reducedMotion==enabled)return;
            _reducedMotion=enabled;
            Clear();
        }
        public void RenderTrail(Vector3 position,float rotation,float rpm,CosmeticDefinition cosmetic)
        {
            bool active=!_reducedMotion&&cosmetic&&cosmetic.Kind==CosmeticKind.Trail&&rpm>100&&
                !float.IsInfinity(rpm)&&!float.IsNaN(rotation)&&!float.IsInfinity(rotation)&&ArenaEnergyVfx.Valid(position);
            Effect effect=null;
            if(active)
            {
                effect=cosmetic.EffectiveVisual==CosmeticVisual.CometWake&&_cometWake!=null?_cometWake:
                    cosmetic.EffectiveVisual==CosmeticVisual.SpinHalo&&_spinHalo!=null?_spinHalo:_trail??_spinHalo;
            }
            if(_trail!=null)_trail.Object.SetActive(effect==_trail);
            if(_spinHalo!=null)_spinHalo.Object.SetActive(effect==_spinHalo);
            if(_cometWake!=null)_cometWake.Object.SetActive(effect==_cometWake);
            if(!active||effect==null)return;
            effect.Transform.position=position+Vector3.up*.09f;
            effect.Transform.rotation=Quaternion.Euler(0,rotation,0)*effect.BaseRotation;
            effect.Transform.localScale=effect.BaseScale*10;
            if(effect.Tint!=cosmetic.Tint){effect.Tint=cosmetic.Tint;Tint(effect,effect.Tint);}
        }
        public void Clear()
        {
            _energy?.Clear();
            if(_topMotion)_topMotion.Clear();
            foreach(var e in _rings)e.Object.SetActive(false);
            foreach(var e in _sparks)e.Object.SetActive(false);
            foreach(var e in _flashes)e.Object.SetActive(false);
            foreach(var e in _launchPulses)e.Object.SetActive(false);
            foreach(var e in _victoryCrowns)e.Object.SetActive(false);
            foreach(var e in _prismIgnitions)e.Object.SetActive(false);
            foreach(var e in _auroraCoronations)e.Object.SetActive(false);
            if(_trail!=null)_trail.Object.SetActive(false);
            if(_spinHalo!=null)_spinHalo.Object.SetActive(false);
            if(_cometWake!=null)_cometWake.Object.SetActive(false);
        }
        void Update()
        {
            RefreshLegacyQuality();
            float dt=Time.unscaledDeltaTime;
            _energy?.Advance(dt);
            Advance(_rings,dt);Advance(_sparks,dt);Advance(_flashes,dt);
            Advance(_launchPulses,dt);Advance(_victoryCrowns,dt);
            Advance(_prismIgnitions,dt);Advance(_auroraCoronations,dt);
        }
        void LateUpdate()
        {
            if(_topMotion)_topMotion.Tick(Time.unscaledDeltaTime);
        }
        void Advance(List<Effect> pool,float dt)
        {
            foreach(var e in pool)
            {
                if(!e.Object.activeSelf)continue;
                e.Age+=dt;
                if(e.Age>=e.Duration){e.Object.SetActive(false);continue;}
                if(_reducedMotion)continue;
                float progress=e.Age/e.Duration;
                e.Transform.localScale=e.BaseScale*e.Size*(1+progress*e.Growth)*(1-progress*progress*.65f);
                e.Velocity-=Vector3.up*(e.Gravity*dt);
                e.Transform.position+=e.Velocity*dt;
                // Imported meshes use opaque materials, so dim emission and shrink instead of relying on alpha.
                Tint(e,e.Tint*Mathf.Lerp(1f,.2f,progress*progress));
            }
        }
        void OnDisable()=>Clear();
        void OnDestroy()
        {
            _energy?.Dispose();
            foreach(var e in _rings)if(e.Object)Destroy(e.Object);
            foreach(var e in _sparks)if(e.Object)Destroy(e.Object);
            foreach(var e in _flashes)if(e.Object)Destroy(e.Object);
            foreach(var e in _launchPulses)if(e.Object)Destroy(e.Object);
            foreach(var e in _victoryCrowns)if(e.Object)Destroy(e.Object);
            foreach(var e in _prismIgnitions)if(e.Object)Destroy(e.Object);
            foreach(var e in _auroraCoronations)if(e.Object)Destroy(e.Object);
            if(_trail!=null&&_trail.Object)Destroy(_trail.Object);
            if(_spinHalo!=null&&_spinHalo.Object)Destroy(_spinHalo.Object);
            if(_cometWake!=null&&_cometWake.Object)Destroy(_cometWake.Object);
        }
    }
}
