using System;
using ReDesign.MixedReality;
using System.Collections.Generic;
using ReDesign.Furniture;
using ReDesign.Orders;
using UnityEngine;
using UnityEngine.UI;

namespace ReDesign.Graybox
{
    public sealed class GrayboxFurnitureCatalog : MonoBehaviour
    {
        [SerializeField] private StyleData[] styles;
        [SerializeField] private FurnitureSpawner spawner;
        [SerializeField] private FurnitureTablet tablet;
        [SerializeField] private Transform categoryList;
        [SerializeField] private Transform modelList;
        [SerializeField] private Transform placedList;
        [SerializeField] private Button categoryTemplate;
        [SerializeField] private Button modelTemplate;
        [SerializeField] private Button placedTemplate;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Text roomCount;
        [SerializeField] private Text emptyList;
        [SerializeField] private Text status;
        [SerializeField] private Button nextSpread;
        [SerializeField] private Button previousSpread;
        [SerializeField] private GridLayoutGroup bookGrid;
        [SerializeField] private Text spreadIndicator;
        [SerializeField] private Text bookStyleTitle;
        [SerializeField] private Sprite selectedCategorySprite;

        private const int FirstSpreadItems = 5;
        private StyleData activeStyle;
        private bool secondSpread;

        private readonly FurnitureInventory inventory = new();
        private readonly Dictionary<FurnitureData, Button> cards = new();
        private readonly Dictionary<Guid, Button> rows = new();
        private static readonly Color32 ActiveCategoryColor = new(22, 111, 110, 255);
        private FurnitureInventory.Entry selected;
        private readonly List<Button> categories = new();
        private readonly System.Random random = new();
        private Button activeCategory;
        private bool canBrowse = true;
        private bool canEdit;

        public OrderSession Session { get; private set; }
        public int PlacedCount => inventory.Count;
        public event Action<int> PlacedCountChanged;

        private void Awake()
        {
            Session = OrderSession.Generate(styles, random);
        }

        private void Start()
        {
            deleteButton.onClick.AddListener(DeleteSelected);
            if (nextSpread != null) nextSpread.onClick.AddListener(() => SelectSpread(true));
            if (previousSpread != null) previousSpread.onClick.AddListener(() => SelectSpread(false));
            BuildCategories();
        }

        public void BeginNewSession()
        {
            Session = OrderSession.Generate(styles, random);
            ClearOrderFurniture();

            foreach (Button category in categories)
            {
                category.gameObject.SetActive(false);
                Destroy(category.gameObject);
            }
            categories.Clear();
            activeCategory = null;
            activeStyle = null;
            secondSpread = false;
            BuildCategories();
        }

        private void BuildCategories()
        {
            if (bookGrid != null) categoryList.gameObject.SetActive(true);
            Button first = null;
            foreach (StyleData style in Session.CatalogStyles)
            {
                Button button = Instantiate(categoryTemplate, categoryList);
                QuestTouchButton.Install(button.gameObject);
                button.GetComponentInChildren<Text>(true).text = $"Стиль {categories.Count + 1}";
                button.onClick.AddListener(() => ShowStyle(style, button));
                if (first == null)
                    first = button;
                button.interactable = canBrowse;
                button.gameObject.SetActive(true);
                categories.Add(button);
            }

            ShowStyle(Session.CatalogStyles[0], first);
        }

        public void SetAvailability(bool browseCatalog, bool editFurniture, bool paused = false)
        {
            spawner.IsPaused = paused;
            canBrowse = browseCatalog;
            canEdit = browseCatalog && editFurniture;
            foreach (Button category in categories)
                category.interactable = canBrowse;
            foreach (Button row in rows.Values)
                row.interactable = canEdit;

            var categoryScroll = categoryList.GetComponentInParent<ScrollRect>(true);
            if (categoryScroll != null) categoryScroll.enabled = canBrowse;
            var modelScroll = modelList.GetComponentInParent<ScrollRect>(true);
            if (modelScroll != null) modelScroll.enabled = canBrowse;
            if (nextSpread != null) nextSpread.interactable = canBrowse;
            if (previousSpread != null) previousSpread.interactable = canBrowse;
            status.transform.parent.gameObject.SetActive(canEdit);
            tablet.SetEditingEnabled(canEdit);
            RefreshCounters();
        }

