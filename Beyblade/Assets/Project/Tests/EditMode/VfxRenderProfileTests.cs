using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class VfxRenderProfileTests
    {
        static Type TypeOf(string fullName) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(fullName, false)).First(t => t != null);

        static object Component(Object profile, string name) => ((IEnumerable)profile.GetType()
            .GetField("components").GetValue(profile)).Cast<object>().Single(c => c.GetType().Name == name);

        static object Value(object component, string field)
        {
            object parameter = component.GetType().GetField(field).GetValue(component);
            Assert.That(parameter.GetType().GetProperty("overrideState").GetValue(parameter), Is.True, field);
            return parameter.GetType().GetProperty("value").GetValue(parameter);
        }

        [TestCase("Battle", .42f, 1.05f, .12f)]
        [TestCase("Menu", .22f, .92f, .06f)]
        [TestCase("Cinematic", .78f, 1.05f, -.55f)]
        public void AuthoredAndFallbackProfilesHaveBoundedMatchingDefaults(string kind, float bloom, float threshold, float exposure)
        {
            var profileType = TypeOf("UnityEngine.Rendering.VolumeProfile");
            var factory = TypeOf("BeybladeCombat.Vfx.VfxVolumeProfiles");
            var enumType = TypeOf("BeybladeCombat.Vfx.VfxRenderProfile");
            var asset = Resources.Load("Vfx/" + kind + "Volume", profileType);
            Assert.That(asset, Is.Not.Null, "Authored editable profile asset must import");
            var fallback = (Object)factory.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new[] { Enum.Parse(enumType, kind) });
            try
            {
                foreach (var profile in new[] { asset, fallback })
                {
                    var b = Component(profile, "Bloom");
                    Assert.That((float)Value(b, "intensity"), Is.EqualTo(bloom).Within(.0001f));
                    Assert.That((float)Value(b, "threshold"), Is.EqualTo(threshold).Within(.0001f));
                    Assert.That((int)Value(b, "maxIterations"), Is.InRange(3, 5));
                    Assert.That(Value(b, "highQualityFiltering"), Is.False);
                    Assert.That(Value(Component(profile, "Tonemapping"), "mode").ToString(), Is.EqualTo("Neutral"));
                    Assert.That((float)Value(Component(profile, "ColorAdjustments"), "postExposure"), Is.EqualTo(exposure).Within(.0001f));
                    Assert.That((float)Value(Component(profile, "Vignette"), "intensity"), Is.InRange(0f, .36f));
                    Assert.That(Value(Component(profile, "DepthOfField"), "mode").ToString(), Is.EqualTo("Off"));
                    foreach (string disabled in new[] { "MotionBlur", "ChromaticAberration", "FilmGrain" })
                        Assert.That((float)Value(Component(profile, disabled), "intensity"), Is.Zero);
                }
            }
            finally
            {
                foreach (Object child in (IEnumerable)fallback.GetType().GetField("components").GetValue(fallback))
                    Object.DestroyImmediate(child);
                Object.DestroyImmediate(fallback);
            }
        }
    }
}
