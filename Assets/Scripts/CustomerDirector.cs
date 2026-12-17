using System.Collections;
using System.Collections.Generic;
using ReDesign.Furniture;
using ReDesign.Graybox;
using ReDesign.MixedReality;
using ReDesign.Orders;
using UnityEngine;
using UnityEngine.UI;

namespace ReDesign
{
    public sealed class CustomerDirector : MonoBehaviour
    {
        private static readonly Color32[] Coats =
            { new(47, 128, 132, 255), new(166, 90, 62, 255), new(96, 78, 142, 255) };

        [SerializeField] private GrayboxOrderBoard board;
        [SerializeField] private RoomSetup room;
        [SerializeField] private FurnitureSpawner furniture;
        [SerializeField] private CustomerAvatar customer;
        [SerializeField] private Transform portal;
        [SerializeField] private Transform portalGate;
        [SerializeField] private ImportedMotion portalMotion;
        [SerializeField] private Transform sofa;
        [SerializeField] private Transform notePaper;
        [SerializeField] private Button paperAccept;

        private readonly List<Vector3> waypoints = new();
        // Hold the lower edge instead of rotating the sheet around its center.
        private static readonly Vector3 PaperGrip = new(.028f, -.072f, 0f);
        private static readonly Vector3 HandGrip = new(.01f, .01f, .012f);
        private RoomWalk walk;
        private Canvas paperCanvas;
        private Vector3 originalPaperScale;
        private Vector3 doorstep;
        private Vector3 greeting;
        private Vector3 waiting;
        private Vector3 towardPlayer;
        private bool hasPortal;
        private bool hasCustomerSpace;
        private bool hasSofa;
        private static readonly Vector3 CustomerSpace = new(.66f, 1.8f, .66f);
        private static readonly Vector3 PortalSize = new(1.36f, 2.08f, .68f);
        private static readonly float[] PortalScales = { 1f, .82f, .70f };
        private static readonly float[] PortalAngles = { 0f, -45f, 45f, -90f, 90f, 180f };
        private Vector3 originalPortalScale;
        private float gameplayTime;
        private float GameplayDelta => board.IsPaused ? 0f : Time.deltaTime;
        private bool offerAvailable;
        private bool accepted;
        private bool portalOpen;
        private OrderResult? result;
        private float finishedTime;

        public bool CanAccept => offerAvailable && !accepted && !board.IsPaused;

        private void Awake()
        {
            board.EnableCustomers();
            board.OrderFinished += OnFinished;
            originalPaperScale = notePaper.localScale;
            originalPortalScale = portal.localScale;
            paperCanvas = paperAccept.GetComponentInParent<Canvas>(true);
            QuestTouchButton.Install(paperCanvas.gameObject);
            paperAccept.onClick.AddListener(AcceptOrder);
            paperCanvas.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            board.OrderFinished -= OnFinished;
            paperAccept.onClick.RemoveListener(AcceptOrder);
        }

        private IEnumerator Start()
        {
            walk = new RoomWalk(room.Floor);
            PositionServices();
            paperCanvas.worldCamera = room.View;
            yield return null;
            while (true)
            {
                yield return RunOrder();
                if (board.CurrentPhase == GrayboxOrderBoard.Phase.SessionFinished)
                {
                    yield return new WaitUntil(() => board.CurrentPhase == GrayboxOrderBoard.Phase.AwaitingStart);
                }
            }
        }

        private void PositionServices()
        {
            Vector3 eye = room.View.transform.position;
            Vector3 forward = furniture.HorizontalForward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Quaternion facing = Quaternion.LookRotation(-forward);
            towardPlayer = -forward;
            Vector3 preferred = eye + forward * 2.45f - right * .85f;
            Vector3 greetingTarget = eye + forward * 1.15f - right * .38f;
            hasPortal = TryFitPortal(preferred, facing, requireDoorstep: true);
            if (hasPortal)
            {
                if (!walk.FindSpace(greetingTarget, CustomerSpace, facing, out greeting,
                        allowed: point => walk.SegmentIsClear(doorstep, point)))
                    greeting = doorstep;
                hasCustomerSpace = true;
            }
            else
            {
                // In a narrow room the portal and the customer can use separate free areas.
                hasPortal = TryFitPortal(preferred, facing, requireDoorstep: false);
                hasCustomerSpace = walk.FindSpace(greetingTarget, CustomerSpace, facing, out greeting);
                doorstep = greeting;
            }
            Vector3 basePoint = hasPortal ? portal.position : greeting;

            Vector3 side = facing * Vector3.right;
            Vector3 seatTarget = basePoint + side * 1.30f + towardPlayer * .17f;
            Vector3 seat = default;
            hasSofa = hasCustomerSpace && walk.FindSpace(seatTarget, new Vector3(1.22f, .91f, .68f), facing, out seat, 1f);
            waiting = doorstep;
            if (hasSofa)
            {
                Vector3 seatFront = seat + towardPlayer * .60f;
                hasSofa = Vector3.Distance(seat, basePoint) >= 1.08f &&
                    walk.TryRoute(greeting, seatFront, waypoints);
                if (hasSofa)
                {
                    sofa.SetPositionAndRotation(seat, facing);
                    waiting = seatFront;
                }
            }
            sofa.gameObject.SetActive(hasSofa);
        }