        private void ShowStyle(StyleData style, Button category)
        {
            if (!canBrowse || activeCategory == category)
                return;
            if (activeCategory != null)
                StyleCategory(activeCategory, false);

            activeCategory = category;
            StyleCategory(activeCategory, true);
            activeStyle = style;
            secondSpread = false;
            ShowSpread();
            if (bookGrid != null) InterfaceMotion.Emit(bookGrid.transform.parent.gameObject, 2);
        }

        private void StyleCategory(Button category, bool active)
        {
            category.targetGraphic.color = active && selectedCategorySprite == null
                ? ActiveCategoryColor
                : categoryTemplate.targetGraphic.color;
            if (selectedCategorySprite == null || category.targetGraphic is not Image image ||
                categoryTemplate.targetGraphic is not Image templateImage)
                return;
            image.sprite = active ? selectedCategorySprite : templateImage.sprite;
            category.GetComponentInChildren<Text>().color = active
                ? new Color32(255, 247, 224, 255)
                : new Color32(22, 75, 88, 255);
        }

        private void SelectSpread(bool next)
        {
            if (!canBrowse || activeStyle == null || secondSpread == next) return;
            secondSpread = next;
            ShowSpread();
        }

        private void ShowSpread()
        {
            bool book = bookGrid != null;
            if (book)
            {
                categoryList.gameObject.SetActive(!secondSpread);
                nextSpread.gameObject.SetActive(!secondSpread && activeStyle.Models.Count > FirstSpreadItems);
                previousSpread.gameObject.SetActive(secondSpread);
                spreadIndicator.text = secondSpread ? "2 / 2" : "1 / 2";
                if (bookStyleTitle != null)
                {
                    bookStyleTitle.text = activeCategory.GetComponentInChildren<Text>().text;
                    bookStyleTitle.rectTransform.anchoredPosition = new Vector2(secondSpread ? 145f : 139f, 151f);
                }
                var gridRect = (RectTransform)modelList;
                gridRect.anchoredPosition = new Vector2(secondSpread ? 0f : 139f, 0f);
                gridRect.sizeDelta = new Vector2(secondSpread ? 536f : 260f, 274f);
                bookGrid.constraintCount = secondSpread ? 4 : 2;
            }

            foreach (Button card in cards.Values)
            {
                card.gameObject.SetActive(false);
                Destroy(card.gameObject);
            }
            cards.Clear();

            int from = book && secondSpread ? FirstSpreadItems : 0;
            int to = book && !secondSpread ? Mathf.Min(FirstSpreadItems, activeStyle.Models.Count) : activeStyle.Models.Count;
            for (int i = from; i < to; i++)
            {
                var model = activeStyle.Models[i];
                Button card = Instantiate(modelTemplate, modelList);
                QuestTouchButton.Install(card.gameObject);
                var preview = card.transform.Find("Preview").GetComponent<Image>();
                preview.sprite = model.Preview;
                preview.color = model.Preview != null ? Color.white : activeStyle.PreviewColor;
                card.transform.Find("Label").GetComponent<Text>().text = model.DisplayName;
                card.onClick.AddListener(() => Spawn(model));
                card.gameObject.SetActive(true);
                cards.Add(model, card);
            }

            RefreshCounters();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)modelList);
            var scroll = modelList.GetComponentInParent<ScrollRect>(true);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        private void Spawn(FurnitureData model)
        {
            if (!canEdit)
                return;

            FurnitureInventory.PlacementResult result = inventory.TryAdd(model, spawner.TryPlace, out FurnitureInventory.Entry entry);
            switch (result)
            {
                case FurnitureInventory.PlacementResult.ModelLimitReached:
                    GameSounds.Play(GameSounds.Cue.Blocked);
                    status.text = "Лимит этой модели — 3.";
                    if (bookGrid != null) InterfaceMotion.Emit(bookGrid.transform.parent.gameObject, 6);
                    return;
                case FurnitureInventory.PlacementResult.RoomLimitReached:
                    GameSounds.Play(GameSounds.Cue.Blocked);
                    status.text = $"Лимит предметов в комнате — {FurnitureInventory.RoomLimit}.";
                    var saturated = placedList.GetComponentInParent<InterfaceMotion>();
                    if (saturated != null) saturated.Play(6);
                    return;
                case FurnitureInventory.PlacementResult.NoValidPosition:
                    GameSounds.Play(GameSounds.Cue.Blocked);
                    status.text = "Нет свободного места для предмета.";
                    InterfaceMotion.Emit(status.transform.parent.gameObject, 6);
                    return;
            }

            Button row = Instantiate(placedTemplate, placedList);
            QuestTouchButton.Install(row.gameObject);
            row.GetComponentInChildren<Text>().text = entry.Label;
            row.onClick.AddListener(() => Select(entry));
            row.gameObject.SetActive(true);
            rows.Add(entry.Id, row);
            Select(entry);
            GameSounds.PlayAt(GameSounds.Cue.Place, entry.Object.transform.position);
            status.text = $"Установлено: {entry.Label}.";
            if (bookGrid != null) InterfaceMotion.Emit(bookGrid.transform.parent.gameObject, inventory.CountFor(model) switch { 2 => 4, 3 => 5, _ => 3 });
            var added = placedList.GetComponentInParent<InterfaceMotion>();
            if (added != null) added.Play(inventory.Count == 1 ? 2 : 3);
            RefreshCounters();
            PlacedCountChanged?.Invoke(PlacedCount);
        }

