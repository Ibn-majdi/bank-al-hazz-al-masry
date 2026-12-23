using System.Collections.Generic;
using UnityEngine;

namespace BankAlHazz.UI
{
    /// <summary>Plays the sounds in Assets/Resources/Audio, made by Tools/make_sounds.py.</summary>
    public static class Sfx
    {
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly AudioSource[] voices = new AudioSource[6];
        private static AudioSource road;
        private static int next;
        private static bool muted;

        public static bool Muted
        {
            get { return muted; }
            set { muted = value; if (value) RoadEnd(); PlayerPrefs.SetInt("muted", value ? 1 : 0); }
        }

        public static void Init(GameObject on)
        {
            for (int i = 0; i < voices.Length; i++) voices[i] = on.AddComponent<AudioSource>();
            road = on.AddComponent<AudioSource>();
            road.loop = true;
            muted = PlayerPrefs.GetInt("muted", 0) == 1;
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