        private bool TryFitPortal(Vector3 preferred, Quaternion facing, bool requireDoorstep)
        {
            foreach (float scale in PortalScales)
            {
                Vector3 size = PortalSize * scale;
                foreach (float angle in PortalAngles)
                {
                    Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.up) * facing;
                    Vector3 entryOffset = rotation * Vector3.forward * (size.z * .5f + .61f);
                    if (!walk.FindSpace(preferred, size, rotation, out Vector3 position,
                            allowed: requireDoorstep
                                ? point => walk.SegmentIsClear(point + entryOffset, point + entryOffset)
                                : null))
                        continue;

                    portal.SetPositionAndRotation(position, rotation);
                    portal.localScale = originalPortalScale * scale;
                    walk.ReservePortal(portal, new Vector2(size.x, size.z) * .5f);
                    doorstep = position + entryOffset;
                    return true;
                }
            }
            return false;
        }

        private void Update()
        {
            gameplayTime += GameplayDelta;
            customer.SetPaused(board.IsPaused);
            if (portalMotion != null) portalMotion.SetPaused(board.IsPaused);
        }

        private IEnumerator WaitForGameplaySeconds(float duration)
        {
            float end = gameplayTime + duration;
            while (gameplayTime < end || board.IsPaused) yield return null;
        }

        private IEnumerator RunOrder()
        {
            result = null;
            accepted = false;
            if (hasPortal && !portalOpen) yield return SetPortal(true);
            if (!hasCustomerSpace)
            {
                yield return RunOrderOnBoard();
                yield break;
            }
            int variant = board.CurrentOrder.Number - 1;
            var voice = variant switch
            {
                0 => GameSounds.CustomerVoice.Male,
                1 => GameSounds.CustomerVoice.Female,
                _ => GameSounds.CustomerVoice.OlderMale
            };
            customer.SetCoat(Coats[variant % Coats.Length]);
            customer.SetVariant(variant);
            customer.transform.SetPositionAndRotation(doorstep, Quaternion.LookRotation(towardPlayer));
            customer.gameObject.SetActive(true);
            AttachPaperToHand();
            notePaper.gameObject.SetActive(true);
            float arrival = customer.SetPose(CustomerAvatar.Pose.Arrive);
            yield return WaitForGameplaySeconds(Mathf.Clamp(arrival, .5f, 1.7f));
            yield return MoveCustomer(greeting, motion: CustomerAvatar.Pose.WalkWithOrder);
            yield return TurnTowards(room.View.transform.position);
            float speech = customer.SetPose(CustomerAvatar.Pose.Talk);
            GameSounds.Greet(voice, customer.transform.position + Vector3.up * 1.4f);
            yield return WaitForGameplaySeconds(Mathf.Clamp(speech, .75f, 2.8f));
            customer.SetPose(CustomerAvatar.Pose.Offer);
            offerAvailable = true;
            paperCanvas.gameObject.SetActive(true);
            board.SetOrderHandoff(AcceptOrder);
            yield return new WaitUntil(() => accepted && !board.IsPaused);
            offerAvailable = false;
            GameSounds.Play(GameSounds.Cue.Paper);
            float handoff = customer.SetPose(CustomerAvatar.Pose.Give);
            yield return TransferNote(Mathf.Clamp(handoff, .5f, 1.4f));
            board.DeliverOrder();
            GameSounds.Play(GameSounds.Cue.Pin);

            yield return MoveCustomer(waiting, motion: hasSofa ? CustomerAvatar.Pose.ToSofa : CustomerAvatar.Pose.ToStandby);
            Vector3 seatedPosition = waiting - towardPlayer * .45f;
            bool atSofa = hasSofa && Vector3.Distance(customer.transform.position, waiting) < .07f &&
                walk.SegmentIsClear(customer.transform.position, seatedPosition);
            yield return TurnTowards(customer.transform.position + towardPlayer);
            if (atSofa)
            {
                customer.transform.position = seatedPosition;
                float sit = customer.SetPose(CustomerAvatar.Pose.SitDown);
                yield return WaitForGameplaySeconds(Mathf.Clamp(sit, .25f, .8f));
            }

            yield return WaitForResult(atSofa);
            if (atSofa)
            {
                customer.SetPose(CustomerAvatar.Pose.Rise);
                yield return WaitForGameplaySeconds(.35f);
                customer.transform.position = waiting;
            }
            yield return ReviewAndDepart(result.Value, atSofa, voice);
        }

