using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PGRDesktop.Characters;
using PGRDesktop.App;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private static readonly Vector2 ShopRight = Vector2.one;
        private static readonly Color ShopSurface = new Color32(19, 23, 33, 249);
        private static readonly Color ShopInk = new Color32(22, 29, 43, 255);
        private static readonly Color ShopMuted = new Color32(174, 185, 204, 255);
        private static readonly Color ShopHighlight = new Color32(220, 231, 251, 255);
        private const float ShopWidth = 870f;
        private const float ShopHeight = 526f;
        private const float ShopInset = 22f;
        private const float CardWidth = ShopWidth - 2f * ShopInset;
        private const float CardHeight = 394f;
        private const float SkinArtLeft = 506f;

        internal static string ProgressPathOverride { get; set; }
        internal ShopProgress Progress { get; private set; }
        public Button ShopButton { get; private set; }

        private GameObject shopOverlay;
        private Text shopBalance;
        private Text shopMessage;
        private Text shopEmpty;
        private RectTransform shopCards;
        private ScrollRect shopScroll;
        private Texture2D blackCardIcon;
        private Sprite shopCurrencySprite;
        private ShopCategory shopCategory;
        private string shopFeedback;
        private readonly Dictionary<ShopCategory, (Button Button, Text Label)> shopTabs =
            new Dictionary<ShopCategory, (Button, Text)>();
        private readonly List<ShopCard> shopItems = new List<ShopCard>();
        private WindowsInputCounter inputCounter;
        private double nextProgressSave;
        private bool stoppingShop;

        private sealed class ShopCard
        {
            public ShopProduct Product;
            public Button Purchase;
            public Text PurchaseLabel;
            public Text Price;
            public Image PriceIcon;
        }

        private void InitializeShop()
        {
            var path = ProgressPathOverride;
            if (path == null && !Application.isBatchMode && !Application.isEditor)
                path = Path.Combine(Application.persistentDataPath, "progress.json");
            Progress = new ShopProgress(path);
        }

        private void Start()
        {
            if (!Application.isBatchMode && !Application.isEditor && Progress.CanWrite &&
                AppShell.Instance?.OwnsDesktopSession == true)
            {
                inputCounter = new WindowsInputCounter();
            }
        }

        private void UpdateShopProgress()
        {
            var count = inputCounter?.Drain() ?? 0;
            if (count > 0)
                Progress.AddInputs(count);

            var now = Time.unscaledTimeAsDouble;
            if (now >= nextProgressSave)
            {
                nextProgressSave = now + 3;
                var previousError = Progress.Error;
                Progress.Flush();
                if (shopOverlay?.activeSelf == true && previousError != Progress.Error)
                    RefreshShopBalance();
            }
            if (count > 0 && shopOverlay?.activeSelf == true)
                RefreshShopBalance();
        }

        private void OnApplicationQuit() => CloseShopProgress();

        private void CloseShopProgress()
        {
            if (stoppingShop)
                return;
            stoppingShop = true;
            inputCounter?.Dispose();
            Progress?.AddInputs(inputCounter?.Drain() ?? 0);
            Progress?.Flush();
            if (shopCurrencySprite != null)
                Destroy(shopCurrencySprite);
        }

        private void CreateShopButton(RectTransform header)
        {
            var rect = CreateRect("ShopButton", header, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(218f, -5f), new Vector2(104f, 44f));
            ShopButton = AddDesktopButton(rect, Color.clear);
            AddIcon(rect, "ShopIcon", "bag", 12f, 11f, 22f, TextMuted);
            AddText(rect, "商店", 19, TextLight, TextAnchor.MiddleLeft, new Vector2(42f, 0f), new Vector2(54f, 44f));
            AddNavigationUnderline(ShopButton);
            ShopButton.onClick.AddListener(() =>
            {
                if (CurrentInternalPage == InternalPage.Shop)
                    CloseInternalPage();
                else
                    OpenInternalPage(InternalPage.Shop);
            });
        }

        private void OpenShop()
        {
            CloseLauncherPopup();
            if (shopOverlay == null)
                BuildShop();
            shopOverlay.SetActive(true);
            shopOverlay.transform.SetAsLastSibling();
            ShowShopCategory(shopCategory);
        }

        private void BuildShop()
        {
            blackCardIcon = Resources.Load<Texture2D>("Shop/BlackCard");
            var overlay = CreateStretch("ShopPage", CanvasRoot, Vector2.zero, new Vector2(0f, -96f));
            shopOverlay = overlay.gameObject;
            var backdrop = CreateStretch("DismissShop", overlay, Vector2.zero, Vector2.zero);
            var dismiss = AddDesktopButton(backdrop, Color.clear);
            dismiss.transition = Selectable.Transition.None;
            dismiss.targetGraphic.color = new Color32(9, 13, 21, 69);
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(CloseInternalPage);

            var sheet = CreateRect("ShopSheet", overlay, ShopRight, ShopRight, ShopRight,
                new Vector2(-48f, -14f), new Vector2(ShopWidth, ShopHeight));
            AddLauncherEdge(sheet, 24f, new Color32(181, 200, 231, 88), ShopSurface);
            var title = AddText(sheet, "商店", 29, TextLight, TextAnchor.MiddleLeft,
                new Vector2(28f, 15f), new Vector2(106f, 54f));
            title.fontStyle = FontStyle.Bold;

            var wallet = CreateRect("BlackCardWallet", sheet, ShopRight, ShopRight, ShopRight,
                new Vector2(-68f, -22f), new Vector2(151f, 39f));
            AddLauncherEdge(wallet, 19f, new Color32(157, 175, 205, 52), new Color32(35, 42, 57, 236), raycast: false);
            AddBlackCard(wallet, 11f, 5f, 28f);
            shopBalance = AddText(wallet, string.Empty, 22, TextLight, TextAnchor.MiddleRight,
                new Vector2(43f, 0f), new Vector2(92f, 39f));
            shopBalance.name = "BlackCardBalance";
            shopBalance.fontStyle = FontStyle.Bold;
            CreateWindowControl(sheet, "CloseShop", "close", ShopWidth - 62f, CloseInternalPage, 19f, ShopMuted);

            var tabs = LauncherRect(sheet, "ShopTabs", 125f, 21f, 323f, 42f);
            AddLauncherEdge(tabs, 17f, new Color32(149, 167, 198, 41), new Color32(11, 16, 25, 224), raycast: false);
            AddShopTab(tabs, ShopCategory.Character, "角色", 4f);
            AddShopTab(tabs, ShopCategory.Skin, "涂装", 83f);
            AddShopTab(tabs, ShopCategory.Scene, "场景", 162f);
            AddShopTab(tabs, ShopCategory.Gift, "礼物", 241f);

            var viewport = CreateStretch("ShopViewport", sheet, new Vector2(ShopInset, 48f), new Vector2(-ShopInset, -81f));
            AddPanel(viewport, Color.clear);
            viewport.gameObject.AddComponent<RectMask2D>();
            shopScroll = viewport.gameObject.AddComponent<ScrollRect>();
            shopScroll.viewport = viewport;
            shopScroll.horizontal = false;
            shopScroll.movementType = ScrollRect.MovementType.Clamped;
            shopScroll.scrollSensitivity = 38f;
            shopCards = CreateRect("Products", viewport, TopLeftAnchor, ShopRight, TopLeftAnchor,
                Vector2.zero, Vector2.zero);
            shopScroll.content = shopCards;
            var list = shopCards.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 12f;
            list.childControlWidth = true;
            list.childControlHeight = true;
            list.childForceExpandHeight = false;
            shopCards.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var track = CreateRect("ShopScrollbar", sheet, Vector2.right, Vector2.one, Vector2.one * 0.5f,
                Vector2.zero, Vector2.zero);
            track.offsetMin = new Vector2(-15f, 48f);
            track.offsetMax = new Vector2(-8f, -81f);
            AddPanel(track, new Color32(46, 55, 73, 225));
            var slide = CreateStretch("SlidingArea", track, Vector2.zero, Vector2.zero);
            var handle = CreateStretch("Handle", slide, Vector2.zero, Vector2.zero);
            var thumb = AddPanel(handle, new Color32(141, 158, 189, 220));
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = thumb;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            shopScroll.verticalScrollbar = scrollbar;
            shopScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            shopEmpty = AddText(viewport, "暂无商品", 21, TextMuted, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.zero, stretch: true);
            foreach (var product in ShopProduct.Catalog)
            {
                if (IsShopProductAvailable(product))
                    shopItems.Add(BuildShopCard(product));
            }
            shopMessage = AddText(sheet, string.Empty, 15, ShopMuted, TextAnchor.MiddleLeft,
                new Vector2(29f, 482f), new Vector2(CardWidth - 16f, 34f));
            shopMessage.name = "ShopMessage";
        }

        private void AddShopTab(RectTransform sheet, ShopCategory category, string label, float x)
        {
            var button = LauncherButton(sheet, "ShopTab_" + category, x, 4f, 78f, 34f, Color.clear,
                () => ShowShopCategory(category));
            var title = AddText((RectTransform)button.transform, label, 17, ShopMuted, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.zero, stretch: true);
            shopTabs.Add(category, (button, title));
        }

        private bool IsShopProductAvailable(ShopProduct product)
        {
            var catalog = CharacterSelection?.Catalog;
            switch (product.Category)
            {
                case ShopCategory.Character:
                    var character = catalog?.Get(product.ContentId);
                    return CanSell(character?.GetSkin(character.DefaultSkinId));
                case ShopCategory.Skin:
                    var pair = product.ContentId.Split('/');
                    return CanSell(catalog?.Get(pair[0])?.GetSkin(pair[1]));
                case ShopCategory.Scene:
                    return stage?.Get(product.ContentId)?.Root != null;
                case ShopCategory.Gift:
                    return true;
                default:
                    return false;
            }
        }

        private static bool CanSell(SkinDefinition skin) => skin != null && !skin.PreviewOnly && skin.Prefab != null;

        private ShopCard BuildShopCard(ShopProduct product)
        {
            var card = CreateRect("Product_" + product.Art, shopCards, TopLeftAnchor, ShopRight, TopLeftAnchor,
                Vector2.zero, new Vector2(0f, CardHeight));
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = CardHeight;
            AddShopArtwork(card, product);
            var border = CreateStretch("ArtworkBorder", card, Vector2.zero, Vector2.zero);
            AddLauncherEdge(border, 18f, new Color32(179, 202, 240, 73), Color.clear, raycast: false);

            var name = AddText(card, product.Name, 46, TextLight, TextAnchor.MiddleLeft,
                new Vector2(38f, 173f), new Vector2(360f, 67f));
            name.fontStyle = FontStyle.Bold;
            AddText(card, product.Detail, 18, ShopMuted, TextAnchor.MiddleLeft,
                new Vector2(40f, 243f), new Vector2(320f, 30f));

            var priceOffset = product.IsGift ? 22f : 0f;
            var purchase = LauncherButton(card, "Purchase_" + product.Art, 39f, 301f, 200f + priceOffset, 49f, ShopHighlight,
                () => BuyProduct(product));
            var purchaseRect = (RectTransform)purchase.transform;
            var colors = purchase.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = colors.normalColor;
            colors.pressedColor = new Color32(176, 199, 237, 255);
            colors.disabledColor = new Color32(51, 63, 83, 249);
            purchase.colors = colors;
            var label = AddText(purchaseRect, string.Empty, 18, ShopInk, TextAnchor.MiddleLeft,
                new Vector2(17f, 0f), new Vector2(82f + priceOffset, 49f));
            label.fontStyle = FontStyle.Bold;
            var icon = AddBlackCard(purchaseRect, 103f + priceOffset, 14f, 22f);
            var price = AddText(purchaseRect, FormatBlackCards(product.Price), 19, ShopInk, TextAnchor.MiddleRight,
                new Vector2(130f + priceOffset, 0f), new Vector2(52f, 49f));
            price.fontStyle = FontStyle.Bold;
            return new ShopCard { Product = product, Purchase = purchase, PurchaseLabel = label, Price = price, PriceIcon = icon };
        }

        private static void AddShopArtwork(RectTransform card, ShopProduct product)
        {
            var scene = product.Category == ShopCategory.Scene;
            var character = product.Category == ShopCategory.Character;
            var fullPortrait = product.Art == "Yaoxian" || product.Art == "Xiguang";
            var baseColor = product.Category switch
            {
                ShopCategory.Character => new Color32(24, 29, 48, 255),
                ShopCategory.Skin => product.Art == "Yaoxian" ? new Color32(22, 24, 36, 255) : new Color32(16, 32, 49, 255),
                ShopCategory.Gift => new Color32(32, 26, 49, 255),
                _ => new Color32(16, 23, 35, 255)
            };
            var mask = CreateStretch("Artwork", card, Vector2.zero, Vector2.zero);
            var silhouette = AddPanel(mask, Color.white, raycast: false);
            silhouette.sprite = LauncherRoundSprite.Get(18f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            AddPanel(CreateStretch("Backdrop", mask, Vector2.zero, Vector2.zero), baseColor, raycast: false);

            var texture = scene ? CharacterPacks.LoadResource<Texture2D>("Shop/" + product.Art + "Wide") : null;
            texture ??= CharacterPacks.LoadResource<Texture2D>("Shop/" + product.Art);
            if (product.IsGift)
            {
                AddGiftArtwork(mask, texture);
                return;
            }
            if (texture == null)
                return;

            if (character)
            {
                var light = LauncherRect(mask, "PortraitLight", 237f, 0f, CardWidth - 237f, CardHeight);
                light.localScale = new Vector3(-1f, 1f, 1f);
                light.pivot = new Vector2(1f, 1f);
                var glow = light.gameObject.AddComponent<Image>();
                glow.sprite = PlaceholderArt.CornerShadeSprite;
                glow.color = new Color32(108, 130, 190, 128);
                glow.raycastTarget = false;
            }
            else if (!scene)
            {
                AddShopShade(mask, "PosterLight", new Vector2(550f, -CardHeight * 0.5f),
                    new Vector2(CardHeight, 556f), 90f,
                    product.Art == "Yaoxian" ? new Color32(102, 99, 140, 105) : new Color32(65, 115, 159, 136));
            }

            var picture = scene
                ? CreateStretch("ProductArt", mask, Vector2.zero, Vector2.zero)
                : character
                    ? LauncherRect(mask, "ProductArt", 309f, 10f, 506f, 506f)
                    : LauncherRect(mask, "ProductArt", fullPortrait ? CardWidth - CardHeight * 0.5f - 20f : SkinArtLeft,
                        0f, fullPortrait ? CardHeight * 0.5f : CardWidth - SkinArtLeft, CardHeight);
            var image = character || scene || fullPortrait
                ? picture.gameObject.AddComponent<RawImage>()
                : picture.gameObject.AddComponent<ShopPosterImage>();
            image.texture = texture;
            image.raycastTarget = false;
            if (!character && !fullPortrait)
            {
                var artWidth = scene ? CardWidth : CardWidth - SkinArtLeft;
                var ratio = ((float)texture.width / texture.height) / (artWidth / CardHeight);
                var width = Mathf.Min(1f, 1f / ratio);
                var height = Mathf.Min(1f, ratio);
                // The vertical poster has a title block in its lower third.
                var bottom = scene ? (1f - height) * 0.48f : 0.975f - height;
                image.uvRect = new Rect((1f - width) * 0.5f, bottom, width, height);
            }

            if (scene)
                AddShopShade(mask, "TextShade", new Vector2(262.5f, -CardHeight * 0.5f),
                    new Vector2(CardHeight, 525f), -90f, baseColor);
            if (!fullPortrait)
                AddShopShade(mask, "LowerShade", new Vector2(CardWidth * 0.5f, -CardHeight + 78f),
                    new Vector2(CardWidth, 156f), 0f, new Color32(12, 18, 29, 177));
        }

        private static void AddGiftArtwork(RectTransform mask, Texture2D texture)
        {
            AddShopShade(mask, "GiftLight", new Vector2(546f, -CardHeight * 0.5f),
                new Vector2(CardHeight, 584f), 90f, new Color32(117, 80, 142, 145));
            if (texture == null)
            {
                AddIcon(mask, "ProductArt", "gift", 505f, 100f, 196f, new Color32(234, 197, 228, 255));
                return;
            }

            const float size = 286f;
            var scale = size / Mathf.Max(texture.width, texture.height);
            var width = texture.width * scale;
            var height = texture.height * scale;
            var picture = LauncherRect(mask, "ProductArt", 602f - width * 0.5f, (CardHeight - height) * 0.5f, width, height);
            var image = picture.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
        }

        private static void AddShopShade(RectTransform parent, string name, Vector2 position, Vector2 size,
            float angle, Color color)
        {
            var rect = CreateRect(name, parent, TopLeftAnchor, TopLeftAnchor, Vector2.one * 0.5f, position, size);
            rect.localEulerAngles = new Vector3(0f, 0f, angle);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = PlaceholderArt.EdgeShadeSprite;
            image.color = color;
            image.raycastTarget = false;
        }

        private Image AddBlackCard(RectTransform parent, float x, float y, float size)
        {
            var icon = AddIcon(parent, "BlackCardIcon", "card", x, y, size, TextMuted);
            if (blackCardIcon != null)
            {
                if (shopCurrencySprite == null)
                    shopCurrencySprite = Sprite.Create(blackCardIcon, new Rect(0, 0, blackCardIcon.width, blackCardIcon.height), Vector2.one * 0.5f);
                icon.sprite = shopCurrencySprite;
                icon.color = Color.white;
            }
            return icon;
        }

        private bool MatchesShopPage(ShopProduct product) =>
            product.Category == shopCategory && (shopCategory != ShopCategory.Skin ||
                product.ContentId.StartsWith(CharacterSelection?.CurrentCharacterId + "/", System.StringComparison.Ordinal));

        internal void ShowShopCategory(ShopCategory category)
        {
            if (!shopTabs.ContainsKey(category))
                return;
            shopCategory = category;
            foreach (var tab in shopTabs)
            {
                var selected = tab.Key == category;
                var colors = tab.Value.Button.colors;
                colors.normalColor = selected ? new Color32(65, 76, 102, 255) : Color.clear;
                colors.highlightedColor = new Color32(69, 83, 112, 255);
                colors.selectedColor = colors.normalColor;
                tab.Value.Button.colors = colors;
                tab.Value.Label.color = selected ? TextLight : ShopMuted;
            }
            var hasCards = false;
            foreach (var item in shopItems)
            {
                var visible = MatchesShopPage(item.Product);
                item.Purchase.transform.parent.gameObject.SetActive(visible);
                hasCards |= visible;
            }
            shopEmpty.text = category == ShopCategory.Skin ? "当前角色暂无可选涂装" : "暂无商品";
            shopEmpty.gameObject.SetActive(!hasCards);
            shopFeedback = string.Empty;
            RefreshShopBalance();
            LayoutRebuilder.ForceRebuildLayoutImmediate(shopCards);
            shopScroll.verticalNormalizedPosition = 1f;
        }

        private void RefreshShopBalance()
        {
            shopBalance.text = FormatBlackCards(Progress.Balance);
            shopMessage.text = !string.IsNullOrEmpty(Progress.Error) ? Progress.Error :
                inputCounter?.Failed == true ? "系统输入计数未启动。" : shopFeedback;

            var canReceiveGift = HasLobbyAction(ResolveLobbyEvent(LobbyActions.TrustIncrease));
            foreach (var card in shopItems)
            {
                var isGift = card.Product.IsGift;
                var owned = !isGift && Progress.Owns(card.Product.Id);
                var recipientMissing = isGift && !canReceiveGift;
                card.Purchase.interactable = !owned && !recipientMissing && Progress.CanWrite && Progress.Balance >= card.Product.Price;
                var labelColor = card.Purchase.interactable ? ShopInk : ShopMuted;
                card.PurchaseLabel.color = labelColor;
                card.PurchaseLabel.text = owned ? "已拥有" : recipientMissing ? "无法赠送" :
                    Progress.Balance < card.Product.Price ? "余额不足" : isGift ? "购买并赠送" : "购买";
                card.Price.color = labelColor;
                card.Price.enabled = !owned;
                card.PriceIcon.enabled = !owned;
            }
        }

        private void BuyProduct(ShopProduct product)
        {
            if (CurrentInternalPage != InternalPage.Shop || !MatchesShopPage(product))
                return;

            var action = product.IsGift ? ResolveLobbyEvent(LobbyActions.TrustIncrease) : null;
            if (product.IsGift && !HasLobbyAction(action))
            {
                shopFeedback = "当前角色暂时无法收礼。";
                RefreshShopBalance();
                return;
            }

            Progress.AddInputs(inputCounter?.Drain() ?? 0);
            var purchased = Progress.TryPurchase(product.Id, out var message);
            shopFeedback = string.IsNullOrEmpty(Progress.Error) ? message : string.Empty;
            RefreshShopBalance();
            if (purchased && product.IsGift && TryPlayLobbyAction(action))
                CloseInternalPage();
        }

        private static string FormatBlackCards(long amount) => amount.ToString("N0", CultureInfo.InvariantCulture);

        private void LayoutOwnedScenes()
        {
            var index = 0;
            foreach (var row in sceneRows)
            {
                var owned = Progress.OwnsScene(row.Key);
                row.Value.gameObject.SetActive(owned);
                if (owned)
                    ((RectTransform)row.Value.transform).anchoredPosition = new Vector2(12f, -55f - index++ * 52f);
            }
            var extraHeight = 0f;
            if (weddingTimeLabel != null)
            {
                var wedding = stage.Get(stage.CurrentSceneId)?.Root?.GetComponent<Scenes.WeddingEnvironment>();
                var status = (RectTransform)weddingTimeLabel.transform.parent;
                status.gameObject.SetActive(wedding != null && Progress.OwnsScene(stage.CurrentSceneId));
                if (status.gameObject.activeSelf)
                {
                    status.anchoredPosition = new Vector2(12f, -55f - index++ * 52f);
                    extraHeight = 28f;
                    var manual = stage.WeddingNightOverride;
                    weddingTimeLabel.text = manual.HasValue
                        ? (manual.Value ? "手动 · 夜景" : "手动 · 白昼")
                        : (wedding.CurrentPreset == 1 ? "夜景 · 06:00 切换白昼" : "白昼 · 19:00 切换夜景");
                    var selected = manual.HasValue ? (manual.Value ? 2 : 1) : 0;
                    for (var i = 0; i < weddingTimeButtons.Length; i++)
                        weddingTimeButtons[i].interactable = i != selected;
                }
            }
            ((RectTransform)ScenePanel.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 60f + index * 52f + extraHeight);
        }
    }
}
