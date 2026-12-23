using System.Collections.Generic;
using UnityEngine;

namespace BankAlHazz.UI
{
    /// <summary>Plays the sounds in Assets/Resources/Audio, made by Tools/make_sounds.py.</summary>
    public static class Sfx
    {
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly AudioSource[] voices = new AudioSource[6];
        private static AudioSource road, music;
        private static int next;
        private static bool muted, silent; // silent: no music

        public static bool Muted
        {
            get { return muted; }
            set { muted = value; if (value) RoadEnd(); PlayerPrefs.SetInt("muted", value ? 1 : 0); PlayTune(); }
        }

        public static bool NoMusic
        {
            get { return silent; }
            set { silent = value; PlayerPrefs.SetInt("nomusic", value ? 1 : 0); PlayTune(); }
        }

        public static void Init(GameObject on)
        {
            for (int i = 0; i < voices.Length; i++) voices[i] = on.AddComponent<AudioSource>();
            road = on.AddComponent<AudioSource>();
            road.loop = true;
            muted = PlayerPrefs.GetInt("muted", 0) == 1;
            silent = PlayerPrefs.GetInt("nomusic", 0) == 1;
            music = on.AddComponent<AudioSource>();
            music.loop = true;
        }

        private static string tune;

        /// <summary>The music from now on: "music_menu" or "music_match", made by Tools/make_music.py.</summary>
        public static void Music(string name)
        {
            tune = name;
            PlayTune();
        }

        private static void PlayTune()
        {
            if (muted || silent || tune == null) { music.Stop(); return; }
            music.volume = tune == "music_match" ? .22f : .38f; // the match has its own sounds over it
            if (music.isPlaying && music.clip == Clip(tune)) return;
            music.clip = Clip(tune);
            music.Play();
        }

        private static AudioClip Clip(string name)
        {
            AudioClip c;
            if (clips.TryGetValue(name, out c) && c != null) return c;
            c = Resources.Load<AudioClip>("Audio/" + name);
            if (c == null) Debug.LogError("Missing sound: " + name);
            return clips[name] = c;
        }

        public static void Play(string name, float volume = 1, float pitch = 1)
        {
            if (muted || Ui.Fast) return;
            var voice = voices[next++ % voices.Length];
            voice.clip = Clip(name);
            voice.volume = volume;
            voice.pitch = pitch;
            voice.Play();
        }

        /// <summary>The sound of a vehicle on the road: call every frame while it drives.</summary>
        public static void Road(string name, float volume, float pitch)
        {
            if (muted || Ui.Fast) return;
            road.volume = volume;
            road.pitch = pitch;
            if (road.isPlaying && road.clip == Clip(name)) return;
            road.clip = Clip(name);
            road.Play();
        }

        public static void RoadEnd() { if (road != null) road.Stop(); }
    }
}