        private IEnumerator RunOrderOnBoard()
        {
            offerAvailable = true;
            board.SetOrderHandoff(AcceptOrder);
            yield return new WaitUntil(() => accepted && !board.IsPaused);
            offerAvailable = false;
            board.DeliverOrder();
            yield return new WaitUntil(() => result.HasValue && !board.IsPaused);
            board.PresentResult();
            yield return WaitForGameplaySeconds(1.2f);
            if (portalOpen && board.Results.Count == board.TotalOrders) yield return SetPortal(false);
            board.TryAdvanceOrder();
        }

        private IEnumerator WaitForResult(bool seated)
        {
            var idle = seated ? CustomerAvatar.Pose.Sit : CustomerAvatar.Pose.Idle;
            var look = seated ? CustomerAvatar.Pose.SeatedLook : CustomerAvatar.Pose.StandingLook;
            customer.SetPose(idle);
            float nextLook = gameplayTime + 5f;
            float resumeIdle = float.PositiveInfinity;
            while (!result.HasValue)
            {
                if (gameplayTime >= nextLook)
                {
                    resumeIdle = gameplayTime + Mathf.Clamp(customer.SetPose(look), .3f, 3f);
                    nextLook = resumeIdle + 6f;
                }
                else if (gameplayTime >= resumeIdle)
                {
                    customer.SetPose(idle);
                    resumeIdle = float.PositiveInfinity;
                }
                yield return null;
            }
        }

        private void LateUpdate()
        {
            if (!CanAccept || room.View == null) return;
            Vector3 grip = customer.RightHand.TransformPoint(HandGrip);
            Vector3 horizontal = Vector3.ProjectOnPlane(customer.transform.forward, Vector3.up);
            if (horizontal.sqrMagnitude < .0001f) return;
            Quaternion facing = Quaternion.LookRotation(horizontal.normalized, Vector3.up);
            Vector3 gripOffset = Vector3.Scale(PaperGrip, notePaper.lossyScale);
            notePaper.SetPositionAndRotation(grip - facing * gripOffset, facing);
        }

        public void AcceptOrder()
        {
            if (!CanAccept) return;
            accepted = true;
            paperCanvas.gameObject.SetActive(false);
            board.BeginNoteTransfer();
        }

        private void OnFinished(OrderResult value)
        {
            result = value;
            finishedTime = gameplayTime;
        }

        private IEnumerator ReviewAndDepart(OrderResult value, bool fromSofa, GameSounds.CustomerVoice voice)
        {
            // Evaluation uses the order data. These movements only present the result.
            Physics.SyncTransforms();
            Vector3 subject = furniture.FurnitureRoot.childCount > 0
                ? furniture.FurnitureRoot.GetChild(0).position : greeting;
            if (walk.FindSpace(subject + towardPlayer * .76f, new Vector3(.51f, 1.68f, .51f),
                    Quaternion.identity, out Vector3 position, 1.4f))
                yield return MoveCustomer(position, gameplayTime + 4f,
                    fromSofa ? CustomerAvatar.Pose.ToInterior : CustomerAvatar.Pose.FromStandby);
            yield return TurnTowards(subject);
            customer.SetPose(CustomerAvatar.Pose.Inspect);
            yield return WaitForGameplaySeconds(1.15f);
            yield return TurnTowards(room.View.transform.position);
            customer.SetPose(CustomerAvatar.Pose.React, value.Reaction);
            GameSounds.React(value.Reaction, voice, customer.transform.position + Vector3.up * 1.4f);
            yield return WaitForGameplaySeconds(2f);
            yield return new WaitUntil(() => !board.IsPaused);
            board.PresentResult();
            float departureDeadline = gameplayTime + 5f;
            yield return MoveCustomer(doorstep, departureDeadline, CustomerAvatar.Pose.ToPortal);
            if (hasPortal) yield return TurnTowards(portal.position, departureDeadline);
            customer.SetPose(CustomerAvatar.Pose.Depart);
            yield return WaitForGameplaySeconds(.35f);
            customer.gameObject.SetActive(false);

            bool last = board.Results.Count == board.TotalOrders;
            if (last)
            {
                while (gameplayTime - finishedTime < 5f) yield return null;
                if (portalOpen) yield return SetPortal(false);
            }
            else
                yield return WaitForGameplaySeconds(.7f);

            yield return new WaitUntil(() => !board.IsPaused);
            board.TryAdvanceOrder();
        }

