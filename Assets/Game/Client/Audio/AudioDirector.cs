using System.Collections.Generic;
using UnityEngine;

namespace Rts.Client
{
    public enum MusicMood { None, Menu, Match }

    /// <summary>
    /// Plays everything. Sounds of the battlefield get their loudness and side from where they are on screen, not
    /// from the distance to the high camera. The three match tracks run in step and only their volumes change.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        private const int Voices = 40;
        private const int VoicesPerSound = 5;
        private static readonly string[] MatchTracks = { "Exploration", "Tension", "Battle" };

        private sealed class Voice
        {
            public AudioSource Source;
            public AudioBank.Sound Sound;
            public float Started, Loudness;
        }

        /// <summary>Everything of one kind that hums on screen, mixed into a single source.</summary>
        private sealed class LoopMix
        {
            public AudioSource Source;
            public AudioBank.Sound Sound;
            public float Power, Pan, Pitch, Volume;
        }

        private AudioBank bank;
        private readonly Dictionary<string, LoopMix> loops = new Dictionary<string, LoopMix>();
        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<AudioBank.Sound, float> lastPlayed = new Dictionary<AudioBank.Sound, float>();
        private readonly AudioSource[] tracks = new AudioSource[4];
        private readonly float[] trackVolumes = new float[4];
        private MusicMood mood;
        private float heat;

        /// <summary>Set by the match view: what the camera looks at and how far away it is.</summary>
        public Vector3 Focus { get; set; }
        public float ViewDistance { get; set; } = 130f;
        public Camera Camera { get; set; }

