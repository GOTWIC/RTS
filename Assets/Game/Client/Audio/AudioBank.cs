using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>All sounds with their mixing data. Built from AudioManifest.json by RTS/Build Game Assets.</summary>
    public sealed class AudioBank : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            public string Name;
            public string Category;
            public bool Loop;
            public float Volume = 1f;
            public AudioClip[] Clips = Array.Empty<AudioClip>();
        }

        public Sound[] Sounds = Array.Empty<Sound>();
        public Sound[] Music = Array.Empty<Sound>();

        private Dictionary<string, Sound> lookup;

        public Sound Find(string name)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, Sound>();
                foreach (Sound sound in Sounds) { lookup[sound.Name] = sound; }
                foreach (Sound track in Music) { lookup["Music_" + track.Name] = track; }
            }
            return lookup.TryGetValue(name, out Sound found) ? found : null;
        }
    }
}
