using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ReDesign
{
    [RequireComponent(typeof(Animator))]
    public sealed class ImportedMotion : MonoBehaviour
    {
        [SerializeField] private AnimationClip[] clips;
        private PlayableGraph graph;
        private AnimationClipPlayable playing;
        private AnimationClip current;
        private bool keepPlaying;
        private bool paused;

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (!graph.IsValid()) return;

            if (paused) graph.Stop();
            else graph.Play();
        }
        private Animator animator;

        public float Play(string name, bool loop = false)
        {
            foreach (var clip in clips)
                if (clip != null && clip.name == name)
                    return StartClip(clip, loop);
            return 0f;
        }

        public float PlayNumber(int number, bool loop = false)
        {
            string marker = $"_{number:00}_";
            foreach (var clip in clips)
                if (clip != null && clip.name.Contains(marker))
                    return StartClip(clip, loop);
            return 0f;
        }

        private float StartClip(AnimationClip clip, bool loop)
        {
            if (!isActiveAndEnabled) return clip.length;

            if (!graph.IsValid())
            {
                animator = GetComponent<Animator>();
                animator.applyRootMotion = false;
                graph = PlayableGraph.Create(name + " motion");
                graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                AnimationPlayableOutput.Create(graph, "Animation", animator);
            }
            if (playing.IsValid()) graph.DestroyPlayable(playing);
            current = clip;
            keepPlaying = loop;
            playing = AnimationClipPlayable.Create(graph, clip);
            playing.SetApplyFootIK(false);
            graph.GetOutput(0).SetSourcePlayable(playing);
            if (!paused) graph.Play();
            return clip.length;
        }

        private void Update()
        {
            if (paused || current == null || !playing.IsValid()) return;
            double end = current.length;
            double time = playing.GetTime();
            if (end <= 0 || time < end) return;
            if (keepPlaying) playing.SetTime(time % end);
            else
            {
                playing.SetTime(end);
                playing.SetSpeed(0);
            }
        }

        private void OnDisable()
        {
            if (graph.IsValid()) graph.Destroy();
            current = null;
        }
    }
}