        private void Select(FurnitureInventory.Entry entry)
        {
            if (!canEdit)
                return;

            if (selected != null)
                rows[selected.Id].targetGraphic.color = placedTemplate.targetGraphic.color;
            selected = entry;
            rows[entry.Id].targetGraphic.color = new Color32(22, 111, 110, 255);
            tablet.Show(entry);
            deleteButton.interactable = true;
            var focused = placedList.GetComponentInParent<InterfaceMotion>();
            if (focused != null) focused.Play(4);
        }

        public void DeleteSelected()
        {
            if (!canEdit || selected == null)
                return;
            if (!spawner.TryPrepareRemoval(selected.Object))
            {
                GameSounds.Play(GameSounds.Cue.Blocked);
                status.text = "Место под декором занято.";
                InterfaceMotion.Emit(status.transform.parent.gameObject, 7);
                return;
            }

            GameSounds.PlayAt(GameSounds.Cue.Delete, selected.Object.transform.position);
            bool wasFull = inventory.Count == FurnitureInventory.RoomLimit;
            inventory.TryRemove(selected.Id);
            Button row = rows[selected.Id];
            string label = selected.Label;
            rows.Remove(selected.Id);
            selected = null;
            tablet.Show(null);
            row.gameObject.SetActive(false);
            Destroy(row.gameObject);
            status.text = $"Удалено: {label}.";
            if (bookGrid != null) InterfaceMotion.Emit(bookGrid.transform.parent.gameObject, 7);
            var removed = placedList.GetComponentInParent<InterfaceMotion>();
            if (removed != null) removed.Play(wasFull ? 7 : 5);
            RefreshCounters();
            PlacedCountChanged?.Invoke(PlacedCount);
        }

        public int CountForStyle(StyleData style) => inventory.CountForStyle(style);

        public void ClearOrderFurniture()
        {
            selected = null;
            tablet.Show(null);
            spawner.DetachOrderFurniture();
            inventory.Clear();

            foreach (Button row in rows.Values)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            rows.Clear();
            status.text = "Выбери предмет в каталоге.";
            var cleared = placedList.GetComponentInParent<InterfaceMotion>();
            if (cleared != null) cleared.Play(8);
            placedList.GetComponentInParent<ScrollRect>(true).verticalNormalizedPosition = 1f;
            RefreshCounters();
            PlacedCountChanged?.Invoke(PlacedCount);
        }

        private void RefreshCounters()
        {
            roomCount.text = $"{inventory.Count} / {FurnitureInventory.RoomLimit}";
            emptyList.gameObject.SetActive(inventory.Count == 0);
            deleteButton.interactable = canEdit && selected != null;
            foreach (var pair in cards)
            {
                int count = inventory.CountFor(pair.Key);
                pair.Value.transform.Find("Count").GetComponent<Text>().text = $"{count} / {FurnitureInventory.ModelLimit}";
                pair.Value.interactable = canEdit && count < FurnitureInventory.ModelLimit && inventory.Count < FurnitureInventory.RoomLimit;
            }
        }
    }
}
