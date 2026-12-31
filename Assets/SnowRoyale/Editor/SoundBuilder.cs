using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Gives the game its sounds: one file in the Sounds folder for each name in the Sound list, all made with ElevenLabs.
    /// To change a sound, put another file with the same name there, then use the menu "SnowRoyale/Build Sounds".
    /// </summary>
    public static class SoundBuilder
    {
        const string Folder = "Assets/SnowRoyale/Sounds/";

        [MenuItem("SnowRoyale/Build Sounds")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var sounds = UnityEngine.Object.FindAnyObjectByType<Sounds>();
            if (sounds == null) sounds = new GameObject("Sounds").AddComponent<Sounds>();
            var so = new SerializedObject(sounds);
            SerializedProperty list = so.FindProperty("clips");
            string[] names = Enum.GetNames(typeof(Sound));
            list.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Prepare(names[i]);
            so.ApplyModifiedPropertiesWithoutUndo();
            AddMusic();
            EditorSceneManager.MarkSceneDirty(sounds.gameObject.scene);
            EditorSceneManager.SaveScene(sounds.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        static void AddMusic()
        {
            const string path = Folder + "BattleMusic.mp3";
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // Long music stays packed in memory. Unpacked it would need about 35 MB.
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.5f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();

            var music = UnityEngine.Object.FindAnyObjectByType<Music>();
            if (music == null) music = new GameObject("Music").AddComponent<Music>();
            var so = new SerializedObject(music);
            so.FindProperty("match").objectReferenceValue = UnityEngine.Object.FindAnyObjectByType<MatchManager>();
            so.FindProperty("clip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Small files for phones. A sound that comes from one place needs only one channel.</summary>
        static AudioClip Prepare(string name)
        {
            string path = $"{Folder}{name}.wav";
            if (!File.Exists(path)) throw new FileNotFoundException($"There is no sound file for {name}.", path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = clip.length > 4f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
