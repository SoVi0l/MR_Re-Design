using System;
using UnityEngine;

namespace ReDesign
{
    public sealed class InterfaceClipLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Clip
        {
            public int number;
            public float duration;
            public AnimationCurve accent;
        }

        [SerializeField] private Clip[] clips;

        public Clip Get(int number)
        {
            foreach (var clip in clips)
                if (clip.number == number) return clip;
            return null;
        }
    }
}