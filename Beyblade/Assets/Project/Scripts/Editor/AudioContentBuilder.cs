using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BeybladeCombat
{
    public static class AudioContentBuilder
    {
        const string Path = "Assets/Project/Resources/CombatAudio.mixer";
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [MenuItem("Beyblade Combat/Generate Audio Mixer")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<AudioMixer>(Path)) return;
            var type = typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController", true);
            var mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", Flags).Invoke(null, new object[] { Path });
            var master = type.GetProperty("masterGroup", Flags).GetValue(mixer);
            var create = type.GetMethod("CreateNewGroup", Flags);
            var music = (AudioMixerGroup)create.Invoke(mixer, new object[] {"Music", true});
            var effects = (AudioMixerGroup)create.Invoke(mixer, new object[] {"SFX", true});
            var children = Array.CreateInstance(master.GetType(), 2);
            children.SetValue(music, 0); children.SetValue(effects, 1);
            master.GetType().GetProperty("children", Flags).SetValue(master, children);
            foreach(var group in new[]{music,effects})
            {
                if (!AssetDatabase.Contains(group)) AssetDatabase.AddObjectToAsset(group, mixer);
                EditorUtility.SetDirty(group);
            }
            EditorUtility.SetDirty((UnityEngine.Object)master);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            if(mixer.FindMatchingGroups("Music").Length!=1||mixer.FindMatchingGroups("SFX").Length!=1)
                throw new InvalidOperationException("Audio mixer groups were not created.");
            Debug.Log("Beyblade Combat: Master / Music / SFX audio mixer generated.");
        }
    }
}