        private IEnumerator MoveCustomer(Vector3 target, float deadline = float.PositiveInfinity,
            CustomerAvatar.Pose motion = CustomerAvatar.Pose.Walk)
        {
            Physics.SyncTransforms();
            if (!walk.TryRoute(customer.transform.position, target, waypoints)) yield break;

            bool walking = false;
            foreach (var waypoint in waypoints)
            {
                if (Vector3.Distance(customer.transform.position, waypoint) <= .015f) continue;
                if (Mathf.Abs(AngleTo(waypoint)) >= 60f)
                {
                    yield return TurnTowards(waypoint, deadline);
                    walking = false;
                }
                else Face(waypoint);
                if (!walking)
                {
                    customer.SetPose(motion);
                    walking = true;
                }
                while (Vector3.Distance(customer.transform.position, waypoint) > .015f)
                {
                    var current = customer.transform.position;
                    var next = Vector3.MoveTowards(current, waypoint, .88f * GameplayDelta);
                    if (gameplayTime >= deadline || (GameplayDelta > 0f && !walk.SegmentIsClear(current, next)))
                    {
                        customer.SetPose(CustomerAvatar.Pose.Idle);
                        yield break;
                    }
                    customer.transform.position = next;
                    yield return null;
                }
            }
            customer.SetPose(CustomerAvatar.Pose.Idle);
        }

        private float AngleTo(Vector3 target)
        {
            Vector3 direction = Vector3.ProjectOnPlane(target - customer.transform.position, Vector3.up);
            return Vector3.SignedAngle(customer.transform.forward, direction, Vector3.up);
        }

        private IEnumerator TurnTowards(Vector3 target, float deadline = float.PositiveInfinity)
        {
            float angle = AngleTo(target);
            if (Mathf.Abs(angle) >= 55f && gameplayTime < deadline)
            {
                var start = customer.transform.rotation;
                var end = Quaternion.AngleAxis(angle, Vector3.up) * start;
                float duration = Mathf.Clamp(customer.SetPose(angle < 0f ? CustomerAvatar.Pose.TurnLeft :
                    CustomerAvatar.Pose.TurnRight), .18f, .55f);
                for (float elapsed = 0f; elapsed < duration && gameplayTime < deadline; elapsed += GameplayDelta)
                {
                    customer.transform.rotation = Quaternion.Slerp(start, end,
                        Mathf.SmoothStep(0f, 1f, elapsed / duration));
                    yield return null;
                }
            }
            Face(target);
        }

        private void Face(Vector3 target)
        {
            Vector3 heading = Vector3.ProjectOnPlane(target - customer.transform.position, Vector3.up);
            if (heading.sqrMagnitude > .0001f)
                customer.transform.rotation = Quaternion.LookRotation(heading);
        }

        private IEnumerator TransferNote(float duration)
        {
            notePaper.SetParent(transform, true);
            Vector3 from = notePaper.position;
            Quaternion rotation = notePaper.rotation;
#if UNITY_EDITOR
            Vector3 to = room.View.transform.position + room.View.transform.forward * .9f +
                room.View.transform.right * .37f;
#else
            Transform target = board.CurrentNoteTarget;
            Vector3 to = target.position - target.forward * .012f;
#endif
            for (float progress = 0f; progress < 1f; progress += GameplayDelta / duration)
            {
                notePaper.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress)) +
                    Vector3.up * (.23f * Mathf.Sin(progress * Mathf.PI));
                notePaper.rotation = Quaternion.Slerp(rotation, room.View.transform.rotation, progress);
                yield return null;
            }
            notePaper.gameObject.SetActive(false);
            AttachPaperToHand();
        }

        private void AttachPaperToHand()
        {
            notePaper.SetParent(customer.RightHand, false);
            notePaper.localScale = originalPaperScale;
            notePaper.localRotation = Quaternion.identity;
            notePaper.localPosition = HandGrip - Vector3.Scale(PaperGrip, notePaper.localScale);
        }

        private IEnumerator SetPortal(bool open)
        {
            portal.gameObject.SetActive(true);
            GameSounds.PlayAt(open ? GameSounds.Cue.PortalOpen : GameSounds.Cue.PortalClose, portal.position + Vector3.up);
            if (portalMotion != null)
            {
                float duration = portalMotion.PlayNumber(open ? 1 : 3);
                yield return WaitForGameplaySeconds(duration);
                if (open) portalMotion.PlayNumber(2, true);
                portalOpen = open;
                portal.gameObject.SetActive(open);
                yield break;
            }

            for (float elapsed = 0f; elapsed < .7f; elapsed += GameplayDelta)
            {
                float amount = Mathf.SmoothStep(0f, 1f, elapsed / .7f);
                portalGate.localScale = Vector3.one * Mathf.Max(.001f, open ? amount : 1f - amount);
                yield return null;
            }
            portalOpen = open;
            portalGate.localScale = Vector3.one;
            portal.gameObject.SetActive(open);
        }
    }
}