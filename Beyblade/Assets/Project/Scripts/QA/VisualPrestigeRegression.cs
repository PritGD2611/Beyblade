using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using BeybladeCombat.Vfx;
using Unity.Profiling;

namespace BeybladeCombat
{
    // The visual suite shares the existing isolated driver and real UI/input helpers.
    // Run separately at each requested resolution; it never changes display or quality.
    public sealed partial class OfflineRegression
    {
        static readonly string[] PrestigeBladeIds = {
            "blade_ember", "blade_aegis", "blade_zephyr", "blade_nova",
            "blade_inferno", "blade_tempest", "blade_obsidian", "blade_solaris",
            "blade_frostbite", "blade_venom"
        };
        readonly List<string> visualScreenshots = new List<string>();

        IEnumerator VisualPrestigeScenario()
        {
            phase = "visual home at 100%";
            // A windowed 1920x1080 request may be clamped by the OS; do not
            // accidentally accept a different supported resolution or a stale
            // startup size. Wait for the requested dimensions, then fail clearly.
            var args = Environment.GetCommandLineArgs();
            int widthIndex = Array.FindIndex(args, a => a.Equals("-screen-width", StringComparison.OrdinalIgnoreCase));
            int heightIndex = Array.FindIndex(args, a => a.Equals("-screen-height", StringComparison.OrdinalIgnoreCase));
            CheckQuiet(widthIndex >= 0 && widthIndex + 1 < args.Length &&
                heightIndex >= 0 && heightIndex + 1 < args.Length,
                "visual QA requires explicit -screen-width and -screen-height");
            int expectedWidth = 0, expectedHeight = 0;
            Check(int.TryParse(args[widthIndex + 1], out expectedWidth) &&
                int.TryParse(args[heightIndex + 1], out expectedHeight) &&
                ((expectedWidth == 1920 && expectedHeight == 1080) ||
                 (expectedWidth == 1000 && expectedHeight == 600)),
                "visual QA requests a supported exact resolution");
            float resolutionDeadline = Time.realtimeSinceStartup + 5f;
            while ((Screen.width != expectedWidth || Screen.height != expectedHeight) &&
                Time.realtimeSinceStartup < resolutionDeadline) yield return null;
            Check(Screen.width == expectedWidth && Screen.height == expectedHeight,
                $"actual visual resolution {Screen.width}x{Screen.height}, requested {expectedWidth}x{expectedHeight}");
            displayWidth = Screen.width;
            displayHeight = Screen.height;
            displayMode = Screen.fullScreenMode;
            Check(Mathf.Approximately(profile.Settings.HudScale, 1f) && !profile.Settings.HighContrast,
                "fresh visual profile starts at standard accessibility settings");
            Check(ScreenName == "Menu", "actual home initialized");
            CheckVisibleAction("Play");
            foreach (string caption in new[] { "Configure", "Shop", "Settings", "Simulation lab" })
                Check(HasButton(caption), "home retains actual action " + caption);
            CheckAssemblyPreview(Field<TopPart[]>(game, "_selected"));
            yield return CapturePrestige("01-home-100");

            phase = "visual career and tournaments at requested resolution";
            yield return Click("Career");
            Check(HasButton("Tournaments"), "actual career menu reached");
            yield return CapturePrestige("20-career-100");
            yield return Click("Tournaments");
            yield return CapturePrestige("21-tournaments-100");
            yield return VisualCareerCircuit();
            yield return Click("Career");
            yield return Click("Main menu");

            phase = "visual actual customization and shop";
            var blades = catalog.PartsOf(PartKind.Blade);
            Check(blades.Length == PrestigeBladeIds.Length &&
                new HashSet<string>(blades.Select(p => p.Id)).SetEquals(PrestigeBladeIds),
                "published catalog contains the ten expected blade IDs");
            var geometry = new HashSet<string>();
            foreach (var blade in blades)
            {
                Check(blade.Model != null, "imported blade model " + blade.Id);
                Check(geometry.Add(PrestigeGeometry(blade.Model)), "distinct mesh geometry " + blade.Id);
            }

            var purchased = blades.Single(p => p.Id == "blade_inferno");
            var ratchet = catalog.PartsOf(PartKind.Ratchet).Single(p => p.Id == "ratchet_anchor");
            Check(!profile.Owns(purchased.Id) && !profile.Owns(ratchet.Id) &&
                purchased.Price + ratchet.Price <= profile.Balance &&
                purchased.RequiredLevel <= profile.Level && ratchet.RequiredLevel <= profile.Level,
                "new blade and alternative ratchet available from legitimate starting balance");
            yield return PointerClickVisible("Play");
            Check(ScreenName == "Configuration", "home play card opens actual setup");
            CheckAssemblyPreview(Field<TopPart[]>(game, "_selected"));
            yield return CapturePrestige("02-customize-original-100");
            yield return Click("Main menu");
            yield return Click("Shop");
            foreach (var blade in blades.Where(p => !profile.Owns(p.Id)))
                Check(HasButton("Inspect: " + blade.DisplayName), "locked blade offered through actual shop " + blade.Id);
            CheckVisibleAction("Main menu");
            CheckVisibleAction(FirstPrestigeShopInspect());
            yield return CapturePrestige("03-shop-100");
            yield return ValidatePrestigeShopPointers();
            yield return Click("Shop");
            foreach (var part in new[] { purchased, ratchet })
            {
                int before = profile.Balance;
                int ledgerBefore = profile.Transactions.Length;
                var selectedBefore = Field<TopPart[]>(game, "_selected").ToArray();
                var equippedBefore = profile.Equipped.ToArray();
                var directionBefore = Field<SpinDirection>(game, "_direction");
                var persistedBefore = ProfileFileSnapshot();
                yield return Click("Inspect: " + part.DisplayName);
                var candidateAssembly = selectedBefore.ToArray();
                candidateAssembly[(int)part.Kind] = part;
                CheckAssemblyPreview(candidateAssembly);
                Check(Field<TopPart[]>(game, "_selected").SequenceEqual(selectedBefore) &&
                    profile.Equipped.SequenceEqual(equippedBefore) &&
                    Field<SpinDirection>(game, "_direction") == directionBefore &&
                    !profile.Owns(part.Id) && profile.Balance == before &&
                    profile.Transactions.Length == ledgerBefore && ProfileFileSnapshot() == persistedBefore,
                    "shop candidate assembly is a preview only: " + part.Id);
                yield return CapturePrestige("04-shop-inspect-" + part.Id);
                yield return Click("Confirm purchase");
                Check(profile.Owns(part.Id) && profile.Balance == before - part.Price &&
                    profile.Transactions.Last().Reason == part.Id &&
                    profile.Transactions.Last().Amount == -part.Price,
                    "actual shop purchases and reconciles ledger for " + part.Id);
            }
            yield return Click("Inventory");
            yield return Click("Configure");
            for (int i = 0; i < blades.Length && Field<TopPart[]>(game, "_selected")[0] != purchased; i++)
                yield return Click("Next blade");
            for (int i = 0; i < catalog.Parts.Length && Field<TopPart[]>(game, "_selected")[1] != ratchet; i++)
                yield return Click("Next ratchet");
            var originalTip = Field<TopPart[]>(game, "_selected")[2];
            yield return Click("Next tip");
            yield return Click("Toggle spin direction");
            var selected = Field<TopPart[]>(game, "_selected").ToArray();
            var spin = Field<SpinDirection>(game, "_direction");
            Check(selected[0] == purchased && selected[1] == ratchet && selected[2] != originalTip &&
                selected.All(p => profile.Owns(p.Id)), "three actual customizable owned part slots");
            CheckAssemblyPreview(selected);
            yield return CheckPreviewRotation(PreviewRoot(), "prestige assembled customization");
            yield return CapturePrestige("05-customize-purchased-100");
            yield return Click("Save configuration");
            var disk = new ProfileService(ProfilePath);
            Check(disk.Equipped.SequenceEqual(selected.Select(p => p.Id)) && disk.EquippedDirection == spin &&
                disk.Owns(purchased.Id) && disk.Owns(ratchet.Id) && disk.Balance == profile.Balance,
                "purchase and all customization slots survive profile reload");
            yield return Click("Main menu");

            phase = "visual ten assembled models through lab UI";
            var profileBeforeLab = ProfileFileSnapshot();
            var archivesBeforeLab = ArchivedIds();
            yield return Click("Simulation lab");
            var visited = new HashSet<string>();
            for (int i = 0; i < blades.Length; i++)
            {
                var parts = Field<TopPart[]>(game, "_labA");
                Check(visited.Add(parts[0].Id), "lab UI selected unique blade " + parts[0].Id);
                CheckAssemblyPreview(parts);
                yield return CapturePrestige("blade-" + parts[0].Id);
                yield return Click("Cycle lab blade");
            }
            Check(visited.SetEquals(PrestigeBladeIds), "all ten actual imported blade assemblies captured");
            Check(profileBeforeLab == ProfileFileSnapshot() && archivesBeforeLab.SequenceEqual(ArchivedIds()),
                "all-access lab previews do not change ownership, rewards or replays");
            yield return Click("Main menu");

            phase = "visual accessibility at 125%";
            yield return Click("Settings");
            var settingsArena=Field<ArenaPresentation>(game,"_arena");
            string cameraProfileBefore=ProfileFileSnapshot();
            Check(settingsArena.DynamicCamera,"default session camera is Dynamic");
            yield return Click("Toggle camera mode");
            Check(!settingsArena.DynamicCamera&&cameraProfileBefore==ProfileFileSnapshot(),"actual Settings action selects Classic without saving profile");
            yield return CapturePrestige("50-classic-camera-settings");
            yield return Click("Toggle camera mode");
            Check(settingsArena.DynamicCamera&&cameraProfileBefore==ProfileFileSnapshot(),"actual Settings action restores Dynamic without saving profile");
            yield return CapturePrestige("06-settings-100");
            yield return VisualQualityTestbed();
            yield return Click("Accessibility");
            string impactProfileBefore=ProfileFileSnapshot();
            var impactHud=Field<ImpactHudFeedback>(game,"_impactFeedback");
            yield return Click("Toggle impact feedback");
            Check(!impactHud.Enabled&&impactProfileBefore==ProfileFileSnapshot(),"impact feedback session setting disables without saving profile");
            yield return Click("Toggle impact feedback");
            Check(impactHud.Enabled&&impactProfileBefore==ProfileFileSnapshot(),"impact feedback setting restores without saving profile");
            for (int i = 0; i < 7 && HasButton("HUD scale +"); i++) yield return Click("HUD scale +");
            yield return Click("Toggle high contrast");
            Check(Mathf.Approximately(profile.Settings.HudScale, 1.25f) &&
                Mathf.Approximately(Field<float>(hud, "hudScale"), 1.25f) &&
                profile.Settings.HighContrast && Field<bool>(hud, "highContrast"), "125% high contrast actually applied");
            yield return CapturePrestige("07-accessibility-125-hc");
            yield return Click("Main menu");
            CheckVisibleAction("Play");
            CheckAssemblyPreview(Field<TopPart[]>(game, "_selected"));
            yield return CapturePrestige("08-home-125-hc");
            yield return Click("Configure");
            CheckAssemblyPreview(Field<TopPart[]>(game, "_selected"));
            CheckVisibleAction("Start battle");
            CheckVisibleAction("Select stadium");
            yield return CapturePrestige("09-customize-125-hc");
            yield return Click("Main menu");
            yield return Click("Shop");
            CheckVisibleAction("Main menu");
            CheckVisibleAction(FirstPrestigeShopInspect());
            yield return CapturePrestige("10-shop-125-hc");
            yield return ValidatePrestigeShopPointers();

            phase = "visual real launch, collision, results and replay";
            int coins = profile.Balance, xp = profile.Experience, history = profile.History.Length, ledger = profile.Transactions.Length;
            yield return Click("Practice");
            yield return PointerClickVisible("Start battle");
            if (ScreenName == "Intro") yield return PointerClickVisible("Prepare launch");
            Check(ScreenName == "Launch", "actual launch screen reached");
            yield return CapturePrestige("11-launch-125-hc");
            yield return Launch();
            var live = Field<BattleMatch>(game, "_match");
            Check(live != null && ScreenName == "Battle", "live practice match created by timed input");
            CheckMatchArena(Field<StadiumDefinition>(game, "_stadium"));
            var liveArena = Field<ArenaPresentation>(game, "_arena");
            CheckPrestigeArenaParts(liveArena, "_partsA", Field<TopPart[]>(game, "_selected"));
            CheckPrestigeArenaParts(liveArena, "_partsB", Field<TopPart[]>(game, "_opponent"));
            yield return CapturePrestige("12-live-launch-125-hc");
            bool impactCaptured = false;
            float end = Time.realtimeSinceStartup + BattleDeadlineSeconds;
            while (!live.Finished)
            {
                CheckQuiet(Time.realtimeSinceStartup < end, "visual practice exceeded watchdog");
                if (!impactCaptured && TryPrestigeContact(live, out var contact))
                {
                    float age = live.Simulation.Elapsed - contact.Time;
                    Check(contact.Impulse > 0f && age < .4f,
                        "actual recent authoritative impact captured during live battle");
                    Debug.Log(Prefix + " IMPACT t=" + contact.Time + " impulse=" + contact.Impulse +
                        " slots=" + contact.A + "/" + contact.B + " captureAge=" + age);
                    impactCaptured = true;
                    if(contact.Impulse>=.025f)
                        Check(impactHud.Active&&(impactHud.Label=="IMPACT"||impactHud.Label=="CRITICAL"),"actual measured contact produces the optional live impact label");
                    yield return CapturePrestige("13-live-impact-125-hc");
                    // A controlled cosmetic preview in a real running match. No injected
                    // solver contacts, time changes, rewards, or simulated match results.
                    yield return VisualSurgePreview(liveArena,live);
                    yield return VisualCameraComparison(liveArena,live);
                }
                yield return null;
            }
            yield return AwaitResult(MatchMode.Practice);
            Check(impactCaptured && live.Report.CollisionCount > 0, "live match recorded a real collision");
            var finish=Field<FinishPresentationVfx>(liveArena,"_finishVfx");
            Check(finish.LastWinner==live.Winner&&finish.LastReason==live.Reason,"terminal effects use actual authoritative Practice winner and finish reason");
            bool wideResult=Screen.width>=1300;
            Check(hud.ResultShowcaseSplit==wideResult&&liveArena.ResultViewportActive==wideResult&&Mathf.Approximately(Camera.main.rect.width,wideResult?.43f:1f),"actual result uses wide arena viewport or readable compact fallback");
            Check(!impactHud.Active,"terminal result clears live impact feedback");
            yield return CapturePrestige("14-results-125-hc");
            yield return VerifyResultsPaging("14a-results-graph-paged-125-hc");
            yield return PointerClickVisible("Inspect arena");
            Check(Field<bool>(hud, "inspectingArena") &&
                Field<ArenaPresentation>(game, "_arena").ResultInspectionActive, "actual arena inspection active");
            Check(!liveArena.ResultViewportActive&&Mathf.Approximately(Camera.main.rect.width,1f),"arena inspection restores full-width camera");
            yield return CapturePrestige("15-arena-inspection-125-hc");
            yield return PointerClickVisible("Return to results view");
            Check(liveArena.ResultViewportActive==wideResult&&hud.ResultShowcaseSplit==wideResult,"return to results restores appropriate terminal layout");
            string id = Field<string>(game, "_matchId");
            Check(archive.TryLoad(id, out var recording) &&
                recording.Replay.TryGetMeasuredReport(out var measured) && JsonUtility.ToJson(measured) == JsonUtility.ToJson(live.Report),
                "actual practice result persisted as authoritative recording");
            yield return Click("Replay");
            Check(!liveArena.ResultViewportActive&&Mathf.Approximately(Camera.main.rect.width,1f),"replay restores full-width camera");
            yield return Click("Replay pause");
            yield return Click("Replay next 5s");
            yield return Click("Replay inspection");
            Check(Field<bool>(game, "_replayPaused") && Field<bool>(game, "_replayInspect"), "real paused replay inspection");
            var replay = Field<MatchReplay>(game, "_playback");
            var sample = replay.SampleAt(Field<float>(game, "_replayTime"));
            var arena = Field<ArenaPresentation>(game, "_arena");
            Check(Field<TopState>(arena, "_lastA").Equals(sample.A) && Field<TopState>(arena, "_lastB").Equals(sample.B),
                "actual replay view renders recorded authoritative states");
            yield return CapturePrestige("16-replay-inspection-125-hc");
            yield return Click("Return to results");
            Check(profile.Balance == coins && profile.Experience == xp && profile.History.Length == history &&
                profile.Transactions.Length == ledger, "practice and replay did not invent progression or rewards");
            yield return Click("Main menu");

            phase = "visual legal burst laboratory";
            yield return SetQaHudScale(1f);
            yield return Click("Settings");
            yield return Click("Accessibility");
            yield return Click("Toggle high contrast");
            Check(!profile.Settings.HighContrast && !Field<bool>(hud, "highContrast"),
                "standard contrast restored for colorful live effects");
            yield return Click("Main menu");
            yield return VisualBurstLab();
            phase = "visual reduced motion preview";
            yield return Click("Settings");
            yield return Click("Accessibility");
            if (!profile.Settings.ReducedMotion) yield return Click("Toggle reduced motion");
            Check(profile.Settings.ReducedMotion && Field<ArenaPresentation>(game,"_arena").ReducedMotion &&
                Field<bool>(Field<ModelPreview>(game,"_preview"),"_reducedMotion"), "reduced motion applied to actual arena and imported preview");
            Check(hud.PresentationReducedMotion&&!impactHud.Active,"reduced motion applies to UI and suppresses impact feedback");
            yield return CapturePrestige("30-reduced-motion-settings");
            yield return Click("Main menu");
            var fixedPreview = PreviewRoot();
            var fixedPose = fixedPreview.localRotation;
            yield return new WaitForSecondsRealtime(.25f);
            Check(Quaternion.Angle(fixedPose, fixedPreview.localRotation) < .01f, "reduced motion holds actual preview pose");
            yield return CapturePrestige("31-reduced-motion-home");
            phase = "visual capture file verification";
            yield return VerifyScreenshotFiles(visualScreenshots);
            float pngDeadline = Time.realtimeSinceStartup + 10f;
            while (visualScreenshots.Any(path => !CompletePrestigePng(path)) &&
                Time.realtimeSinceStartup < pngDeadline) yield return null;
            foreach (string path in visualScreenshots) CheckPrestigePng(path);
            Check(visualScreenshots.Count == 66, "all baseline, Career, controlled Surge, camera and testbed visual checkpoints captured");
            CheckNormalSettings();
        }

