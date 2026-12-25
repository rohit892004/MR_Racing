using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Prepares the sound files and puts them in the Sound Book.</summary>
    static class SoundMaker
    {
        const string Folder = TrackAssets.Root + "/Sounds/";
        const string Voices = TrackAssets.Root + "/Voice/";

        // Sounds that are not here play at 0.7.
        static readonly Dictionary<Sound, float> Volumes = new Dictionary<Sound, float>
        {
            { Sound.Move, 0.45f }, { Sound.Press, 0.6f }, { Sound.Point, 0.6f }, { Sound.Undo, 0.5f }, { Sound.Denied, 0.45f },
            { Sound.Count, 0.55f }, { Sound.Gate, 0.5f }, { Sound.Spark, 0.65f }, { Sound.Lap, 0.6f }, { Sound.Win, 0.85f },
            { Sound.LowBattery, 0.35f }, { Sound.Boost, 0.8f }, { Sound.PortalOpen, 0.9f }, { Sound.LightsOut, 0.9f }, { Sound.Flash, 1f },
            { Sound.RadioOn, 0.35f }, { Sound.RadioOff, 0.3f }, { Sound.PutBack, 0.6f }, { Sound.Fly, 0.6f },
        };

        public static SoundBook Book()
        {
            SoundBook book = TrackAssets.LoadOrMake("Settings/SoundBook.asset", NewBook);
            AddNewSounds(book);
            return book;
        }

        static SoundBook NewBook()
        {
            var book = ScriptableObject.CreateInstance<SoundBook>();
            book.calm = Music("MusicCalm");
            book.race = Music("MusicRace");
            book.dark = Music("MusicDark");
            book.final = Music("MusicFinal");
            book.motor = Short("Motor");
            book.whine = Short("Whine");
            book.roll = Short("Roll");
            book.skid = Short("Skid");
            book.jet = Short("Jet");
            book.portalHum = Short("PortalHum");

            return book;
        }

        // A newer version of the kit can have sounds that an older book doesn't know. What is there stays as it is.
        static void AddNewSounds(SoundBook book)
        {
            var entries = new List<SoundBook.Entry>(book.entries);
            foreach (Sound sound in Enum.GetValues(typeof(Sound)))
                if (!entries.Exists(entry => entry.sound == sound))
                    entries.Add(new SoundBook.Entry { sound = sound, clips = Variations(sound.ToString()), volume = Volumes.TryGetValue(sound, out float volume) ? volume : 0.7f });
            if (entries.Count == book.entries.Length) return;
            book.entries = entries.ToArray();
            EditorUtility.SetDirty(book);
        }

        /// <summary>Finds the sound file of each line that has none yet.</summary>
        public static void AddVoices(Story story)
        {
            foreach (Line line in story.lines)
                if (line.voice == null) line.voice = Load(Voices + line.name + ".ogg", AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis);
        }

        // Bump, or else Bump1, Bump2 and so on.
        static AudioClip[] Variations(string name)
        {
            AudioClip only = Short(name);
            if (only != null) return new[] { only };
            var clips = new List<AudioClip>();
            for (AudioClip clip = Short(name + 1); clip != null; clip = Short(name + (clips.Count + 1))) clips.Add(clip);
            if (clips.Count == 0) Debug.LogWarning($"There is no sound file for \"{name}\" in {Folder}");
            return clips.ToArray();
        }

        static AudioClip Short(string name) => Load(Folder + name + ".wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
        static AudioClip Music(string name) => Load(Folder + name + ".ogg", AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis);

        static AudioClip Load(string path, AudioClipLoadType loadType, AudioCompressionFormat format)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return null;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != loadType || settings.compressionFormat != format)
            {
                settings.loadType = loadType;
                settings.compressionFormat = format;
                settings.quality = 0.75f;
                settings.preloadAudioData = loadType != AudioClipLoadType.Streaming;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
