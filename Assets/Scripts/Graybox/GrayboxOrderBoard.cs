using System;
using System.Collections;
using System.Collections.Generic;
using ReDesign.Orders;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace ReDesign.Graybox
{
    public sealed class GrayboxOrderBoard : MonoBehaviour
    {
        public enum Phase
        {
            AwaitingStart,
            Active,
            Paused,
            ResumeCountdown,
            Finished,
            SessionFinished
        }

        private const int ResumeDurationSeconds = 3;

        [SerializeField] private GrayboxFurnitureCatalog catalog;
        [SerializeField] private Text orderTitle;
        [SerializeField] private Text styleName;
        [SerializeField] private Text quantity;
        [SerializeField] private Button actionButton;
        [SerializeField] private Text actionLabel;
        [SerializeField] private Button clockButton;
        [SerializeField] private Text clockTime;
        [SerializeField] private Text clockAction;
        [SerializeField] private GameObject pauseOverlay;
        [SerializeField] private GameObject pauseMenu;
        [SerializeField] private Text pauseTime;
        [SerializeField] private Button continueButton;
        [SerializeField] private GameObject countdownPanel;
        [SerializeField] private Text countdownLabel;
        [SerializeField] private RectTransform orderPanel;
        [SerializeField] private Text boardHeading;
        [SerializeField] private RectTransform placedPanel;
        [SerializeField] private Text resultDetails;
        [SerializeField] private GameObject historyPanel;
        [SerializeField] private Transform historyContent;
        [SerializeField] private GameObject historyNoteTemplate;
        [SerializeField] private GameObject summaryPanel;
        [FormerlySerializedAs("summaryOrders")]
        [SerializeField] private Text[] orderNotes;
        [SerializeField] private Text sessionPoints;
        [SerializeField] private Text bestPoints;
        [SerializeField] private Text newRecord;
        [SerializeField] private Button replayButton;

        private const float ExpandedResultHeight = 94f;
        private const float ExpandedSummaryHeight = 96f;
        private readonly List<OrderResult> results = new();
        private int currentOrderIndex;
        private float orderBottom;
        private float placedTop;
        private double retainedSeconds = OrderSession.DurationSeconds;
        private double activeDeadline;
        private double resumeDeadline;
        private Phase phaseBeforePause;
        private int displayedSeconds = -1;
        private int displayedResumeStep = -1;

        private Phase? lastMotionPhase;
        private bool customersEnabled;
        private bool orderDelivered = true;
        private bool noteInTransfer;
        private bool resultPresented = true;
        public event Action<OrderResult> OrderFinished;
        public event Action<bool> SessionResultsVisibilityChanged;

        public OrderSession.Order CurrentOrder => catalog.Session.Orders[currentOrderIndex];
        public Phase CurrentPhase { get; private set; }
        public IReadOnlyList<OrderResult> Results => results;
        public int TotalOrders => catalog.Session.Orders.Count;
        public bool IsPaused => CurrentPhase is Phase.Paused or Phase.ResumeCountdown;
        public double RemainingSeconds => GetRemainingSeconds(Time.unscaledTimeAsDouble);
        public Transform CurrentNoteTarget => HasOrderNotes ? orderNotes[currentOrderIndex].transform.parent : orderPanel;
        private bool HasOrderNotes => orderNotes != null && orderNotes.Length > 0;

        private void Start()
        {
            catalog.PlacedCountChanged += OnFurnitureChanged;
            actionButton.onClick.AddListener(OnActionPressed);
            clockButton.onClick.AddListener(OnClockPressed);
            continueButton.onClick.AddListener(OnContinuePressed);
            replayButton.onClick.AddListener(OnReplayPressed);
            orderBottom = orderPanel.offsetMin.y;
            placedTop = placedPanel.offsetMax.y;
            ShowCurrentOrder();
            UpdateAvailability(Time.unscaledTimeAsDouble);
        }

        private void Update() => AdvanceAt(Time.unscaledTimeAsDouble);

        private void OnDestroy()
        {
            if (catalog != null)
                catalog.PlacedCountChanged -= OnFurnitureChanged;
        }

        public void EnableCustomers()
        {
            customersEnabled = true;
            orderDelivered = false;
        }

        public void BeginNoteTransfer()
        {
            if (CurrentPhase != Phase.AwaitingStart) return;
            noteInTransfer = true;
            SetOrderHandoff(null);
            InterfaceMotion.Emit(orderPanel.gameObject, 2);
        }

        public void DeliverOrder()
        {
            if (CurrentPhase != Phase.AwaitingStart) return;
            noteInTransfer = false;
            orderDelivered = true;
            InterfaceMotion.Emit(orderPanel.gameObject, 3);
            UpdateAvailability(Time.unscaledTimeAsDouble);
        }

        public void PresentResult()
        {
            if (CurrentPhase != Phase.Finished) return;
            resultPresented = true;
            InterfaceMotion.Emit(orderPanel.gameObject, 9);
            UpdateAvailability(Time.unscaledTimeAsDouble);
        }

        public Action AcceptOrderFromBoard { get; private set; }

        public void SetOrderHandoff(Action action)
        {
            AcceptOrderFromBoard = action;
            UpdateAvailability(Time.unscaledTimeAsDouble);
        }

        public bool TryStartOrder()
        {
            if (CurrentPhase != Phase.AwaitingStart || !orderDelivered)
                return false;

            double now = Time.unscaledTimeAsDouble;
            StartClock(now);
            GameSounds.Play(GameSounds.Cue.StartOrder);
            return true;
        }

        public bool TryFinishOrder() => FinishAt(Time.unscaledTimeAsDouble);

        public bool TryPauseOrder()
        {
            if (IsPaused || CurrentPhase == Phase.SessionFinished)
                return false;

            double now = Time.unscaledTimeAsDouble;
            if (CurrentPhase == Phase.Active)
            {
                retainedSeconds = GetRemainingSeconds(now);
                if (retainedSeconds <= 0d) FinishAt(now);
            }
            phaseBeforePause = CurrentPhase;
            CurrentPhase = Phase.Paused;
            UpdateAvailability(now);
            return true;
        }

        public bool TryResumeOrder()
        {
            if (CurrentPhase != Phase.Paused)
                return false;

            double now = Time.unscaledTimeAsDouble;
            if (phaseBeforePause != Phase.Active)
            {
                CurrentPhase = phaseBeforePause;
                UpdateAvailability(now);
                return true;
            }

            resumeDeadline = now + ResumeDurationSeconds;
            displayedResumeStep = -1;
            CurrentPhase = Phase.ResumeCountdown;
            InterfaceMotion.Emit(pauseOverlay, 3);
            UpdateAvailability(now);
            return true;
        }

        public bool TryAdvanceOrder()
        {
            if (CurrentPhase != Phase.Finished || !resultPresented)
                return false;

            bool hasNext = currentOrderIndex + 1 < catalog.Session.Orders.Count;
            CurrentPhase = hasNext ? Phase.AwaitingStart : Phase.SessionFinished;
            if (hasNext)
            {
                if (!HasOrderNotes) ArchiveResult(results[currentOrderIndex]);
                currentOrderIndex++;
                orderDelivered = !customersEnabled;
                retainedSeconds = OrderSession.DurationSeconds;
                ShowCurrentOrder();
            }

            catalog.ClearOrderFurniture();
            if (!hasNext && newRecord.gameObject.activeSelf) GameSounds.Play(GameSounds.Cue.Record);
            UpdateAvailability(Time.unscaledTimeAsDouble);
            if (!hasNext) SessionResultsVisibilityChanged?.Invoke(true);
            return true;
        }

        public bool TryRestartSession()
        {
            if (CurrentPhase != Phase.SessionFinished)
                return false;

            CurrentPhase = Phase.AwaitingStart;
            currentOrderIndex = 0;
            orderDelivered = !customersEnabled;
            noteInTransfer = false;
            AcceptOrderFromBoard = null;
            retainedSeconds = OrderSession.DurationSeconds;
            activeDeadline = 0d;
            resumeDeadline = 0d;
            results.Clear();
            if (!HasOrderNotes) ClearHistory();
            SessionResultsVisibilityChanged?.Invoke(false);
            catalog.SetAvailability(true, false);
            catalog.BeginNewSession();
            ShowCurrentOrder();
            UpdateAvailability(Time.unscaledTimeAsDouble);
            return true;
        }

        private void StartClock(double now)
        {
            activeDeadline = now + retainedSeconds;
            CurrentPhase = Phase.Active;
            UpdateAvailability(now);
        }

        private void AdvanceAt(double now)
        {
            if (CurrentPhase == Phase.Active && now >= activeDeadline)
                FinishAt(now);
            else if (CurrentPhase == Phase.ResumeCountdown && now >= resumeDeadline)
                StartClock(now);
            else if (CurrentPhase == Phase.Active || CurrentPhase == Phase.ResumeCountdown)
                UpdateTimeLabels(now);
        }

        private bool FinishAt(double now)
        {
            if (CurrentPhase != Phase.Active)
                return false;

            retainedSeconds = GetRemainingSeconds(now);
            if (retainedSeconds <= 0d) GameSounds.Play(GameSounds.Cue.Timeout);
            var order = CurrentOrder;
            var result = OrderScoring.Evaluate(order, catalog.PlacedCount,
                catalog.CountForStyle(order.RequiredStyle), retainedSeconds);
            results.Add(result);
            resultPresented = !customersEnabled;
            CurrentPhase = Phase.Finished;
            if (!HasOrderNotes) resultDetails.text = FormatResult(result);
            if (results.Count == catalog.Session.Orders.Count)
                PrepareSessionSummary();
            UpdateAvailability(now);
            OrderFinished?.Invoke(result);
            return true;
        }

        private double GetRemainingSeconds(double now) =>
            CurrentPhase == Phase.Active ? Math.Clamp(activeDeadline - now, 0d, retainedSeconds) : retainedSeconds;

        private void OnActionPressed()
        {
            if (CurrentPhase == Phase.AwaitingStart && !orderDelivered)
                AcceptOrderFromBoard?.Invoke();
            else if (CurrentPhase == Phase.AwaitingStart)
                TryStartOrder();
            else if (CurrentPhase == Phase.Active)
                TryFinishOrder();
            else if (CurrentPhase == Phase.Finished)
                TryAdvanceOrder();
        }

        private void OnClockPressed() => TryPauseOrder();

        private void OnContinuePressed() => TryResumeOrder();

        private void OnReplayPressed()
        {
            if (CurrentPhase != Phase.SessionFinished || !replayButton.interactable) return;
            replayButton.interactable = false;
            InterfaceMotion.Emit(summaryPanel, 9);
            StartCoroutine(RestartAfterFeedback());
        }

        private IEnumerator RestartAfterFeedback()
        {
            yield return new WaitForSecondsRealtime(.18f);
            TryRestartSession();
        }

        private void UpdateAvailability(double now)
        {
            bool isActive = CurrentPhase == Phase.Active;
            bool waiting = CurrentPhase == Phase.AwaitingStart;
            bool paused = CurrentPhase == Phase.Paused;
            bool resuming = CurrentPhase == Phase.ResumeCountdown;
            bool finished = CurrentPhase == Phase.Finished;
            bool sessionFinished = CurrentPhase == Phase.SessionFinished;
            catalog.SetAvailability(waiting || isActive, isActive, IsPaused);

            actionLabel.text = CurrentPhase switch
            {
                Phase.AwaitingStart when !orderDelivered => AcceptOrderFromBoard != null ? "Принять" : "Принимаем…",
                Phase.AwaitingStart => "Начать",
                Phase.Finished => currentOrderIndex + 1 < catalog.Session.Orders.Count
                    ? "Следующий заказ" : "Итоги игры",
                _ => "Завершить"
            };
            actionButton.interactable = (waiting && (orderDelivered || AcceptOrderFromBoard != null)) ||
                isActive || (!customersEnabled && finished);
            bool showAction = !IsPaused && !sessionFinished && (!finished || !customersEnabled);
            if (HasOrderNotes)
            {
                actionButton.gameObject.SetActive(showAction && (!waiting || orderDelivered || AcceptOrderFromBoard != null));
                boardHeading.text = sessionFinished ? "Итоги игры" : "Доска заказов";
            }
            else
            {
                actionButton.gameObject.SetActive(showAction);
                styleName.gameObject.SetActive(!sessionFinished && (!waiting || orderDelivered));
                quantity.gameObject.SetActive(!finished && !sessionFinished && (!waiting || orderDelivered));
                resultDetails.gameObject.SetActive(finished && resultPresented);
            }
            summaryPanel.SetActive(sessionFinished);
            var priorMotionPhase = lastMotionPhase;
            if (CurrentPhase != lastMotionPhase)
            {
                lastMotionPhase = CurrentPhase;
                InterfaceMotion.Emit(orderPanel.gameObject,
                    isActive ? 4 : finished ? 8 : sessionFinished ? 12 : 11);
                var timer = clockButton.GetComponentInParent<InterfaceMotion>(true);
                if (timer != null)
                {
                    if (isActive) timer.Play(priorMotionPhase == Phase.ResumeCountdown ? 4 : 2);
                    else if (paused) timer.Play(3);
                    else if (finished && retainedSeconds <= 0d) timer.Play(7);
                    else if (!resuming && !sessionFinished) timer.Play(1);
                }
                if (sessionFinished)
                    InterfaceMotion.Emit(summaryPanel, newRecord.gameObject.activeSelf ? 7 : 6);
            }
            replayButton.interactable = sessionFinished;
            if (!HasOrderNotes)
            {
                float extraHeight = finished ? ExpandedResultHeight : sessionFinished ? ExpandedSummaryHeight : 0f;
                orderPanel.offsetMin = new Vector2(orderPanel.offsetMin.x, orderBottom - extraHeight);
                placedPanel.offsetMax = new Vector2(placedPanel.offsetMax.x, placedTop - extraHeight);
                if (sessionFinished) orderTitle.text = "Итоги игры";
            }
            placedPanel.gameObject.SetActive(!sessionFinished);
            clockButton.gameObject.SetActive(!sessionFinished);
            clockButton.interactable = !sessionFinished && !paused && !resuming;
            clockAction.text = CurrentPhase switch
            {
                Phase.Active => "Пауза",
                Phase.Paused => "На паузе",
                Phase.ResumeCountdown => "Продолжение",
                _ => "Время заказа"
            };

            pauseOverlay.SetActive(paused || resuming);
            pauseMenu.SetActive(paused);
            continueButton.interactable = paused;
            countdownPanel.SetActive(resuming);

            OnPlacedCountChanged(catalog.PlacedCount);
            UpdateTimeLabels(now);
        }

        private void UpdateTimeLabels(double now)
        {
            int remaining = (int)Math.Ceiling(GetRemainingSeconds(now));
            if (displayedSeconds != remaining)
            {
                displayedSeconds = remaining;
                clockTime.text = $"{remaining / 60}:{remaining % 60:00}";
                if (CurrentPhase == Phase.Active && remaining is 60 or 30 or 10 or 3 or 2 or 1)
                {
                    GameSounds.Play(GameSounds.Cue.TimeWarning);
                    clockButton.GetComponentInParent<InterfaceMotion>(true)?.Play(remaining is 60 or 30 ? 5 : 6);
                }
            }

            if (CurrentPhase == Phase.Paused)
                pauseTime.text = clockTime.text;
            else if (CurrentPhase == Phase.ResumeCountdown)
            {
                int step = Math.Clamp((int)Math.Ceiling(resumeDeadline - now), 1, ResumeDurationSeconds);
                if (displayedResumeStep != step)
                {
                    displayedResumeStep = step;
                    countdownLabel.text = step.ToString();
                    InterfaceMotion.Emit(countdownPanel, 4);
                    GameSounds.Play(GameSounds.Cue.Countdown);
                }
            }
        }

        private void ShowCurrentOrder()
        {
            if (HasOrderNotes) return;
            orderTitle.text = $"Заказ №{CurrentOrder.Number}";
            styleName.text = $"Стиль: {CurrentOrder.RequiredStyle.DisplayName}";
        }

        private void ArchiveResult(OrderResult result)
        {
            var note = Instantiate(historyNoteTemplate, historyContent);
            note.transform.Find("Title").GetComponent<Text>().text = $"Заказ №{result.Order.Number}";
            note.transform.Find("Style").GetComponent<Text>().text = result.Order.RequiredStyle.DisplayName;
            note.transform.Find("Details").GetComponent<Text>().text = FormatResult(result);
            note.SetActive(true);
            historyPanel.SetActive(true);
            InterfaceMotion.Emit(historyPanel, result.Order.Number + 1);
        }

        private void ClearHistory()
        {
            foreach (Transform child in historyContent)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            historyContent.GetComponentInParent<ScrollRect>(true).verticalNormalizedPosition = 1f;
            historyPanel.SetActive(false);
        }

        private void PrepareSessionSummary()
        {
            int total = 0;
            foreach (OrderResult result in results)
                total += result.TotalPoints;

            bool beatRecord = SessionRecord.TrySetBest(total);
            sessionPoints.text = $"Всего  {total}";
            bestPoints.text = $"Рекорд: {SessionRecord.BestScore}";
            newRecord.gameObject.SetActive(beatRecord);
        }

        private static string FormatResult(OrderResult result)
        {
            string reaction = result.Reaction switch
            {
                CustomerReaction.Angry => "Злость",
                CustomerReaction.Sad => "Грусть",
                CustomerReaction.Neutral => "Нейтральность",
                _ => "Радость"
            };
            string failure = result.Failure switch
            {
                OrderFailure.NoMatchingStyle => "\nНет предметов нужного стиля.",
                OrderFailure.ExcessItems => "\nПревышено допустимое количество.",
                OrderFailure.NoMatchingStyle | OrderFailure.ExcessItems => "\nНет нужного стиля. Слишком много предметов.",
                _ => result.TotalPoints == 0 ? "\nСлишком мало предметов." : string.Empty
            };
            int elapsed = (int)Math.Floor(result.ElapsedSeconds);
            return $"Нужно {result.Order.RequiredCount}  ·  Установлено {result.PlacedCount}\n" +
                $"В стиле {result.MatchingCount}  ·  Время {elapsed / 60}:{elapsed % 60:00}\n" +
                $"Очки {result.BasePoints}  ·  Бонус {result.SpeedBonus}\n" +
                $"Итого {result.TotalPoints}  ·  {reaction}" + failure;
        }

        private void OnFurnitureChanged(int placed)
        {
            OnPlacedCountChanged(placed);
            if (CurrentPhase == Phase.Active && placed > 0)
                InterfaceMotion.Emit(orderPanel.gameObject, placed >= CurrentOrder.RequiredCount ? 6 : 5);
        }

        private void OnPlacedCountChanged(int placed)
        {
            if (HasOrderNotes)
            {
                RefreshOrderNotes(placed);
                return;
            }

            quantity.text = CurrentPhase == Phase.AwaitingStart
                ? $"Нужно предметов: {CurrentOrder.RequiredCount}"
                : $"Установлено: {placed} / {CurrentOrder.RequiredCount}";
        }

        private void RefreshOrderNotes(int placed)
        {
            Phase visiblePhase = IsPaused ? phaseBeforePause : CurrentPhase;
            bool waiting = visiblePhase == Phase.AwaitingStart;
            bool showCurrent = !waiting || orderDelivered || noteInTransfer || AcceptOrderFromBoard != null;
            bool showCurrentResult = visiblePhase != Phase.Finished || resultPresented;
            for (int i = 0; i < orderNotes.Length; i++)
            {
                var note = orderNotes[i];
                bool current = i == currentOrderIndex;
                bool completed = i < results.Count && (!current || showCurrentResult);
                var paper = (RectTransform)note.transform.parent;
                paper.gameObject.SetActive(completed || (current && showCurrent));
                if (completed)
                    note.text = FormatOrderNote(results[i]);
                else if (current && showCurrent)
                    note.text = FormatCurrentNote(placed, visiblePhase);

                bool hasAction = current && actionButton.gameObject.activeSelf;
                if (hasAction && actionButton.transform.parent != paper)
                    actionButton.transform.SetParent(paper, false);
                note.rectTransform.offsetMin = new Vector2(7f, hasAction ? 34f : 8f);
            }
        }

        private string FormatCurrentNote(int placed, Phase visiblePhase)
        {
            string title = $"Заказ №{CurrentOrder.Number}";
            if (!orderDelivered)
                return title + (noteInTransfer ? "\nПринимаем заказ…" : "\nНовый заказ");

            string details = $"{title}\n{CurrentOrder.RequiredStyle.DisplayName}";
            if (visiblePhase == Phase.Finished)
                return details + "\nЗаказчик оценивает…";

            return details + $"\nУстановлено\n{placed} / {CurrentOrder.RequiredCount}";
        }

        private static string FormatOrderNote(OrderResult result)
        {
            int elapsed = (int)Math.Floor(result.ElapsedSeconds);
            return $"Заказ №{result.Order.Number}\n{result.Order.RequiredStyle.DisplayName}\n" +
                $"{result.PlacedCount} из {result.Order.RequiredCount}  ·  {elapsed / 60}:{elapsed % 60:00}\n" +
                $"{result.BasePoints} + {result.SpeedBonus}\n{result.TotalPoints} очков";
        }
    }
}