        private void Awake()
        {
            bank = Resources.Load<AudioBank>("AudioBank");
            gameObject.AddComponent<AudioListener>();
            for (int i = 0; i < Voices; i++)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                voices.Add(new Voice { Source = source });
            }
            for (int i = 0; i < tracks.Length; i++)
            {
                tracks[i] = gameObject.AddComponent<AudioSource>();
                tracks[i].playOnAwake = false;
                tracks[i].loop = true;
                tracks[i].volume = 0f;
                tracks[i].clip = bank != null ? bank.Find("Music_" + (i == 0 ? "Menu" : MatchTracks[i - 1]))?.Clips[0] : null;
            }
        }

        /// <summary>For tests that nobody should hear.</summary>
        public static bool Muted { get; set; }

        public void SetMood(MusicMood next)
        {
            if (mood == next) { return; }
            mood = next;
            heat = 0f;
            if (next == MusicMood.Menu) { tracks[0].Play(); }
            if (next != MusicMood.Match) { return; }
            double start = AudioSettings.dspTime + 0.2;
            for (int i = 1; i < tracks.Length; i++) { tracks[i].Stop(); tracks[i].PlayScheduled(start); }
        }

        /// <summary>Tells the music how much is going on. A shot is about 0.01, a lost base 1.</summary>
        public void AddHeat(float amount) => heat = Mathf.Min(1.6f, heat + amount);

        /// <summary>Interface sounds and announcements.</summary>
        public void Play(string name, float loudness = 1f)
        {
            AudioBank.Sound sound = bank != null ? bank.Find(name) : null;
            if (sound == null) { return; }
            float bus = sound.Category == "UI" ? GameSettings.InterfaceVolume : GameSettings.EffectsVolume;
            Start(sound, loudness * bus, 0f, sound.Category == "UI" ? 0.02f : 0f);
        }

        public void PlayAt(string name, Vector3 place, float loudness = 1f)
        {
            AudioBank.Sound sound = bank != null ? bank.Find(name) : null;
            if (sound == null || Camera == null) { return; }
            float volume = loudness * Hear(place, out float pan) * GameSettings.EffectsVolume;
            if (volume >= 0.02f) { Start(sound, volume, pan, 0.05f); }
        }

        private float Hear(Vector3 place, out float pan)
        {
            Vector3 away = place - Focus;
            float distance = new Vector2(away.x, away.z).magnitude;
            // Everything on screen is heard; beyond that it fades within another screen width
            float reach = ViewDistance * 0.9f + 40f;
            float near = Mathf.Clamp01(1.35f - distance / (reach * 1.6f));
            float zoom = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(60f, 420f, ViewDistance));
            pan = Mathf.Clamp(Vector3.Dot(away, Camera.transform.right) / reach, -1f, 1f) * 0.65f;
            return near * near * zoom;
        }

        /// <summary>Call every frame for each thing that hums. A hundred engines become one sound, louder than a single one.</summary>
        public void Hum(string name, Vector3 place, float loudness, float pitch = 1f)
        {
            if (bank == null || Camera == null || loudness <= 0f) { return; }
            if (!loops.TryGetValue(name, out LoopMix mix))
            {
                AudioBank.Sound sound = bank.Find(name);
                mix = new LoopMix { Sound = sound };
                if (sound != null && sound.Clips.Length > 0)
                {
                    mix.Source = gameObject.AddComponent<AudioSource>();
                    mix.Source.playOnAwake = false;
                    mix.Source.loop = true;
                    mix.Source.spatialBlend = 0f;
                    mix.Source.clip = sound.Clips[0];
                }
                loops.Add(name, mix);
            }
            float heard = loudness * Hear(place, out float pan);
            float power = heard * heard;
            mix.Power += power;
            mix.Pan += pan * power;
            mix.Pitch += pitch * power;
        }

        private void MixLoops(float dt)
        {
            foreach (LoopMix mix in loops.Values)
            {
                if (mix.Source == null) { continue; }
                bool heard = mix.Power > 1e-5f;
                // Many quiet sources add up, but never beyond a fixed ceiling
                float target = heard ? 1f - Mathf.Exp(-Mathf.Sqrt(mix.Power) * 1.4f) : 0f;
                mix.Volume = Mathf.MoveTowards(mix.Volume, target, dt * 1.8f);
                mix.Source.volume = mix.Volume * mix.Sound.Volume * GameSettings.EffectsVolume;
                if (heard)
                {
                    float blend = 1f - Mathf.Exp(-6f * dt);
                    mix.Source.panStereo = Mathf.Lerp(mix.Source.panStereo, mix.Pan / mix.Power, blend);
                    mix.Source.pitch = Mathf.Lerp(mix.Source.pitch, mix.Pitch / mix.Power, blend);
                    if (!mix.Source.isPlaying) { mix.Source.time = Random.value * mix.Source.clip.length * 0.9f; mix.Source.Play(); }
                }
                else if (mix.Volume <= 0f && mix.Source.isPlaying) { mix.Source.Stop(); }
                mix.Power = mix.Pan = mix.Pitch = 0f;
            }
        }

        private void Start(AudioBank.Sound sound, float loudness, float pan, float pitchSpread)
        {
            if (sound.Clips.Length == 0 || loudness <= 0f) { return; }
            float now = Time.unscaledTime;
            // Dozens of guns in the same instant are one sound
            if (lastPlayed.TryGetValue(sound, out float last) && now - last < 0.035f) { return; }

            int same = 0;
            Voice free = null, weakest = null, oldestSame = null;
            foreach (Voice voice in voices)
            {
                if (!voice.Source.isPlaying) { free = free ?? voice; continue; }
                if (voice.Sound == sound)
                {
                    same++;
                    if (oldestSame == null || voice.Started < oldestSame.Started) { oldestSame = voice; }
                }
                if (weakest == null || voice.Loudness < weakest.Loudness) { weakest = voice; }
            }
            float volume = sound.Volume * loudness;
            Voice chosen = same >= VoicesPerSound ? oldestSame : free;
            if (chosen == null)
            {
                if (weakest == null || weakest.Loudness > volume) { return; }
                chosen = weakest;
            }

            lastPlayed[sound] = now;
            chosen.Sound = sound;
            chosen.Started = now;
            chosen.Loudness = volume;
            chosen.Source.Stop();
            chosen.Source.clip = sound.Clips[Random.Range(0, sound.Clips.Length)];
            chosen.Source.volume = volume;
            chosen.Source.panStereo = pan;
            chosen.Source.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            chosen.Source.loop = false;
            chosen.Source.Play();
        }

        private void Update()
        {
            AudioListener.volume = Muted ? 0f : GameSettings.MasterVolume;
            float dt = Time.unscaledDeltaTime;
            heat = Mathf.Max(0f, heat - dt * 0.07f);
            MixLoops(dt);

            float battle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, heat));
            float tension = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.4f, heat)) * (1f - battle);
            for (int i = 0; i < tracks.Length; i++)
            {
                float target = i == 0 ? (mood == MusicMood.Menu ? 1f : 0f)
                    : mood != MusicMood.Match ? 0f
                    : i == 1 ? Mathf.Max(0f, 1f - battle - tension) : i == 2 ? tension : battle;
                // Slow into calm, quick into battle
                trackVolumes[i] = Mathf.MoveTowards(trackVolumes[i], target, dt * (target > trackVolumes[i] ? 0.4f : 0.22f));
                AudioBank.Sound track = bank != null ? bank.Find("Music_" + (i == 0 ? "Menu" : MatchTracks[i - 1])) : null;
                // Equal power, so the crossfade has no dip
                tracks[i].volume = Mathf.Sqrt(trackVolumes[i]) * (track?.Volume ?? 0f) * GameSettings.MusicVolume;
                if (mood != MusicMood.Menu && i == 0 && trackVolumes[0] <= 0f && tracks[0].isPlaying) { tracks[0].Stop(); }
            }
        }
    }
}
