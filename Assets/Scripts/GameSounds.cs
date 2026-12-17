using System.Collections.Generic;
using ReDesign.Orders;
using UnityEngine;
using UnityEngine.Audio;

namespace ReDesign
{
    public sealed class GameSounds : MonoBehaviour
    {
        public enum Cue
        {
            PortalOpen, Greeting, Paper, Pin, Click, Place, Delete, Blocked,
            StartOrder, TimeWarning, Timeout, Angry, Sad, Neutral, Happy, Record, PortalClose, Countdown,
            Greeting_Male, Angry_Male, Sad_Male, Neutral_Male, Happy_Male,
            Greeting_OlderMale, Angry_OlderMale, Sad_OlderMale, Neutral_OlderMale, Happy_OlderMale
        }

        public enum CustomerVoice { Male, Female, OlderMale }

        [SerializeField] private AudioClip[] clips;
        [SerializeField] private AudioSource interfaceSource;
        [SerializeField] private AudioSource spaceSource;
        [SerializeField] private AudioMixerGroup voiceGroup;
        [SerializeField] private AudioListener editorListener;
        [SerializeField] private AudioListener questListener;

        private readonly List<AudioSource> spatialSources = new();
        private static GameSounds instance;

        private void Awake()
        {
            instance = this;
            spatialSources.Add(spaceSource);
#if UNITY_EDITOR
            questListener.enabled = false;
            editorListener.enabled = true;
#else
            editorListener.enabled = false;
            questListener.enabled = true;
#endif
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public static void Play(Cue cue)
        {
            if (instance == null) return;
            instance.interfaceSource.PlayOneShot(instance.clips[(int)cue]);
        }

        public static void PlayAt(Cue cue, Vector3 position)
        {
            if (instance == null) return;
            var source = instance.GetSpatialSource(instance.spaceSource.outputAudioMixerGroup);
            source.transform.position = position;
            source.PlayOneShot(instance.clips[(int)cue]);
        }

        private AudioSource GetSpatialSource(AudioMixerGroup group)
        {
            foreach (var source in spatialSources)
                if (!source.isPlaying && source.outputAudioMixerGroup == group)
                    return source;

            var extra = Instantiate(spaceSource, spaceSource.transform.parent);
            extra.outputAudioMixerGroup = group;
            spatialSources.Add(extra);
            return extra;
        }

        internal static Cue ResolveVoice(Cue cue, CustomerVoice voice) => (cue, voice) switch
        {
            (Cue.Greeting, CustomerVoice.Male) => Cue.Greeting_Male,
            (Cue.Angry, CustomerVoice.Male) => Cue.Angry_Male,
            (Cue.Sad, CustomerVoice.Male) => Cue.Sad_Male,
            (Cue.Neutral, CustomerVoice.Male) => Cue.Neutral_Male,
            (Cue.Happy, CustomerVoice.Male) => Cue.Happy_Male,
            (Cue.Greeting, CustomerVoice.OlderMale) => Cue.Greeting_OlderMale,
            (Cue.Angry, CustomerVoice.OlderMale) => Cue.Angry_OlderMale,
            (Cue.Sad, CustomerVoice.OlderMale) => Cue.Sad_OlderMale,
            (Cue.Neutral, CustomerVoice.OlderMale) => Cue.Neutral_OlderMale,
            (Cue.Happy, CustomerVoice.OlderMale) => Cue.Happy_OlderMale,
            _ => cue
        };

        public static void Greet(CustomerVoice voice, Vector3 position) =>
            PlayVoice(ResolveVoice(Cue.Greeting, voice), position);

        public static void React(CustomerReaction mood, CustomerVoice voice, Vector3 position)
        {
            Cue cue = mood switch
            {
                CustomerReaction.Angry => Cue.Angry,
                CustomerReaction.Sad => Cue.Sad,
                CustomerReaction.Neutral => Cue.Neutral,
                _ => Cue.Happy
            };
            PlayVoice(ResolveVoice(cue, voice), position);
        }

        private static void PlayVoice(Cue cue, Vector3 position)
        {
            if (instance == null) return;
            var source = instance.GetSpatialSource(instance.voiceGroup);
            source.transform.position = position;
            source.PlayOneShot(instance.clips[(int)cue]);
        }
    }
}