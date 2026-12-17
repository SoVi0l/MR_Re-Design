using ReDesign.Orders;
using UnityEngine;

namespace ReDesign
{
    public sealed class CustomerAvatar : MonoBehaviour
    {
        public enum Pose
        {
            Idle, Walk, Offer, Sit, Inspect, React, Arrive, Talk, Give, Depart, Rise,
            Approach, WalkWithOrder, ToSofa, SitDown, SeatedLook, ToInterior, ToPortal, ToStandby,
            StandingLook, FromStandby, TurnLeft, TurnRight
        }

        [SerializeField] private Transform torso;
        [SerializeField] private Transform head;
        [SerializeField] private Transform armLeft;
        [SerializeField] private Transform armRight;
        [SerializeField] private Transform legLeft;
        [SerializeField] private Transform legRight;
        [SerializeField] private Transform face;
        [SerializeField] private Renderer coat;
        [SerializeField] private Transform[] expressions;
        [SerializeField] private Transform rightHand;
        [SerializeField] private ImportedMotion[] variants;
        [SerializeField] private Transform[] hands;
        private int variant;
        private Vector3 rest;
        private float time;
        private Pose pose;
        private bool paused;

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (HasImportedArt)
                foreach (var motion in variants)
                    motion.SetPaused(paused);
        }
        private CustomerReaction reaction;

        private bool HasImportedArt => variants != null && variants.Length != 0;
        public Transform RightHand => HasImportedArt ? hands[variant] : rightHand;

        public void SetVariant(int index)
        {
            if (!HasImportedArt) return;
            variant = index % variants.Length;
            for (int i = 0; i < variants.Length; i++)
                variants[i].gameObject.SetActive(i == variant);
        }

        private void Awake() => rest = torso.localPosition;

        public void SetCoat(Color color)
        {
            var values = new MaterialPropertyBlock();
            coat.GetPropertyBlock(values);
            values.SetColor("_BaseColor", color);
            coat.SetPropertyBlock(values);
        }

        public float SetPose(Pose next, CustomerReaction mood = CustomerReaction.Neutral)
        {
            if (pose != next) time = 0f;
            pose = next;
            reaction = mood;
            if (HasImportedArt)
            {
                (int number, bool loop) = next switch
                {
                    Pose.Arrive => (1, false),
                    Pose.Approach => (2, true),
                    Pose.ToSofa => (6, true),
                    Pose.SitDown => (7, false),
                    Pose.SeatedLook => (9, false),
                    Pose.ToInterior => (11, true),
                    Pose.ToPortal => (17, true),
                    Pose.ToStandby => (19, true),
                    Pose.StandingLook => (21, false),
                    Pose.FromStandby => (22, true),
                    Pose.Walk => (23, true),
                    Pose.WalkWithOrder => (24, true),
                    Pose.TurnLeft => (25, false),
                    Pose.TurnRight => (26, false),
                    Pose.Talk => (3, false),
                    Pose.Offer => (4, true),
                    Pose.Give => (5, false),
                    Pose.Sit => (8, true),
                    Pose.Rise => (10, false),
                    Pose.Inspect => (12, false),
                    Pose.Depart => (18, false),
                    Pose.React => (mood switch
                    {
                        CustomerReaction.Happy => 13, CustomerReaction.Neutral => 14,
                        CustomerReaction.Sad => 15, _ => 16
                    }, false),
                    _ => (20, true)
                };
                return variants[variant].PlayNumber(number, loop);
            }
            for (int i = 0; i < expressions.Length; i++)
                expressions[i].gameObject.SetActive(i == ExpressionIndex(mood));
            return 0f;
        }

        private static int ExpressionIndex(CustomerReaction mood) => mood switch
        {
            CustomerReaction.Angry => 0,
            CustomerReaction.Sad => 1,
            CustomerReaction.Neutral => 2,
            _ => 3
        };

        private void Update()
        {
            if (paused || HasImportedArt) return;
            time += Time.deltaTime;
            float wave = Mathf.Sin(time * 3f);
            float step = Mathf.Sin(time * 8.6f);
            bool seated = pose is Pose.Sit or Pose.SitDown or Pose.SeatedLook;
            bool walking = pose is Pose.Walk or Pose.Approach or Pose.WalkWithOrder or Pose.ToSofa or
                Pose.ToInterior or Pose.ToPortal or Pose.ToStandby or Pose.FromStandby;
            float hip = seated ? -.29f : walking ? .024f * Mathf.Abs(step) : .009f * wave;
            float stride = walking ? step * 30f : 0f;
            float arm = pose == Pose.Offer ? -60f : 0f;
            float tilt = pose == Pose.Inspect ? 12f : 0f;
            float turn = pose == Pose.Inspect ? 34f * wave : 6f * wave;

            if (pose == Pose.React)
            {
                (arm, tilt, turn) = reaction switch
                {
                    CustomerReaction.Angry => (-44f + wave * 20f, 11f, wave * 9f),
                    CustomerReaction.Sad => (-5f, 29f, -12f),
                    CustomerReaction.Neutral => (-18f, wave * 8f, wave * 13f),
                    _ => (-128f + wave * 24f, -12f, wave * 12f)
                };
            }

            torso.localPosition = rest + Vector3.up * hip;
            head.localRotation = Quaternion.Euler(tilt, turn, pose == Pose.Sit ? 8f : 0f);
            float left = pose == Pose.React ? arm : -stride * .7f;
            armLeft.localRotation = Quaternion.Euler(left, 0, 7f);
            armRight.localRotation = Quaternion.Euler(arm + stride * .7f, 0, -7f);
            float chair = seated ? -65f : 0f;
            legLeft.localRotation = Quaternion.Euler(chair + stride, 0, 0);
            legRight.localRotation = Quaternion.Euler(chair - stride, 0, 0);
            face.localScale = Vector3.one;
        }
    }
}