        IEnumerator VisualQualityTestbed()
        {
            phase="visual quality tiers and isolated developer testbed";
            var before=ProfileFileSnapshot();var ids=ArchivedIds();
            var match=Field<BattleMatch>(game,"_match");
            var arena=Field<ArenaPresentation>(game,"_arena");
            float clock=match==null?0:match.Simulation.Elapsed,scale=Time.timeScale;
            var normalRect=Camera.main.rect;
            Check(VfxQualitySettings.Tier==VfxQualityTier.High&&VfxQualitySettings.PostFxEnabled,"default High VFX and post preference");
            yield return Click("VFX quality");
            foreach(var tier in new[]{VfxQualityTier.Low,VfxQualityTier.Medium,VfxQualityTier.Ultra,VfxQualityTier.High})
            {
                yield return Click("VFX "+tier);
                Check(VfxQualitySettings.Tier==tier&&before==ProfileFileSnapshot(),"actual VFX menu selects session tier "+tier);
            }
            yield return Click("Toggle VFX post FX");
            Check(!VfxQualitySettings.PostFxEnabled,"actual VFX post preference off");
            yield return Click("Toggle VFX post FX");
            Check(VfxQualitySettings.PostFxEnabled,"actual VFX post preference on");
            yield return CapturePrestige("60-vfx-quality-settings");
            yield return Click("VFX testbed");
            Check(ScreenName=="VfxTestbed"&&arena.TestbedViewportActive&&Mathf.Approximately(Camera.main.rect.width,.62f),"explicit developer testbed opens dedicated arena viewport");
            var impacts=Field<ImpactVfxController>(arena,"_impactVfx");
            var finish=Field<FinishPresentationVfx>(arena,"_finishVfx");
            var surge=Field<SpecialMoveCinematic>(arena,"_powerSurge");
            int capacity=impacts.Capacity;
            // Capture fixed synthetic preview poses, not match outcomes. Sample
            // actual rendered frames with available runtime profiler counters.
            for(int i=0;i<4;i++)
            {
                var tier=VfxQualitySettings.Tier;
                yield return VisualQualitySample(tier);
                yield return CapturePrestige("61-vfx-testbed-tier-"+tier.ToString().ToLowerInvariant());
                yield return Click("Toggle quality tier");
                Check(impacts.Capacity==capacity,"tier switch reuses the impact pool");
            }
            Check(VfxQualitySettings.Tier==VfxQualityTier.High,"testbed cycles all four tiers");
            foreach(string action in new[]{"Light impact","Medium impact","Heavy impact","Wall hit"})
            {
                yield return Click(action);
                Check(impacts.ActiveCount>0&&impacts.ActiveCount<=impacts.ActiveBudget&&!surge.Active,"controlled "+action+" uses bounded impact pool without automatic surge");
                yield return CapturePrestige("62-testbed-"+action.ToLowerInvariant().Replace(' ','-'));
            }
            yield return Click("Sparks");
            Check(Field<float>(game,"_vfxTestbedScrapeRemaining")>0,"controlled scraping preview runs");
            yield return new WaitForSecondsRealtime(.22f);
            yield return CapturePrestige("63-testbed-sparks");
            foreach(string variant in new[]{"Astral Wings","Fire Phoenix","Storm Dragon"})
            {
                yield return Click("Special Move: "+variant);
                Check(surge.Active&&surge.VariantName==variant,"actual testbed action reveals "+variant);
                surge.Advance(Mathf.Max(0,2.65f-surge.Elapsed));
                yield return CapturePrestige("64-testbed-"+variant.ToLowerInvariant().Replace(' ','-'));
                arena.CancelPowerSurge();
            }
            foreach(var action in new[]{"Burst","KO","Victory"})
            {
                yield return Click(action);
                var reason=action=="Burst"?FinishReason.Burst:action=="KO"?FinishReason.RingOut:FinishReason.SpinOut;
                Check(finish.Active&&finish.LastWinner==0&&finish.LastReason==reason,"controlled "+action+" preview uses finish effect pool");
                yield return CapturePrestige("65-testbed-"+action.ToLowerInvariant());
            }
            yield return Click("Toggle post FX");
            Check(!VfxQualitySettings.PostFxEnabled,"testbed post toggle");
            yield return Click("Toggle camera mode");
            Check(!arena.DynamicCamera,"testbed camera toggle");
            yield return Click("Toggle quality tier");
            Check(VfxQualitySettings.Tier==VfxQualityTier.Ultra,"testbed tier changed before exit");
            yield return Click("Return to VFX quality");
            Check(ScreenName=="Settings"&&!arena.TestbedViewportActive&&Camera.main.rect==normalRect&&arena.DynamicCamera&&VfxQualitySettings.Tier==VfxQualityTier.High&&VfxQualitySettings.PostFxEnabled,"testbed exit restores original camera and session preferences");
            Check(ReferenceEquals(match,Field<BattleMatch>(game,"_match"))&&(match==null||match.Simulation.Elapsed==clock)&&Time.timeScale==scale&&before==ProfileFileSnapshot()&&ids.SequenceEqual(ArchivedIds()),"isolated visual previews never run a match, modify profile or write a replay");
            yield return Click("Settings");
        }

        static ProfilerRecorder OptionalRecorder(ProfilerCategory category,string name)
        {
            try{return ProfilerRecorder.StartNew(category,name,1);}catch{return default;}
        }
        IEnumerator VisualQualitySample(VfxQualityTier tier)
        {
            yield return new WaitForSecondsRealtime(.3f);
            var meter=new FramePerformanceMeter();
            var gc=OptionalRecorder(ProfilerCategory.Memory,"GC Allocated In Frame");
            var draws=OptionalRecorder(ProfilerCategory.Render,"Draw Calls Count");
            var passes=OptionalRecorder(ProfilerCategory.Render,"SetPass Calls Count");
            long gcSum=0,gcPeak=0,drawSum=0,passSum=0;int gcN=0,drawN=0,passN=0;
            try
            {
                float end=Time.realtimeSinceStartup+1f;
                do
                {
                    yield return null;
                    meter.Record(Time.unscaledDeltaTime);
                    if(gc.Valid&&gc.Count>0){long v=gc.LastValue;gcSum+=v;gcPeak=Math.Max(gcPeak,v);gcN++;}
                    if(draws.Valid&&draws.Count>0){drawSum+=draws.LastValue;drawN++;}
                    if(passes.Valid&&passes.Count>0){passSum+=passes.LastValue;passN++;}
                }while(Time.realtimeSinceStartup<end);
                Check(meter.Count>0&&meter.MeanMs>0,"actual frame sample collected for "+tier);
                Debug.Log(Prefix+$" VFX_PERF tier={tier} resolution={Screen.width}x{Screen.height} frames={meter.Count} meanMs={meter.MeanMs:F3} p95Ms={meter.Percentile(.95f):F3} gcMeanBytes={(gcN>0?(gcSum/(double)gcN).ToString("F1"):"unavailable")} gcPeakBytes={(gcN>0?gcPeak.ToString():"unavailable")} drawsMean={(drawN>0?(drawSum/(double)drawN).ToString("F1"):"unavailable")} setPassMean={(passN>0?(passSum/(double)passN).ToString("F1"):"unavailable")}");
            }
            finally{gc.Dispose();draws.Dispose();passes.Dispose();}
        }

        IEnumerator VisualCameraComparison(ArenaPresentation arena,BattleMatch match)
        {
            var camera=Camera.main;float scale=Time.timeScale,simBefore=match.Simulation.Elapsed;
            arena.SetDynamicCamera(false);
            try
            {
                yield return new WaitForSecondsRealtime(.3f);
                Check(!match.Finished&&!arena.DynamicCamera,"Classic camera preview during real running Practice match");
                yield return CapturePrestige("51-classic-camera-live");
                arena.SetDynamicCamera(true);
                yield return new WaitForSecondsRealtime(.3f);
                var a=Field<Transform>(arena,"_a");var b=Field<Transform>(arena,"_b");
                var va=camera.WorldToViewportPoint(a.position);var vb=camera.WorldToViewportPoint(b.position);
                Check(va.z>0&&vb.z>0&&va.x>=0&&va.x<=1&&vb.x>=0&&vb.x<=1&&va.y>=0&&va.y<=1&&vb.y>=0&&vb.y<=1,
                    "Dynamic camera includes both actual top roots in viewport");
                Check(Time.timeScale==scale&&match.Simulation.Elapsed>simBefore&&!match.Finished,"camera change does not stop or change real match clock");
                yield return CapturePrestige("52-dynamic-camera-live");
            }
            finally{arena.SetDynamicCamera(true);}
        }

        IEnumerator VisualSurgePreview(ArenaPresentation arena,BattleMatch match)
        {
            var surge=Field<SpecialMoveCinematic>(arena,"_powerSurge");
            var camera=Camera.main;int mask=camera.cullingMask;var target=camera.targetTexture;
            float scale=Time.timeScale,simBefore=match.Simulation.Elapsed;
            arena.CancelPowerSurge();
            try
            {
                Check(arena.TryPowerSurge(0,1,false),"controlled live cosmetic Phoenix preview starts");
                Check(surge.Active&&surge.VariantName=="Fire Phoenix","standalone original Phoenix active");
                surge.Advance(.18f);yield return CapturePrestige("40-surge-spotlight-controlled");
                surge.Advance(Mathf.Max(0,1.48f-surge.Elapsed));yield return CapturePrestige("41-surge-pillar-controlled");
                surge.Advance(Mathf.Max(0,2.72f-surge.Elapsed));yield return CapturePrestige("42-surge-phoenix-controlled");
                var view=surge.View;arena.CancelPowerSurge();
                Check(!surge.Active,"controlled surge cancels without changing live match");
                Check(arena.TryPowerSurge(1,2,false)&&surge.VariantName=="Storm Dragon","standalone original Dragon active");
                Check(ReferenceEquals(view,surge.View),"standalone surge render target reused");
                surge.Advance(2.65f);yield return CapturePrestige("43-surge-dragon-controlled");
                Check(surge.Active&&camera.cullingMask==mask&&camera.targetTexture==target&&Time.timeScale==scale,
                    "surge preview retains live camera and simulation time scale");
                Check(match.Simulation.Elapsed>=simBefore&&!match.Finished,"real simulation continues during controlled cinematic preview");
            }
            finally{arena.CancelPowerSurge();}
            Check(!surge.Active,"controlled surge returns to live view");
        }

        IEnumerator VerifyResultsPaging(string capture)
        {
            var scroll = Field<UnityEngine.UI.ScrollRect>(hud, "scroll");
            var graph = Field<RectTransform>(hud, "resultsGraph");
            Check(graph && graph.gameObject.activeInHierarchy, "recorded RPM graph present");
            var before = ProfileFileSnapshot();
            var selected = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
            Canvas.ForceUpdateCanvases();
            float initial = scroll.verticalNormalizedPosition;
            float range = scroll.content.rect.height - scroll.viewport.rect.height;
            if (range > .1f)
            {
                yield return KeyPress(UnityEngine.InputSystem.Key.PageDown);
                Check(scroll.verticalNormalizedPosition < initial, "PageDown scrolls real results viewport");
                for (int i = 0; i < 12 && scroll.verticalNormalizedPosition > .001f; i++)
                    yield return KeyPress(UnityEngine.InputSystem.Key.PageDown);
                Check(scroll.verticalNormalizedPosition <= .001f, "keyboard reaches end of result content");
            }
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, graph);
            Check(bounds.min.y >= scroll.viewport.rect.yMin - 2f && bounds.min.y < scroll.viewport.rect.yMax,
                "bottom of recorded RPM graph is reachable within viewport");
            Check(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == selected && before == ProfileFileSnapshot(),
                "paging preserves focus and committed profile");
            yield return CapturePrestige(capture);
            if (range > .1f)
            {
                for (int i = 0; i < 12 && scroll.verticalNormalizedPosition < .999f; i++)
                    yield return KeyPress(UnityEngine.InputSystem.Key.PageUp);
                Check(scroll.verticalNormalizedPosition >= .999f, "PageUp restores beginning of results");
            }
        }

        IEnumerator VisualCareerCircuit()
        {
            phase = "visual Career champion and committed debrief";
            var cup = profile.TournamentDefinitions.Single(c => c.Id == "rookie_cup");
            yield return Click("Enter cup: " + cup.Name);
            Check(ScreenName == "Configuration" && Field<RectTransform>(hud,"careerRival"), "actual career setup briefing mounted");
            yield return CapturePrestige("22-career-setup-100");
            yield return Click("Main menu");
            yield return Click("Career");
            yield return Click("Tournaments");
            Check(profile.ActiveTournament.Status == TournamentStatus.Active, "real active bracket retained");
            yield return CapturePrestige("23-active-bracket-100");
            yield return Click("Next tournament round");
            string runId = profile.ActiveTournament.RunId;
            for (int i = 0; i < cup.Rounds.Length; i++)
            {
                var round = profile.ActiveTournament.CurrentRound;
                int coins = profile.Balance, xp = profile.Experience;
                yield return PlanRound(round, 0, cup.Id, i);
                yield return ApplyChampionshipPlan();
                yield return Click("Tournament battle");
                Check(ScreenName == "Intro" && Field<RectTransform>(hud,"careerRival"), "rival briefing mounted on real intro");
                CheckCareerReveal();
                CheckAssemblyPreview(Field<TopPart[]>(game,"_opponent"));
                if (i == 0) yield return CapturePrestige("24-rival-equipment-100");
                yield return Launch(true, championshipPlan.Upright);
                Check(!Field<RectTransform>(hud,"careerRival"), "briefing removed during live battle");
                if (i == 0) yield return CapturePrestige("25-career-battle-100");
                yield return AwaitResult(MatchMode.Career, round.Difficulty);
                var match = Field<BattleMatch>(game,"_match");
                Check(match.Winner == 0, "actual Rookie championship round won");
                Check(Field<bool>(game,"_careerResultCommitted") && profile.Balance > coins && profile.Experience > xp,
                    "Career round commits actual progression");
                Check(Field<RectTransform>(hud,"careerResults"), "Career debrief mounted");
                CheckCareerTitle(i + 1 == cup.Rounds.Length ? cup.Name : null);
                var disk = new ProfileService(ProfilePath);
                Check(disk.Balance == profile.Balance && disk.Experience == profile.Experience && disk.ActiveTournament.RunId == runId,
                    "Career debrief reflects durable profile");
                if (i == 0)
                {
                    yield return CapturePrestige("26-career-debrief-100");
                    yield return VerifyResultsPaging("27-career-debrief-graph-100");
                    string snapshot = ProfileFileSnapshot();
                    yield return Click("Replay");
                    Check(!Field<RectTransform>(hud,"careerResults"), "debrief removed during replay");
                    yield return Click("Return to results");
                    Check(Field<RectTransform>(hud,"careerResults") && snapshot == ProfileFileSnapshot(), "debrief restored without duplicate reward");
                }
                if (i + 1 < cup.Rounds.Length) yield return Click("Next tournament round");
            }
            Check(profile.ActiveTournament.Status == TournamentStatus.Champion && profile.CompletedTournaments == 1 &&
                profile.Transactions.Count(t => t.Type == "Tournament reward" && t.Reason == runId && t.Amount == cup.RewardCoins) == 1,
                "real championship grants exactly one cup reward");
            yield return CapturePrestige("28-champion-debrief-100");
            CheckCareerAudio("Circuit award");
            var championSnapshot = ProfileFileSnapshot();
            yield return Click("Replay");
            Check(!Field<RectTransform>(hud,"careerResults"), "champion banner removed in replay");
            yield return Click("Return to results");
            CheckCareerTitle(cup.Name);
            Check(championSnapshot == ProfileFileSnapshot(), "champion replay return never grants another prize");
            yield return Click("Tournaments");
            yield return CapturePrestige("29-champion-bracket-100");
        }

        void CheckCareerReveal()
        {
            var card = Field<RectTransform>(hud,"careerRival");
            var rival = Field<TopPart[]>(game,"_opponent");
            Check(card && card.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.name == "Rival hero name" && t.text == rival[0].DisplayName.ToUpperInvariant()),
                "rival reveal displays actual selected opponent");
            CheckCareerAudio("Circuit ready");
            CheckVisibleAction("Prepare launch");
        }

        void CheckCareerTitle(string expectedCup)
        {
            var card = Field<RectTransform>(hud,"careerResults");
            Check(card, "career result presentation exists");
            var title = card.GetComponentsInChildren<UnityEngine.UI.Text>().SingleOrDefault(t => t.name == "Championship title");
            Check(expectedCup == null ? title == null : title != null && title.text == "CHAMPION  /  " + expectedCup.ToUpperInvariant(),
                "championship celebration matches committed tournament outcome: " + (expectedCup ?? "no title"));
        }

        void CheckCareerAudio(string expected)
        {
            var voice = Field<AudioSource>(Field<BattleAudio>(game,"_audio"),"_uiVoice");
            Check(voice && voice.clip && voice.clip.name == expected && voice.clip.samples > 0,
                "runtime Career voice selected synthesized cue " + expected);
            var samples = new float[Mathf.Min(4096, voice.clip.samples)];
            Check(voice.clip.GetData(samples, 0) && samples.Any(s => Mathf.Abs(s) > .0001f), "Career cue contains non-silent generated samples");
        }

        // Search only legitimate published parts and controls in a detached
        // deterministic match. Never set any live physics state or call an effect
        // directly: apply the selected inputs through the actual lab controls.
        IEnumerator VisualBurstLab()
        {
            LabPreset plan = null;
            int tested = 0;
            var aParts = new[] { "blade_ember", "ratchet_anchor", "tip_flat" }
                .Select(id => catalog.Parts.Single(p => p.Id == id)).ToArray();
            var bParts = new[] { "blade_ember", "ratchet_feather", "tip_flat" }
                .Select(id => catalog.Parts.Single(p => p.Id == id)).ToArray();
            foreach (var stadium in catalog.Stadiums)
            foreach (int spawn in new[] { 1, 0, 2 })
            foreach (float rpmB in new[] { 1250f, 650f })
            foreach (float qualityB in new[] { 1f, .5f })
            foreach (float tiltB in new[] { 25f, 8f })
            foreach (var spinB in new[] { SpinDirection.Right, SpinDirection.Left })
            {
                if (plan != null) break;
                tested++;
                var a = catalog.Assemble(aParts[0], aParts[1], aParts[2], SpinDirection.Right);
                var b = catalog.Assemble(bParts[0], bParts[1], bParts[2], spinB);
                var la = new LaunchSignature { Rpm = 1250f, Quality = 1f, Angle = 25f, Aim = 0f, Direction = SpinDirection.Right };
                var lb = new LaunchSignature { Rpm = rpmB, Quality = qualityB, Angle = tiltB, Aim = 0f, Direction = spinB };
                float separation = spawn == 1 ? (a.Radius + b.Radius) * .65f : stadium.Spec.Radius * .55f;
                float offset = spawn == 2 ? stadium.Spec.Radius * .22f : 0f;
                var forecast = new BattleMatch(a, b, stadium.Spec, la, lb,
                    new Vector2(-separation, offset), new Vector2(separation, offset));
                while (!forecast.Finished) forecast.Step(1f / 60f);
                if (forecast.Simulation.A.Burst || forecast.Simulation.B.Burst)
                {
                    plan = new LabPreset
                    {
                        BladeA = aParts[0].Id, RatchetA = aParts[1].Id, TipA = aParts[2].Id,
                        BladeB = bParts[0].Id, RatchetB = bParts[1].Id, TipB = bParts[2].Id,
                        StadiumId = stadium.Id, Spawn = spawn,
                        RpmA = la.Rpm, RpmB = lb.Rpm, TiltA = la.Angle, TiltB = lb.Angle,
                        AimA = la.Aim, AimB = lb.Aim, QualityA = la.Quality, QualityB = lb.Quality,
                        DirectionA = la.Direction, DirectionB = lb.Direction
                    };
                    Debug.Log(Prefix + " BURST PLAN detached trials=" + tested + " inputs=" + JsonUtility.ToJson(plan) +
                        " predictedFinish=" + forecast.Reason + " t=" + forecast.Simulation.Elapsed);
                }
                yield return null;
            }
            Check(plan != null, "detached search found a legitimate burst recipe after " + tested + " trials");
            var before = ProfileFileSnapshot();
            var replays = ArchivedIds();
            yield return Click("Simulation lab");
            // A first-tick double burst is a valid terminal outcome, distinct
            // from a live nonterminal contact. Use an independent legal lab
            // run for the live contact, then play the original burst recipe.
            LabPreset contactPlan = null;
            int contactTrials = 0;
            foreach (var stadium in catalog.Stadiums)
            foreach (float tilt in new[] { 8f, 0f, 16f, 25f })
            foreach (float rpm in new[] { 1000f, 1250f, 650f })
            foreach (float quality in new[] { .85f, .5f, 1f })
            foreach (var spin in new[] { SpinDirection.Right, SpinDirection.Left })
            {
                if (contactPlan != null) break;
                contactTrials++;
                var a = catalog.Assemble(aParts[0], aParts[1], aParts[2], SpinDirection.Right);
                var b = catalog.Assemble(bParts[0], bParts[1], bParts[2], spin);
                var la = new LaunchSignature { Rpm = rpm, Quality = quality, Angle = tilt, Direction = SpinDirection.Right };
                var lb = new LaunchSignature { Rpm = rpm, Quality = quality, Angle = tilt, Direction = spin };
                float separation = stadium.Spec.Radius * .55f;
                var forecast = new BattleMatch(a, b, stadium.Spec, la, lb,
                    new Vector2(-separation, 0), new Vector2(separation, 0));
                while (!forecast.Finished && forecast.Simulation.Elapsed < 12f)
                {
                    forecast.Step(1f / 60f);
                    if (!forecast.Finished && TryPrestigeContact(forecast, out var contact))
                    {
                        contactPlan = new LabPreset
                        {
                            BladeA = aParts[0].Id, RatchetA = aParts[1].Id, TipA = aParts[2].Id,
                            BladeB = bParts[0].Id, RatchetB = bParts[1].Id, TipB = bParts[2].Id,
                            StadiumId = stadium.Id, Spawn = 0, RpmA = rpm, RpmB = rpm,
                            TiltA = tilt, TiltB = tilt, QualityA = quality, QualityB = quality,
                            DirectionA = SpinDirection.Right, DirectionB = spin
                        };
                        Debug.Log(Prefix + " LIVE CONTACT PLAN trials=" + contactTrials + " t=" + contact.Time +
                            " impulse=" + contact.Impulse + " inputs=" + JsonUtility.ToJson(contactPlan));
                        break;
                    }
                }
                yield return null;
            }
            Check(contactPlan != null, "detached search found a legitimate nonterminal lab contact recipe");
            yield return ApplyPrestigeLabPlan(contactPlan);
            yield return PointerClickVisible("Run lab");
            var contactLab = Field<BattleMatch>(game, "_labMatch");
            Check(contactLab != null && ScreenName == "LabRunning", "actual live contact laboratory started");
            float contactDeadline = Time.realtimeSinceStartup + BattleDeadlineSeconds;
            while (!contactLab.Finished && !TryPrestigeContact(contactLab, out _) &&
                Time.realtimeSinceStartup < contactDeadline) yield return null;
            bool actualContact = TryPrestigeContact(contactLab, out var labContact);
            Check(!contactLab.Finished && actualContact,
                "actual rendered lab has a recent meaningful nonterminal collision");
            Debug.Log(Prefix + " LAB IMPACT t=" + labContact.Time + " impulse=" + labContact.Impulse +
                " captureAge=" + (contactLab.Simulation.Elapsed - labContact.Time));
            yield return CapturePrestige("18-live-lab-impact-100");
            yield return Click("Lab setup");
            yield return ApplyPrestigeLabPlan(plan);
            yield return CapturePrestige("17-burst-lab-setup-100");
            yield return PointerClickVisible("Run lab");
            var lab = Field<BattleMatch>(game, "_labMatch");
            Check(lab != null && ScreenName == "LabRunning", "actual live laboratory started");
            float deadline = Time.realtimeSinceStartup + BattleDeadlineSeconds;
            while (!lab.Finished)
            {
                CheckQuiet(Time.realtimeSinceStartup < deadline, "visual lab burst exceeded watchdog");
                yield return null;
            }
            Check(lab.Simulation.A.Burst || lab.Simulation.B.Burst,
                "actual rendered laboratory produced an authoritative burst");
            Check(lab.Replay.CollisionCount > 0, "burst has real contact evidence");
            float terminalElapsed = lab.Simulation.Elapsed;
            var burstArena = Field<ArenaPresentation>(game, "_arena");
            string burstAgeField = lab.Simulation.A.Burst ? "_burstAgeA" : "_burstAgeB";
            float visualDeadline = Time.realtimeSinceStartup + 2f;
            while (Field<float>(burstArena, burstAgeField) < .035f &&
                Time.realtimeSinceStartup < visualDeadline) yield return null;
            float burstAge = Field<float>(burstArena, burstAgeField);
            Check(burstAge >= .035f && burstAge <= .18f &&
                lab.Simulation.Elapsed == terminalElapsed && lab.Finished,
                "natural terminal burst animation is live while the authoritative terminal tick stays fixed");
            Debug.Log(Prefix + " BURST actual reason=" + lab.Reason + " t=" + lab.Simulation.Elapsed +
                " A=" + lab.Simulation.A.Burst + " B=" + lab.Simulation.B.Burst + " collisions=" + lab.Report.CollisionCount +
                " captureAge=" + burstAge);
            yield return CapturePrestige("19-authoritative-burst-100");
            yield return Click("Main menu");
            Check(before == ProfileFileSnapshot() && replays.SequenceEqual(ArchivedIds()),
                "real laboratory contact and burst grant no rewards and create no competitive archive");
        }

        // A meaningful contact remains in the actual replay track. Read only
        // the small recent window; ignore fresh tiny contacts hiding an earlier
        // visible strong one. Wait a few ticks for the transient to develop.
        static bool TryPrestigeContact(BattleMatch match, out ReplayCollisionEvent contact)
        {
            for (int i = match.Replay.CollisionCount - 1; i >= 0; i--)
            {
                var candidate = match.Replay.GetCollision(i);
                float age = match.Simulation.Elapsed - candidate.Time;
                if (age > .15f) break;
                if (age >= .035f && candidate.Impulse >= .025f)
                {
                    contact = candidate;
                    return true;
                }
            }
            contact = default;
            return false;
        }

        IEnumerator ApplyPrestigeLabPlan(LabPreset plan)
        {
            yield return Click("Reset lab inputs");
            yield return VisualCycle("Cycle lab blade", () => SnapshotLab().BladeA == plan.BladeA, catalog.Parts.Length);
            yield return VisualCycle("Cycle lab ratchet", () => SnapshotLab().RatchetA == plan.RatchetA, catalog.Parts.Length);
            yield return VisualCycle("Cycle lab tip", () => SnapshotLab().TipA == plan.TipA, catalog.Parts.Length);
            yield return VisualCycle("Cycle lab opponent", () => SnapshotLab().BladeB == plan.BladeB, catalog.Parts.Length);
            yield return VisualCycle("Cycle rival ratchet", () => SnapshotLab().RatchetB == plan.RatchetB, catalog.Parts.Length);
            yield return VisualCycle("Cycle rival tip", () => SnapshotLab().TipB == plan.TipB, catalog.Parts.Length);
            yield return VisualCycle("Cycle lab arena", () => SnapshotLab().StadiumId == plan.StadiumId, catalog.Stadiums.Length);
            yield return VisualCycle("Cycle lab spawns", () => SnapshotLab().Spawn == plan.Spawn, 3);
            yield return VisualCycle("Toggle lab spin", () => SnapshotLab().DirectionA == plan.DirectionA, 2);
            yield return VisualCycle("Toggle rival spin", () => SnapshotLab().DirectionB == plan.DirectionB, 2);
            yield return VisualCycle("Cycle lab quality", () => Mathf.Approximately(SnapshotLab().QualityA, plan.QualityA), 3);
            yield return VisualCycle("Cycle rival quality", () => Mathf.Approximately(SnapshotLab().QualityB, plan.QualityB), 3);
            yield return VisualRange("Lab RPM", () => SnapshotLab().RpmA, plan.RpmA);
            yield return VisualRange("Rival RPM", () => SnapshotLab().RpmB, plan.RpmB);
            yield return VisualRange("Lab tilt", () => SnapshotLab().TiltA, plan.TiltA);
            yield return VisualRange("Rival tilt", () => SnapshotLab().TiltB, plan.TiltB);
            Check(SamePreset(SnapshotLab(), plan), "all real lab controls match the detached recipe");
        }

        string FirstPrestigeShopInspect()
        {
            var part = catalog.Parts.First(p => p && !profile.Owns(p.Id));
            return "Inspect: " + part.DisplayName;
        }

        IEnumerator ValidatePrestigeShopPointers()
        {
            Check(ScreenName == "Shop", "actual shop list is open");
            var first = catalog.Parts.First(p => p && !profile.Owns(p.Id));
            var persisted = ProfileFileSnapshot();
            var selected = Field<TopPart[]>(game, "_selected").ToArray();
            yield return PointerClickVisible(FirstPrestigeShopInspect());
            Check(ScreenName == "Shop" && Field<string>(game, "_pendingPurchase") == first.Id &&
                Field<string>(hud, "currentTitle") == first.DisplayName,
                "visible first shop action opens the actual candidate");
            var sample = selected.ToArray();
            sample[(int)first.Kind] = first;
            CheckAssemblyPreview(sample);
            Check(ProfileFileSnapshot() == persisted && !profile.Owns(first.Id) &&
                Field<TopPart[]>(game, "_selected").SequenceEqual(selected),
                "pointer inspection does not purchase or equip");
            yield return Click("Shop");
            yield return PointerClickVisible("Main menu");
            Check(ScreenName == "Menu" && ProfileFileSnapshot() == persisted,
                "visible shop Main menu returns without progression changes");
        }

        IEnumerator VisualCycle(string action, Func<bool> reached, int limit)
        {
            for (int i = 0; i < limit && !reached(); i++) yield return Click(action);
            Check(reached(), "lab controls reached desired value: " + action);
        }

        IEnumerator VisualRange(string label, Func<float> current, float desired)
        {
            for (int i = 0; i < 32 && !Mathf.Approximately(current(), desired); i++)
                yield return Click(label + (current() < desired ? " +" : " -"));
            Check(Mathf.Approximately(current(), desired), "lab range reached desired value: " + label);
        }

        void CheckPrestigeArenaParts(ArenaPresentation arena, string field, TopPart[] parts)
        {
            var holders = Field<Transform[]>(arena, field);
            Check(holders.Length == parts.Length, "live arena has each modular part for " + field);
            for (int i = 0; i < parts.Length; i++)
                CheckPreviewMeshes(parts[i].Model, holders[i], "live arena " + field + " " + parts[i].Id);
        }

        // Compare geometry without material names or model names so recolors of the
        // same imported topology do not satisfy this acceptance check.
        static string PrestigeGeometry(GameObject model)
        {
            var meshes = model.GetComponentsInChildren<MeshFilter>(true)
                .Select(f => f.sharedMesh).Where(m => m != null).ToArray();
            CheckQuiet(meshes.Length > 0, "no mesh geometry in " + model.name);
            return string.Join("|", meshes.Select(m =>
                FormattableString.Invariant(
                    $"{m.vertexCount}:{m.subMeshCount}:{m.bounds.center.x:F5},{m.bounds.center.y:F5},{m.bounds.center.z:F5}:{m.bounds.size.x:F5},{m.bounds.size.y:F5},{m.bounds.size.z:F5}:") +
                string.Join(",", Enumerable.Range(0, m.subMeshCount).Select(i => m.GetIndexCount(i))))
                .OrderBy(s => s, StringComparer.Ordinal));
        }

        IEnumerator CapturePrestige(string name)
        {
            string folder = Path.Combine(RootPath, "Screenshots");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name + ".png");
            Check(!visualScreenshots.Contains(path), "unique visual capture name " + name);
            ScreenCapture.CaptureScreenshot(path);
            visualScreenshots.Add(path);
            Debug.Log(Prefix + " SCREENSHOT requested " + path);
            yield return new WaitForEndOfFrame();
            yield return null;
        }

        void CheckPrestigePng(string path)
        {
            Check(CompletePrestigePng(path), "complete PNG written " + Path.GetFileName(path));
            var bytes = new byte[24];
            using (var stream = File.OpenRead(path))
                Check(stream.Read(bytes, 0, bytes.Length) == bytes.Length, "complete PNG header " + Path.GetFileName(path));
            int ReadBig(int i) => (bytes[i] << 24) | (bytes[i + 1] << 16) | (bytes[i + 2] << 8) | bytes[i + 3];
            Check(bytes.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
                bytes[12] == 73 && bytes[13] == 72 && bytes[14] == 68 && bytes[15] == 82 &&
                ReadBig(16) == displayWidth && ReadBig(20) == displayHeight,
                "actual screenshot pixel dimensions " + displayWidth + "x" + displayHeight + " " + Path.GetFileName(path));
        }

        static bool CompletePrestigePng(string path)
        {
            // The standalone screenshot writer is asynchronous. A nonempty file
            // or even its IHDR is insufficient evidence that the PNG finished.
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    if (stream.Length < 45) return false;
                    stream.Seek(-12, SeekOrigin.End);
                    var end = new byte[12];
                    return stream.Read(end, 0, end.Length) == end.Length &&
                        end.SequenceEqual(new byte[] { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 });
                }
            }
            catch (IOException) { return false; }
        }
    }
}
