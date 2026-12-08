using System;
using System.Collections.Generic;
using Contigu.Core;
using Contigu.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Contigu.Presentation
{
    /// <summary>
    /// Between-round Lueur shop, split into two sections: "Blister" (3 slots,
    /// a modifier or upgrade drawn from one shared bag, see RunManager.
    /// RollBlisterSlot, always shown plainly) and "Casino" (2 slots, a
    /// mystery-box upgrade section where only the UpgradePool is shown until
    /// bought). Reroll only refreshes Casino, since Blister already shows its
    /// exact contents up front. The player can buy as many slots as they can
    /// afford, in any order, then leave when ready.
    /// </summary>
    public sealed class ShopView : MonoBehaviour
    {
        private const float CardWidth = 190f;
        // Casino cards only — Blister cards size themselves dynamically to
        // fit their name/description, see BuildBlisterCards.
        private const float CardHeight = 200f;
        private const float BadgeSize = 90f;
        private const float BuyButtonHeight = 46f;
        private const float BuyButtonWidth = 112f;
        // Blister cards show a bigger icon now that their description lives in a hover tooltip.
        private const float BlisterIconSize = 112f;
        private const float BuyButtonBottomMargin = 12f;

        // Blister card layout, shared by both a Modifier-kind slot (name/
        // badge/description, via ModifierCardFactory) and an Upgrade-kind
        // slot (name/rarity+pool swatch/description, via BuildBlisterUpgradeCard)
        // so the whole row lands on one uniform height regardless of the mix.
        private const float ModifierCardTopPadding = 10f;
        private const float ModifierCardGap = 6f;
        private const float ModifierNameHeight = 26f;
        // Floor for the description box even when every current slot's
        // description happens to be very short, so the card never looks
        // collapsed.
        private const float ModifierDescMinHeight = 40f;

        public event Action<int> BlisterBuyRequested;
        public event Action<int> UpgradeBuyRequested;
        public event Action RerollRequested;
        public event Action LeaveRequested;

        // Where the Blister card row starts (top pivot), and the 2 gaps
        // reused below to place the "Casino" section under it. The Casino
        // section is placed right after however tall the Blister row
        // actually turns out to be this refresh, since Blister card height
        // varies with description length.
        private const float ModifierCardsTopY = -124f;
        private const float SectionGap = 44f;
        private const float SectionLabelHeight = 0f;
        private const float ShelfDepth = 18f;
        // Total width kept free between a shelf end and the side tablets (shared with the seed choice screens, which use the same shelves).
        private static float ShelfEdgeMargin { get { return UITweaks.Current.shelfEdgeMargin; } }
        private float _sidePanelCenterX = UpcomingBoxCenterX;
        private ShopZoom _zoom;
        // Section plaque (36) + the air under it.
        private const float LabelToCardsGap = 54f;
        private const float PlaqueHeight = 42f;
        // How far the plaques hang above the items' own slot (they do not move the items).
        private const float PlaqueLift = 36f;

        // Slow, gentle scale wobble on the Lueur readout, same sine-wave
        // technique as GameBootstrap's PulseStatusText.
        private const float LueurPulseAmplitude = 0.06f;
        private const float LueurPulseSpeed = 1.1f;
        // Quick overshoot pop on a successful purchase, played in place of the ambient pulse above (which
        // is paused for its duration, see PlayPurchasePop) rather than fighting it for localScale.
        private const float PurchasePopDuration = 0.3f;
        private const float PurchasePopPeakScale = 1.4f;
        private const float PurchasePopPeakFraction = 0.35f;
        // "Prochain combat" preview box under the (now-raised) Lueur readout — sized and positioned to match
        // the left-side ModifierPanelView exactly (same width, header height, header-to-content gap, badge
        // size), one enemy stacked per row instead of side-by-side since the width is a single panel's
        // rather than a wide band like HudView's enemy row.
        private const float UpcomingBoxCenterX = -225f;
        private const float UpcomingBoxWidth = ModifierPanelView.PanelWidth;
        // Taller than the fertilizer panel: the weather card takes room, and the enemies now sit three to a row at a bigger size.
        private const float UpcomingBoxHeight = ModifierPanelView.PanelHeight + 64f;
        // The box is vertically centered on screen (anchoredPosition.y = 0, see Build) at a fixed height,
        // so its top edge sits exactly half its height above that center line.
        private const float UpcomingBoxTopY = UpcomingBoxHeight / 2f;
        // Clearance above the box's top edge for the Lueur readout's own (dynamic, ContentSizeFitter-driven)
        // height plus a visible gap, so it reads as sitting above the box rather than overlapping it.
        private const float LueurAboveBoxClearance = 70f;
        private const float UpcomingBannerHeight = ModifierPanelView.HeaderHeight;
        // Room under the sign for the "Round N/M" line, then the usual gap.
        private const float UpcomingRoundLineHeight = 22f;
        private const float UpcomingBoxTopPadding = ModifierPanelView.HeaderRowGap + UpcomingRoundLineHeight;
        private const float UpcomingBoxBottomPadding = ModifierPanelView.BottomPadding;
        // Icon size, HP label height/font and row gap below are each this round's full-size default — a
        // round with few enough enemies to fit the box at full size uses these as-is (count<=2 always did,
        // and still does). BuildUpcomingEncounterPreview scales all three down together, proportionally,
        // only when the actual enemy count for this round wouldn't otherwise fit the box's fixed content
        // height, so every enemy the next round has is always shown — none clipped by the box's RectMask2D.
        private const float UpcomingIconSize = 72f;
        private const float UpcomingSlotWidth = UpcomingBoxWidth - 16f;
        private const float UpcomingRowGap = ModifierCardFactory.Gap;
        // Never shrink the icon below this, however many enemies a round has — past this point the
        // portrait and its tooltip hotspot would stop being usable.
        private const float UpcomingMinIconSize = 24f;
        // Same decaying side-to-side shake HandView.ShakeSlot plays for an unplayable piece, reused here for
        // a card clicked without enough Lueur to afford it.
        private const float CantAffordShakeDuration = 0.3f;
        private const float CantAffordShakeMagnitude = 8f;
        private const float CantAffordShakeCycles = 4f;
        // A quick vertical flip-reveal on the Blister row once a reroll's new cards are already built —
        // Refresh() runs synchronously right after RerollShop(), so there's no window to animate the OLD
        // cards away; this instead gives the NEW ones a "flipping into place" entrance.
        private const float RerollFlipDuration = 0.25f;
        private const float RerollFlipOvershootScale = 1.15f;
        private const float RerollFlipOvershootFraction = 0.6f;
        // Shrink-and-fade played on a just-bought Blister card before the row is rebuilt without it — the
        // rebuild itself (see BuildBlisterCards skipping Purchased slots) is what recenters the remaining
        // cards, since HorizontalLayoutGroup + the row's ContentSizeFitter re-pack and re-center around
        // whatever children exist once the bought card's GameObject is gone.
        private const float BlisterRemoveDuration = 0.25f;

        private TooltipView _tooltip;
        private RectTransform _root;
        private Text _lueurLabel;
        private RectTransform _lueurContainer;
        private Coroutine _lueurPulseCoroutine;
        private RectTransform _upcomingEncounterBox;
        private RectTransform _upcomingEncounterRow;
        private Text _upcomingRoundLabel;
        private RectTransform _weatherRow;
        private Image _weatherIcon;
        private Image _weatherCardImage;
        private Text _weatherNameLabel;
        private Text _weatherEffectLabel;
        private const float WeatherRowHeight = 84f;
        private GridLayoutGroup _upcomingEncounterGrid;
        private RectTransform _blisterCardsContainer;
        /// <summary>Fires when the player asks to see their seed bag from the shop.</summary>
        public event Action SeedBagRequested;

        private RectTransform _blisterPlaque;
        private RectTransform _blisterShelf;
        private RectTransform _workshopShelf;
        private RectTransform _upgradePlaque;
        private RectTransform _upgradeCardsContainer;
        private Button _rerollButton;
        private Text _rerollLabel;
        private Button _leaveButton;

        public RectTransform Build(Transform parent, TooltipView tooltip)
        {
            _tooltip = tooltip;

            // Opaque: the HUD behind must not show through, the shop is its own place (a market stall's back wall, awning and shelves).
            var overlay = UIFactory.CreatePanel(parent, "ShopOverlay", UITheme.Background);
            _root = overlay.rectTransform;
            UIFactory.StretchFull(_root);
            // Enabled with the shop's own activation (the overlay starts inactive), so it zooms the UI exactly while the shop is on screen.
            _zoom = overlay.gameObject.AddComponent<ShopZoom>();
            BuildStallBackdrop();
            _blisterShelf = BuildShelf("BlisterShelf");
            _workshopShelf = BuildShelf("WorkshopShelf");

            var header = UIFactory.CreateText(_root, "Header", Loc.T("shop.header"), 26, UITheme.TextOnBackground);
            header.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            header.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, -38f);
            header.rectTransform.sizeDelta = new Vector2(900f, 36f);

            // Prices climb with every purchase of a visit (and with each Reroll): say so, or the jump looks like a bug.
            var priceNote = UIFactory.CreateText(_root, "PriceNote", Loc.T("shop.priceNote"), 15, UITheme.TextMutedOnBackground);
            priceNote.raycastTarget = false;
            priceNote.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            priceNote.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            priceNote.rectTransform.pivot = new Vector2(0.5f, 1f);
            priceNote.rectTransform.anchoredPosition = new Vector2(0f, -78f);
            priceNote.rectTransform.sizeDelta = new Vector2(900f, 24f);

            // Diamond icon instead of a "Lueur: " text prefix, consistent
            // with HudView's own readout. Larger here than in the HUD, with
            // a slow pulse (see PulseLueurLabel) since this is the one
            // screen where the player actually spends it.
            // Pivot centered (rather than right-edge) so its horizontal center stays fixed at
            // UpcomingBoxCenterX regardless of how many digits the Lueur count grows to — the box below
            // lines its own center up with this same X (see BuildUpcomingEncounterPreview's parent box).
            // Y sits clear above the box's own (now fixed, centered) top edge, see UpcomingBoxTopY/
            // LueurAboveBoxClearance, instead of the old fixed 120 which the box's current position/height
            // could end up overlapping.
            _lueurContainer = UIFactory.CreateUIObject("LueurContainer", _root);
            _lueurContainer.anchorMin = new Vector2(1f, 0.5f);
            _lueurContainer.anchorMax = new Vector2(1f, 0.5f);
            _lueurContainer.pivot = new Vector2(0.5f, 0.5f);
            _lueurContainer.anchoredPosition = new Vector2(UpcomingBoxCenterX, UpcomingBoxTopY + LueurAboveBoxClearance);
            var lueurLayout = _lueurContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
            lueurLayout.spacing = 14f;
            lueurLayout.childAlignment = TextAnchor.MiddleCenter;
            lueurLayout.childForceExpandWidth = false;
            lueurLayout.childForceExpandHeight = false;
            var lueurFitter = _lueurContainer.gameObject.AddComponent<ContentSizeFitter>();
            lueurFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            lueurFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var lueurIcon = UIFactory.CreatePanel(_lueurContainer, "LueurIcon", VisualDefaults.GoldenColor);
            lueurIcon.rectTransform.sizeDelta = new Vector2(40f, 40f);
            if (VisualDefaults.PollenSprite != null)
            {
                lueurIcon.sprite = VisualDefaults.PollenSprite;
                lueurIcon.color = Color.white;
                lueurIcon.preserveAspect = true;
            }
            else
            {
                lueurIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            var lueurIconLayout = lueurIcon.gameObject.AddComponent<LayoutElement>();
            lueurIconLayout.preferredWidth = 58f;
            lueurIconLayout.preferredHeight = 58f;

            _lueurLabel = UIFactory.CreateText(_lueurContainer, "Pollen", "", 84, VisualDefaults.GoldenColor);
            _lueurContainer.gameObject.AddComponent<PollenFx>().Init(lueurIcon.rectTransform, _lueurLabel);

            // "Prochain combat" preview — sits right under the (now-raised) Lueur readout, same corner.
            // Contents rebuilt every Refresh from run.UpcomingEncounterIds, since that's still null/empty
            // until the shop is actually open (it only ever reads the catalog, no RNG, see RunManager).
            // A planter like the left column's boxes, with a blue bed (what is coming): pale-blue soil, dark lettering.
            var upcomingBox = UIFactory.CreateSlicedImage(_root, "UpcomingEncounterBox", UISprites.Garden("BlueLight") ?? UISprites.CardBackground);
            UIFactory.AddDropShadow(upcomingBox, 8f, 0.42f);
            _upcomingEncounterBox = upcomingBox.rectTransform;
            // Same anchor/pivot/position recipe as ModifierPanelView.Build (anchor+pivot both (0.5,0.5),
            // vertically centered at y=0) — matching its exact recipe, not just eyeballing a Y offset, is
            // what actually makes the two boxes' top AND bottom edges line up, since they also share the
            // same fixed height (PanelHeight) below rather than one growing with its own content.
            _upcomingEncounterBox.anchorMin = new Vector2(1f, 0.5f);
            _upcomingEncounterBox.anchorMax = new Vector2(1f, 0.5f);
            _upcomingEncounterBox.pivot = new Vector2(0.5f, 0.5f);
            _upcomingEncounterBox.anchoredPosition = new Vector2(UpcomingBoxCenterX, 0f);
            _upcomingEncounterBox.sizeDelta = new Vector2(UpcomingBoxWidth, UpcomingBoxHeight);
            // Clips any overflow instead of letting it spill below the box — the box's height is fixed
            // (matching ModifierPanelView, which is itself sized for a fixed slot count) while the next
            // round's enemy count isn't capped, so a very populated round can run past the available space.
            _upcomingEncounterBox.gameObject.AddComponent<RectMask2D>();

            // Same hanging wooden sign as the Fertilizers panel (it must not read as a button, nor share the name of the green "Next round" button).
            ShopSign.Build(_upcomingEncounterBox, "Coming up", 24, "Blue");
            // Which round the next one is, right under the sign.
            _upcomingRoundLabel = UIFactory.CreateText(_upcomingEncounterBox, "RoundLabel", "", 20, UITheme.TextPrimary);
            _upcomingRoundLabel.raycastTarget = false;
            _upcomingRoundLabel.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _upcomingRoundLabel.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _upcomingRoundLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _upcomingRoundLabel.rectTransform.anchoredPosition = new Vector2(0f, -(UpcomingBannerHeight + 4f));
            _upcomingRoundLabel.rectTransform.sizeDelta = new Vector2(UpcomingBoxWidth - 24f, UpcomingRoundLineHeight);

            // One enemy per cell, three columns per row (one row up to 3 enemies),
            // side by side beyond that (see BuildUpcomingEncounterPreview, which sets constraintCount/
            // cellSize/spacing each Refresh based on the next round's actual enemy count) — same
            // GridLayoutGroup technique as ModifierPanelView's own badge grid.
            _upcomingEncounterRow = UIFactory.CreateUIObject("UpcomingEncounterRow", _upcomingEncounterBox);
            _upcomingEncounterRow.anchorMin = new Vector2(0.5f, 1f);
            _upcomingEncounterRow.anchorMax = new Vector2(0.5f, 1f);
            _upcomingEncounterRow.pivot = new Vector2(0.5f, 1f);
            _upcomingEncounterRow.anchoredPosition = new Vector2(0f, -(UpcomingBannerHeight + UpcomingBoxTopPadding));
            _upcomingEncounterRow.sizeDelta = new Vector2(UpcomingSlotWidth, UpcomingBoxHeight - UpcomingBannerHeight - UpcomingBoxTopPadding - UpcomingBoxBottomPadding - WeatherRowHeight - 6f);
            _upcomingEncounterGrid = _upcomingEncounterRow.gameObject.AddComponent<GridLayoutGroup>();
            _upcomingEncounterGrid.childAlignment = TextAnchor.UpperCenter;
            _upcomingEncounterGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;

            // Next round's weather, at the bottom of the box, as the same card as on the board: icon, name and what it does (no tooltip needed).
            // No card of its own any more: the weather sits directly on the box's soil, under a thin line that separates it from the enemies above.
            var weatherCard = UIFactory.CreateSlicedImage(_upcomingEncounterBox, "WeatherRow", UISprites.CardBackground);
            _weatherCardImage = weatherCard;
            weatherCard.color = new Color(1f, 1f, 1f, 0f);
            weatherCard.raycastTarget = false;
            _weatherRow = weatherCard.rectTransform;
            _weatherRow.anchorMin = new Vector2(0.5f, 0f);
            _weatherRow.anchorMax = new Vector2(0.5f, 0f);
            _weatherRow.pivot = new Vector2(0.5f, 0f);
            _weatherRow.anchoredPosition = new Vector2(0f, UpcomingBoxBottomPadding);
            _weatherRow.sizeDelta = new Vector2(UpcomingSlotWidth, WeatherRowHeight);
            var divider = UIFactory.CreatePanel(_weatherRow, "Divider", new Color(0.10f, 0.20f, 0.36f, 0.5f));
            divider.raycastTarget = false;
            divider.rectTransform.anchorMin = new Vector2(0f, 1f);
            divider.rectTransform.anchorMax = new Vector2(1f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 0f);
            divider.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            divider.rectTransform.sizeDelta = new Vector2(-16f, 3f);
            var weatherFrame = UIFactory.CreateSlicedImage(_weatherRow, "WeatherIconFrame", UISprites.CardBackground);
            // No dark frame around the weather icon (same as the left column's card).
            weatherFrame.color = new Color(1f, 1f, 1f, 0f);
            weatherFrame.raycastTarget = false;
            weatherFrame.rectTransform.anchorMin = weatherFrame.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            weatherFrame.rectTransform.pivot = new Vector2(0f, 0.5f);
            weatherFrame.rectTransform.anchoredPosition = new Vector2(10f, 0f);
            weatherFrame.rectTransform.sizeDelta = new Vector2(48f, 48f);
            _weatherIcon = UIFactory.CreatePanel(weatherFrame.transform, "WeatherIcon", Color.white);
            _weatherIcon.raycastTarget = false;
            _weatherIcon.preserveAspect = true;
            UIFactory.StretchFull(_weatherIcon.rectTransform);
            _weatherIcon.rectTransform.offsetMin = Vector2.zero;
            _weatherIcon.rectTransform.offsetMax = Vector2.zero;
            _weatherNameLabel = UIFactory.CreateText(_weatherRow, "WeatherName", "", 17, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            _weatherNameLabel.raycastTarget = false;
            _weatherNameLabel.supportRichText = true;
            _weatherNameLabel.resizeTextForBestFit = true;
            _weatherNameLabel.resizeTextMinSize = 11;
            _weatherNameLabel.resizeTextMaxSize = UITheme.Scaled(17);
            _weatherNameLabel.verticalOverflow = VerticalWrapMode.Truncate;
            _weatherNameLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _weatherNameLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _weatherNameLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _weatherNameLabel.rectTransform.offsetMin = new Vector2(66f, -28f);
            _weatherNameLabel.rectTransform.offsetMax = new Vector2(-6f, -4f);
            _weatherEffectLabel = UIFactory.CreateText(_weatherRow, "WeatherEffect", "", 12, UITheme.TextMuted, TextAnchor.UpperLeft);
            _weatherEffectLabel.raycastTarget = false;
            _weatherEffectLabel.supportRichText = true;
            _weatherEffectLabel.verticalOverflow = VerticalWrapMode.Truncate; // best fit only shrinks a bounded text
            _weatherEffectLabel.resizeTextForBestFit = true;
            _weatherEffectLabel.resizeTextMinSize = 9;
            _weatherEffectLabel.resizeTextMaxSize = UITheme.Scaled(14);
            _weatherEffectLabel.fontSize = UITheme.Scaled(14);
            _weatherEffectLabel.verticalOverflow = VerticalWrapMode.Truncate;
            _weatherEffectLabel.rectTransform.anchorMin = Vector2.zero;
            _weatherEffectLabel.rectTransform.anchorMax = Vector2.one;
            _weatherEffectLabel.rectTransform.offsetMin = new Vector2(66f, 4f);
            _weatherEffectLabel.rectTransform.offsetMax = new Vector2(-6f, -28f);

            _blisterPlaque = BuildSectionPlaque("BlisterPlaque", Loc.T("shop.blister"));

            _blisterCardsContainer = BuildCardRow("BlisterCards", ModifierCardsTopY);

            _upgradePlaque = BuildSectionPlaque("WorkshopPlaque", Loc.T("shop.workshop"));

            // Real Y positions set every Refresh(), once the modifier row's
            // actual (dynamic) height for this shop visit is known.
            _upgradeCardsContainer = BuildCardRow("UpgradeCards", 0f);

            _rerollButton = UIFactory.CreateButton(_root, "Reroll", "", UISprites.CancelButtonBackground, 16);
            UIFactory.DisablePlants(_rerollButton);
            _rerollLabel = _rerollButton.GetComponentInChildren<Text>();
            var rerollRect = _rerollButton.GetComponent<RectTransform>();
            rerollRect.anchorMin = new Vector2(0.5f, 0f);
            rerollRect.anchorMax = new Vector2(0.5f, 0f);
            rerollRect.pivot = new Vector2(0.5f, 0f);
            rerollRect.anchoredPosition = new Vector2(-120f, 40f);
            rerollRect.sizeDelta = new Vector2(220f, MobileSetup.TouchMin(46f));
            _rerollButton.onClick.AddListener(OnRerollClicked);

            _leaveButton = UIFactory.CreateButton(_root, "Leave", Loc.T("shop.nextRound"), UISprites.ChooseButtonBackground, 16);
            UIFactory.DisablePlants(_leaveButton);
            var leaveRect = _leaveButton.GetComponent<RectTransform>();
            leaveRect.anchorMin = new Vector2(0.5f, 0f);
            leaveRect.anchorMax = new Vector2(0.5f, 0f);
            leaveRect.pivot = new Vector2(0.5f, 0f);
            leaveRect.anchoredPosition = new Vector2(120f, 40f);
            leaveRect.sizeDelta = new Vector2(220f, MobileSetup.TouchMin(46f));
            _leaveButton.onClick.AddListener(OnLeaveClicked);

            // The seed bag is one click away from the shop (Tab still works too).
            // The same wooden Seed bag button as on the board, right under the fertilizer panel (see PlaceSidePanels).
            var bagButton = UIFactory.CreateButton(_root, "ShowSeedBag", "Seed bag", UISprites.HandUtilityButtonBackground, 12);
            _bagButtonRect = bagButton.GetComponent<RectTransform>();
            var bagRect = _bagButtonRect;
            bagRect.anchorMin = new Vector2(0.5f, 0.5f);
            bagRect.anchorMax = new Vector2(0.5f, 0.5f);
            bagRect.pivot = new Vector2(0.5f, 0.5f);
            bagRect.sizeDelta = new Vector2(ModifierPanelView.PanelWidth, 56f);
            bagRect.anchoredPosition = new Vector2(-_sidePanelCenterX, SeedBagY);
            bagButton.onClick.AddListener(() =>
            {
                if (SeedBagRequested != null)
                {
                    SeedBagRequested();
                }
            });

            _root.gameObject.SetActive(false);
            return _root;
        }

        /// <summary>Back wall planks and a striped awning along the top, so the shop reads as a stall rather than a dimmed game screen.</summary>
        private void BuildStallBackdrop()
        {
            // Notebook style: the paper is the wall; no plank stripes.
            // Notebook style: one hand-drawn awning (Icons/ShopAwning, scalloped edge); the plain stripes below are the fallback.
            var awningSprite = Resources.Load<Sprite>("Icons/ShopAwning");
            if (awningSprite != null)
            {
                var awning = UIFactory.CreatePanel(_root, "Awning", Color.white);
                awning.sprite = awningSprite;
                awning.raycastTarget = false;
                awning.rectTransform.anchorMin = new Vector2(0f, 1f);
                awning.rectTransform.anchorMax = new Vector2(1f, 1f);
                awning.rectTransform.pivot = new Vector2(0.5f, 1f);
                awning.rectTransform.anchoredPosition = Vector2.zero;
                awning.rectTransform.sizeDelta = new Vector2(0f, 52f);
                return;
            }
            for (int i = 0; i < 16; i++)
            {
                var stripe = UIFactory.CreatePanel(_root, "Awning_" + i, i % 2 == 0 ? new Color(0.93f, 0.60f, 0.54f, 1f) : new Color(0.99f, 0.95f, 0.84f, 1f));
                stripe.raycastTarget = false;
                stripe.rectTransform.anchorMin = new Vector2(i / 16f, 1f);
                stripe.rectTransform.anchorMax = new Vector2((i + 1) / 16f, 1f);
                stripe.rectTransform.pivot = new Vector2(0.5f, 1f);
                stripe.rectTransform.anchoredPosition = Vector2.zero;
                stripe.rectTransform.sizeDelta = new Vector2(0f, 30f);
            }
            var awningEdge = UIFactory.CreatePanel(_root, "AwningEdge", new Color(0.165f, 0.141f, 0.125f, 1f));
            awningEdge.raycastTarget = false;
            awningEdge.rectTransform.anchorMin = new Vector2(0f, 1f);
            awningEdge.rectTransform.anchorMax = new Vector2(1f, 1f);
            awningEdge.rectTransform.pivot = new Vector2(0.5f, 1f);
            awningEdge.rectTransform.anchoredPosition = new Vector2(0f, -30f);
            awningEdge.rectTransform.sizeDelta = new Vector2(0f, 4f);
        }

        /// <summary>A small plaque (a plot, like the buttons) naming a section ("Blister", "Workshop"), hung above its shelf.</summary>
        private RectTransform BuildSectionPlaque(string name, string title)
        {
            var rect = ShopSign.BuildPlaque(_root, name, title, 20, "Wood");
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(190f, PlaqueHeight);
            return rect;
        }

        /// <summary>A wooden display shelf spanning the screen; positioned under a row of cards on every Refresh.</summary>
        private RectTransform BuildShelf(string name)
        {
            var board = UIFactory.CreatePanel(_root, name, new Color(0.45f, 0.30f, 0.17f, 1f));
            board.raycastTarget = false;
            var rect = board.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(600f, 16f);
            ShelfArt.Decorate(rect);
            return rect;
        }

        private RectTransform BuildCardRow(string name, float topOffset)
        {
            var container = UIFactory.CreateUIObject(name, _root);
            container.anchorMin = new Vector2(0.5f, 0.5f);
            container.anchorMax = new Vector2(0.5f, 0.5f);
            container.pivot = new Vector2(0.5f, 1f);
            container.anchoredPosition = new Vector2(0f, topOffset);

            var layout = container.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 36f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = container.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            return container;
        }

        /// <summary>Replaces the shop's own Pollen readout with the HUD's, so a single counter (in the HUD's spot) serves both. While the shop is open it is lifted above the shop overlay.</summary>
        public void UseSharedLueur(RectTransform container, Text label)
        {
            if (_lueurContainer != null)
            {
                Destroy(_lueurContainer.gameObject);
            }
            _lueurContainer = container;
            _lueurLabel = label;
            _lueurOriginalIndex = container.GetSiblingIndex();
        }

        private int _lueurOriginalIndex;

        // Sibling order instead of a nested Canvas override, so the tooltip and the draft overlays (siblings later in the list) still draw above the counter.
        private void SetSharedLueurRaised(bool raised)
        {
            if (_lueurContainer == null || _lueurContainer.parent != _root.parent)
            {
                return;
            }
            if (raised)
            {
                int shopIndex = _root.GetSiblingIndex();
                _lueurContainer.SetSiblingIndex(_lueurContainer.GetSiblingIndex() < shopIndex ? shopIndex : shopIndex + 1);
            }
            else
            {
                _lueurContainer.SetSiblingIndex(_lueurOriginalIndex);
            }
        }

        /// <summary>Mirrors the fertilizer panel: puts the "Next round" box at +<paramref name="sidePanelCenterX"/> from the screen center (the fertilizers sit at -that), so both side panels are equally far from the middle.</summary>
        public void SetSidePanelCenterX(float sidePanelCenterX)
        {
            _sidePanelCenterX = sidePanelCenterX;
            if (_bagButtonRect != null)
            {
                _bagButtonRect.anchoredPosition = new Vector2(-sidePanelCenterX, SeedBagY);
            }
            if (_zoom != null)
            {
                _zoom.PlacePanels = PlaceSidePanels;
                _zoom.UnzoomedPanelX = sidePanelCenterX;
                _zoom.RestorePanels = RestoreBoardPanels;
            }
            _upcomingEncounterBox.anchorMin = new Vector2(0.5f, 0.5f);
            _upcomingEncounterBox.anchorMax = new Vector2(0.5f, 0.5f);
            _upcomingEncounterBox.anchoredPosition = new Vector2(sidePanelCenterX, 0f);
        }

        private RectTransform _fertilizerPanel;
        private GameObject _shopMenuButton;
        private RectTransform _bagButtonRect;
        // Just under the fertilizer panel (centered on the screen's height): its bottom edge, a gap, then the button's own half height.
        private const float SeedBagY = -(ModifierPanelView.PanelHeight * 0.5f) - 8f - 28f;

        /// <summary>The Menu button the shop shows under its Seed bag button (the board's own Menu button sits in the left column, under the shop).</summary>
        public void SetShopMenuButton(GameObject button)
        {
            _shopMenuButton = button;
        }

        private bool _shopMenuWanted;

        /// <summary>Takes the shop's Menu button away at once (it sits above every overlay, the page turn included, so it must go before the page comes down).</summary>
        public void HideShopMenuNow()
        {
            _shopMenuWanted = false;
            if (_shopMenuButton != null) { _shopMenuButton.SetActive(false); }
        }

        /// <summary>While this returns true (the Seed bag screen is open) the shop's Menu button steps aside: it would sit on top of that screen.</summary>
        public Func<bool> MenuHiddenWhen;
        private float _boardPanelY;
        private float _boardPollenX;
        private float _boardPollenY;
        private float _boardPanelX;
        private float _boardPollenScale = 1f;

        /// <summary>
        /// The fertilizer panel and the Pollen counter are built by GameBootstrap, outside the shop. The shop moves them (centered vertically,
        /// panels mirrored) while it is open, and puts them back at their board places (panel's height <paramref name="boardPanelY"/>, Pollen at
        /// <paramref name="boardPollenX"/>) when it closes.
        /// </summary>
        public void SetBoardPanels(RectTransform fertilizerPanel, float boardPanelX, float boardPanelY, float boardPollenX, float boardPollenY, float boardPollenScale)
        {
            _fertilizerPanel = fertilizerPanel;
            _boardPanelY = boardPanelY;
            _boardPollenX = boardPollenX;
            _boardPollenY = boardPollenY;
            _boardPanelX = boardPanelX;
            _boardPollenScale = boardPollenScale;
        }

        private void RestoreBoardPanels()
        {
            if (_bagButtonRect != null)
            {
                _bagButtonRect.anchoredPosition = new Vector2(-_sidePanelCenterX, SeedBagY);
            }
            if (_shopMenuButton != null)
            {
                _shopMenuWanted = false;
                _shopMenuButton.SetActive(false);
            }
            if (_fertilizerPanel != null)
            {
                _fertilizerPanel.anchoredPosition = new Vector2(_boardPanelX, _boardPanelY);
            }
            if (_lueurContainer != null)
            {
                _lueurContainer.pivot = new Vector2(0f, 0.5f);
                _lueurContainer.anchoredPosition = new Vector2(_boardPollenX, _boardPollenY);
                _lueurContainer.localScale = Vector3.one * _boardPollenScale;
            }
        }

        private void PlaceSidePanels(float centerX)
        {
            if (_bagButtonRect != null)
            {
                _bagButtonRect.anchoredPosition = new Vector2(-centerX, SeedBagY);
            }
            if (_shopMenuButton != null)
            {
                // Under the Seed bag button, same size, in the same column as the fertilizer panel.
                var menuRect = (RectTransform)_shopMenuButton.transform;
                menuRect.anchorMin = new Vector2(0.5f, 0.5f);
                menuRect.anchorMax = new Vector2(0.5f, 0.5f);
                menuRect.pivot = new Vector2(0.5f, 0.5f);
                menuRect.sizeDelta = new Vector2(ModifierPanelView.PanelWidth, 56f);
                menuRect.anchoredPosition = new Vector2(-centerX, SeedBagY - 56f - 8f);
                _shopMenuWanted = true;
                _shopMenuButton.SetActive(!(MenuHiddenWhen != null && MenuHiddenWhen()));
            }
            if (_fertilizerPanel != null)
            {
                _fertilizerPanel.anchoredPosition = new Vector2(-centerX, 0f);
            }
            _upcomingEncounterBox.anchoredPosition = new Vector2(centerX, _upcomingEncounterBox.anchoredPosition.y);
            if (_lueurContainer != null)
            {
                // Above the fertilizer panel on the left, nearer to where the counter sits on the board (the "Coming up" box is on the right).
                _lueurContainer.pivot = new Vector2(0.5f, 0.5f);
                _lueurContainer.anchoredPosition = new Vector2(-centerX, UpcomingBoxTopY + LueurAboveBoxClearance);
                _lueurContainer.localScale = Vector3.one;
            }
        }

        /// <summary>The "Next round" enemy preview box (see OverlayLift).</summary>
        public RectTransform UpcomingBox
        {
            get { return _upcomingEncounterBox; }
        }

        /// <summary>While a seed choice is shown on the shop screen, the shelves (Blister, Workshop) and their buttons step aside; the backdrop and tablets stay.</summary>
        /// <summary>Where the two shelves stand (relative to the screen's middle) as of the last Refresh, so a choice can rest on the very same ones.</summary>
        public ShelfLayout GetShelfLayout()
        {
            return _shelfLayout;
        }

        public void SetSelectionMode(bool on)
        {
            foreach (var part in new Component[] { _blisterPlaque, _blisterCardsContainer, _blisterShelf, _upgradePlaque, _upgradeCardsContainer, _workshopShelf, _rerollButton, _leaveButton })
            {
                if (part != null)
                {
                    part.gameObject.SetActive(!on);
                }
            }
        }

        /// <summary>
        /// Keyboard/controller entry: while nothing is focused, the first arrow / d-pad press lands on the first buyable item of the shop
        /// (mouse users never see a focus halo they did not ask for).
        /// </summary>
        private void Update()
        {
            if (EventSystem.current != null)
            {
                CancelArmedItemOnOutsideTap();
            }
            if (_shopMenuButton != null && _shopMenuWanted)
            {
                bool menuVisible = !(MenuHiddenWhen != null && MenuHiddenWhen());
                if (_shopMenuButton.activeSelf != menuVisible)
                {
                    _shopMenuButton.SetActive(menuVisible);
                }
            }
            if (_root == null || !_root.gameObject.activeInHierarchy || EventSystem.current == null || EventSystem.current.currentSelectedGameObject != null)
            {
                return;
            }
            if (Mathf.Abs(Input.GetAxisRaw("Horizontal")) < 0.5f && Mathf.Abs(Input.GetAxisRaw("Vertical")) < 0.5f)
            {
                return;
            }
            foreach (var row in new[] { _blisterCardsContainer, _upgradeCardsContainer })
            {
                for (int i = 0; row != null && row.gameObject.activeInHierarchy && i < row.childCount; i++)
                {
                    var button = row.GetChild(i).GetComponent<Button>();
                    if (button != null && button.interactable)
                    {
                        EventSystem.current.SetSelectedGameObject(button.gameObject, new AxisEventData(EventSystem.current));
                        return;
                    }
                }
            }
        }

        public void Show(RunManager run)
        {
            SetSelectionMode(false);
            // Nothing may be open when the shop appears (a tooltip left from the round, or one a resting pointer would trigger).
            if (_tooltip != null) { _tooltip.Hide(); }
            _root.gameObject.SetActive(true);
            SfxManager.DuckPad(true);
            StartCoroutine(PlayEntranceLight());
            SetSharedLueurRaised(true);
            Refresh(run);
            StartCoroutine(PlayCardsEntrance());
            if (_lueurPulseCoroutine == null)
            {
                _lueurPulseCoroutine = StartCoroutine(PulseLueurLabel());
            }
        }

        /// <summary>Entering the shop: the stall fades in from the round and a warm light washes over it, then fades.</summary>
        private System.Collections.IEnumerator PlayEntranceLight()
        {
            if (MotionSettings.Reduced)
            {
                yield break;
            }
            var group = _root.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = _root.gameObject.AddComponent<CanvasGroup>();
            }
            var light = UIFactory.CreatePanel(_root, "EntranceLight", new Color(1f, 0.86f, 0.5f, 0.45f));
            light.raycastTarget = false;
            UIFactory.StretchFull(light.rectTransform);
            light.rectTransform.SetAsLastSibling();
            group.alpha = 0f;
            const float Duration = 0.7f;
            float t = 0f;
            while (t < Duration)
            {
                t += GameSpeed.AnimationDelta;
                float p = Mathf.Clamp01(t / Duration);
                group.alpha = Mathf.Clamp01(p / 0.4f);
                var c = light.color;
                c.a = 0.45f * (1f - p) * (1f - p);
                light.color = c;
                yield return null;
            }
            group.alpha = 1f;
            Destroy(light.gameObject);
        }

        private const float EntranceStagger = 0.07f;
        private const float EntranceDuration = 0.32f;

        /// <summary>The shop "opens": every card pops in from small with a little overshoot, one after the other, Blister first then the Casino.</summary>
        private System.Collections.IEnumerator PlayCardsEntrance()
        {
            if (MotionSettings.Reduced)
            {
                yield break;
            }
            var cards = new List<RectTransform>();
            foreach (var container in new[] { _blisterCardsContainer, _upgradeCardsContainer })
            {
                if (container == null)
                {
                    continue;
                }
                for (int i = 0; i < container.childCount; i++)
                {
                    cards.Add((RectTransform)container.GetChild(i));
                }
            }
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].localScale = Vector3.zero;
            }
            float elapsed = 0f;
            float total = EntranceDuration + EntranceStagger * cards.Count;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] == null)
                    {
                        continue;
                    }
                    float p = Mathf.Clamp01((elapsed - i * EntranceStagger) / EntranceDuration);
                    // 0 -> 1.12 -> 1: quick pop with overshoot.
                    float s = p < 0.65f ? Mathf.Lerp(0f, 1.12f, p / 0.65f) : Mathf.Lerp(1.12f, 1f, (p - 0.65f) / 0.35f);
                    cards[i].localScale = new Vector3(s, s, 1f);
                }
                yield return null;
            }
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null)
                {
                    cards[i].localScale = Vector3.one;
                }
            }
        }

        public void Hide()
        {
            SfxManager.DuckPad(false);
            DisarmShelfItem();
            _root.gameObject.SetActive(false);
            SetSharedLueurRaised(false);
            if (_lueurPulseCoroutine != null)
            {
                StopCoroutine(_lueurPulseCoroutine);
                _lueurPulseCoroutine = null;
            }
            if (_purchasePopCoroutine != null)
            {
                StopCoroutine(_purchasePopCoroutine);
                _purchasePopCoroutine = null;
            }
            // Back to the board's small chip (not full size): the counter is shared with the board's HUD.
            _lueurContainer.localScale = Vector3.one * _boardPollenScale;
        }

        /// <summary>Continuous sine-wave scale wobble on the Lueur readout. Runs only while the shop is open, started/stopped by Show/Hide.</summary>
        private System.Collections.IEnumerator PulseLueurLabel()
        {
            if (MotionSettings.Reduced)
            {
                yield break;
            }
            while (true)
            {
                float scale = 1f + LueurPulseAmplitude * Mathf.Sin(Time.time * LueurPulseSpeed);
                _lueurContainer.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
        }

        /// <summary>Distance (in the shop root's units) between the fertilizer tablet's right edge and the "Coming up" tablet's left edge; 0 when they cannot be measured.</summary>
        private float MeasureGapBetweenTablets()
        {
            if (_fertilizerPanel == null || _upcomingEncounterBox == null || _root == null)
            {
                return 0f;
            }
            var corners = new Vector3[4];
            _fertilizerPanel.GetWorldCorners(corners);
            float leftTabletRight = _root.InverseTransformPoint(corners[3]).x;
            _upcomingEncounterBox.GetWorldCorners(corners);
            float rightTabletLeft = _root.InverseTransformPoint(corners[0]).x;
            return rightTabletLeft - leftTabletRight;
        }

        /// <summary>Rebuilds every card from the run's current shop state — called on Show and after every purchase/reroll so prices, affordability and "sold" states stay accurate.</summary>
        public void Refresh(RunManager run)
        {
            NumberRoll.Set(_lueurLabel, run.Lueur);
            BuildUpcomingEncounterPreview(run);

            float gap = 2f * (Mathf.Abs(_sidePanelCenterX) - ModifierPanelView.PanelWidth * 0.5f) - 24f;
            _itemSize = Mathf.Clamp((gap - 3f * PreferredItemSpacing) / 4f, MinItemSize, MaxItemSize);
            _itemSpacing = Mathf.Clamp((gap - 4f * _itemSize) / 3f, MinItemSpacing, MaxItemSpacing);
            _blisterCardsContainer.GetComponent<HorizontalLayoutGroup>().spacing = _itemSpacing;
            float rowHeight = BuildBlisterCards(run);
            // The whole display is centered on the screen, between the two tablets, which sit at the same height.
            float blockHeight = 2f * (SectionLabelHeight + LabelToCardsGap + rowHeight + ShelfDepth) + SectionGap;
            float top = blockHeight * 0.5f;
            float shelfWidth = 2f * (Mathf.Abs(_sidePanelCenterX) - ModifierPanelView.PanelWidth * 0.5f) - ShelfEdgeMargin;
            // What is on screen decides: the shelves stop short of the two tablets' real inner edges, whatever their real width.
            float measuredGap = MeasureGapBetweenTablets();
            if (measuredGap > 200f)
            {
                shelfWidth = measuredGap - ShelfEdgeMargin;
            }
            _blisterPlaque.anchoredPosition = new Vector2(0f, top + PlaqueLift);
            _shelfLayout = new ShelfLayout { FirstShelfY = top - LabelToCardsGap - rowHeight - 5f, SecondShelfY = top - SectionLabelHeight - LabelToCardsGap - rowHeight - ShelfDepth - SectionGap - LabelToCardsGap - rowHeight - 5f, Width = shelfWidth };
            _blisterCardsContainer.anchoredPosition = new Vector2(0f, top - LabelToCardsGap);
            _blisterShelf.anchoredPosition = new Vector2(0f, top - LabelToCardsGap - rowHeight - 5f);
            float secondTop = top - SectionLabelHeight - LabelToCardsGap - rowHeight - ShelfDepth - SectionGap;
            _upgradePlaque.anchoredPosition = new Vector2(0f, secondTop + PlaqueLift);
            _upgradeCardsContainer.anchoredPosition = new Vector2(0f, secondTop - LabelToCardsGap);
            _workshopShelf.anchoredPosition = new Vector2(0f, secondTop - LabelToCardsGap - rowHeight - 5f);
            // The shelves run exactly from one tablet to the other, so the tablets read as the ends of one display case.
            _blisterShelf.sizeDelta = new Vector2(shelfWidth, 16f);
            _workshopShelf.sizeDelta = new Vector2(shelfWidth, 16f);

            ClearChildren(_upgradeCardsContainer);
            _upgradeCardsContainer.GetComponent<HorizontalLayoutGroup>().spacing = _itemSpacing;
            for (int i = 0; i < run.ShopUpgradeSlots.Count; i++)
            {
                BuildUpgradeCard(run, i);
            }

            int rerollPrice = run.GetRerollPrice();
            // "Reroll <Pollen icon> 5": the currency is the icon, not parentheses.
            InlineIconLabel.Set(_rerollLabel, Loc.T("shop.reroll", rerollPrice), VisualDefaults.PollenSprite);
            _rerollButton.interactable = run.PendingUpgrade == null && run.Lueur >= rerollPrice;
            _leaveButton.interactable = run.PendingUpgrade == null;
        }

        private static void ClearChildren(RectTransform container)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Destroy(container.GetChild(i).gameObject);
            }
        }

        /// <summary>
        /// Rebuilds the "Prochain combat" grid from run.UpcomingEncounterIds — one mini icon + full-HP label
        /// per enemy the next round will contain, same sprite lookup as HudView's own enemy band (see
        /// HudView.EnemyIconSprite). One column (reads as a plain vertical stack) while count&lt;=2, two
        /// columns side by side beyond that so a busier round spreads horizontally instead of just shrinking
        /// vertically forever. Shows EnemyCatalog's base MaxHp rather than any live EnemyInstance's HP, since
        /// the round hasn't been built yet (no EnemyInstance exists for it) while the shop is open. Hides the
        /// whole box when the next round has no authored encounter (plain quota round) or doesn't exist
        /// (last round of the run). The box itself stays a fixed size (UpcomingBoxWidth x UpcomingBoxHeight,
        /// matching ModifierPanelView exactly) — rather than clip a round with more enemies than fit at full
        /// size (encounters go up to 6, see EncounterCatalog), each cell scales down together just enough
        /// that the whole grid still fits the box's fixed content height, down to UpcomingMinIconSize.
        /// </summary>
        private void BuildUpcomingEncounterPreview(RunManager run)
        {
            var upcoming = run.UpcomingEncounterIds;
            _upcomingEncounterBox.gameObject.SetActive(upcoming.Count > 0);
            if (upcoming.Count == 0)
            {
                return;
            }

            int nextRound = run.CurrentRoundNumber + 1;
            _upcomingRoundLabel.text = run.IsEndless ? "Round " + nextRound : "Round " + nextRound + "/" + run.Challenge.RoundCount;

            var nextWeather = run.NextWeather;
            _weatherRow.gameObject.SetActive(nextWeather.HasValue);
            if (nextWeather.HasValue)
            {
                _weatherIcon.sprite = VisualDefaults.GetWeatherSprite(nextWeather.Value);
                _weatherIcon.enabled = _weatherIcon.sprite != null;
                var weatherId = nextWeather.Value;
                _weatherNameLabel.text = DescriptionTextFormatter.ColorizeFlowers(VisualDefaults.GetWeatherName(weatherId, run.NextWeatherColor));
                // "Pollen" in a weather's effect is the Pollen icon (see InlineIconLabel).
                InlineIconLabel.Set(_weatherEffectLabel, weatherId == WeatherId.Clear
                    ? "Nothing to plan around."
                    : DescriptionTextFormatter.ColorizeOnLight(VisualDefaults.GetWeatherDescription(weatherId, run.NextWeatherColor, run.WeatherIntensity), 12), VisualDefaults.PollenSprite);
            }

            int count = upcoming.Count;
            int columns = 3;
            int rows = (count + columns - 1) / columns;
            float availableHeight = UpcomingBoxHeight - UpcomingBannerHeight - UpcomingBoxTopPadding - UpcomingBoxBottomPadding - WeatherRowHeight - 20f; // room for the divider line under the last row of enemies (and their drop shadow)
            float maxSlotHeight = (availableHeight - (rows - 1) * UpcomingRowGap) / rows;
            float maxSlotWidth = (UpcomingSlotWidth - (columns - 1) * UpcomingRowGap) / columns;
            float iconSize = Mathf.Max(UpcomingMinIconSize, Mathf.Min(UpcomingIconSize, maxSlotHeight, maxSlotWidth));

            _upcomingEncounterGrid.constraintCount = columns;
            _upcomingEncounterGrid.cellSize = new Vector2(iconSize, iconSize);
            _upcomingEncounterGrid.spacing = new Vector2(UpcomingRowGap, UpcomingRowGap);

            ClearChildren(_upcomingEncounterRow);
            for (int i = 0; i < upcoming.Count; i++)
            {
                var slot = UIFactory.CreateUIObject("UpcomingSlot" + i, _upcomingEncounterRow);

                var def = EnemyCatalog.Get(upcoming[i]);
                var icon = UIFactory.CreatePanel(slot, "Sprite" + i, Color.white);
                icon.preserveAspect = true;
                UIFactory.StretchFull(icon.rectTransform);
                UIFactory.AddDropShadow(icon, 4f, 0.4f);
                icon.sprite = HudView.EnemyIconSprite(upcoming[i]);
                SpriteFlipbook.Attach(icon);

                // Same hover-tooltip component as HudView's own enemy band (see EnemyIconView), just fed
                // the base MaxHp here since no EnemyInstance exists yet for a round that isn't built.
                var iconView = icon.gameObject.AddComponent<EnemyIconView>();
                // Same three sections as HudView's tooltip (name, effect, story line), with the HP as a footer at the bottom-right.
                iconView.Init(_tooltip, def.Name, def.Description, def.Lore, "HP " + EncounterCatalog.ScaleHp(def.MaxHp, run.EnemyHpScaleFor(run.CurrentRoundIndex + 1)), def.Role);
            }
        }

        /// <summary>
        /// Builds the Blister row: bare icons standing on the shelf (no card), the price in the top-right corner, the icon itself
        /// is the buy button. Returns the row's height so the Workshop section can be placed below it.
        /// </summary>
        private float BuildBlisterCards(RunManager run)
        {
            ClearChildren(_blisterCardsContainer);
            for (int i = 0; i < run.ShopBlisterSlots.Count; i++)
            {
                // A purchased slot no longer gets an item at all — see PlayBlisterRemoval, which plays its shrink/fade-out
                // on the old item before this rebuild runs — so the row packs down to the remaining ones.
                var slot = run.ShopBlisterSlots[i];
                if (slot == null || slot.Purchased)
                {
                    continue;
                }
                BuildBlisterItem(run, i, slot);
            }
            return _itemSize;
        }

        /// <summary>Share of its cell a tile-upgrade glyph fills in the shop (fertilizer sacks leave margin of their own).</summary>
        public static float UpgradeGlyphShopScale { get { return UITweaks.Current.upgradeGlyphScale; } }

        /// <summary>The glyph pictures are trimmed to their motif (see Design/Icons/fit_glyphs.py: the drawing fills about 92% of its square), so a glyph drawn at this share of
        /// the cell's own glyph scale shows its motif about 70% bigger than the old, mostly transparent images did; it stands on the shelf (its margin under the motif is tiny).</summary>
        public const float UpgradeGlyphFill = 0.84f;
        private const float GlyphBottomMargin = 0.023f;   // share of the glyph image left empty under its motif

        public static void PlaceShopGlyph(RectTransform glyph)
        {
            float size = UpgradeGlyphShopScale * UpgradeGlyphFill;
            float bottom = -GlyphBottomMargin * size;
            glyph.anchorMin = new Vector2(0.5f - size * 0.5f, bottom);
            glyph.anchorMax = new Vector2(0.5f + size * 0.5f, bottom + size);
            glyph.offsetMin = glyph.offsetMax = Vector2.zero;
        }

        private void BuildBlisterItem(RunManager run, int index, ShopSlot slot)
        {
            int price = run.GetBlisterSlotPrice(index);
            bool blocked = slot.Kind == ShopSlotKind.Modifier ? run.ActiveModifiers.Count >= EconomyConstants.MaxActiveModifiers : !run.IsBlisterUpgradeEligible(index);
            bool gardenFull = run.ActiveModifiers.Count >= EconomyConstants.MaxActiveModifiers;
            var item = CreateShelfItem(_blisterCardsContainer, "BlisterSlot_" + index, _itemSize,
                !blocked && run.PendingUpgrade == null, run.Lueur >= price, () => OnBlisterBuyClicked(index), out var artRoot);

            var hover = item.gameObject.AddComponent<HoverTooltip>();
            if (slot.Kind == ShopSlotKind.Modifier)
            {
                var modifierDef = ModifierCatalog.Get(slot.ModifierId);
                var badge = ModifierBadgeFactory.Create(artRoot, modifierDef, _itemSize - 8f, _tooltip, showBackground: false, attachTooltip: false);
                badge.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                badge.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                badge.rectTransform.anchoredPosition = Vector2.zero;
                hover.Init(_tooltip, modifierDef.Name, DescriptionTextFormatter.Colorize(modifierDef.Description, 14),
                    ShopReason(Loc.T("shop.fertilizer", ModifierVisualDefaults.GetRarityLabel(modifierDef.Id) + " · " + ModifierVisualDefaults.GetCategoryLabel(modifierDef.Category)), blocked ? Loc.T("shop.fullWhy", EconomyConstants.MaxActiveModifiers) : null, price - run.Lueur), UITheme.TextMuted);
                // Same card as an owned fertilizer's: rarity box, category pill, and the reason it cannot be bought (blocked or short of Pollen) as a red pill.
                hover.SetModifierCard(modifierDef, blocked ? Loc.T("shop.fullWhy", EconomyConstants.MaxActiveModifiers) : price > run.Lueur ? Loc.T("shop.needPollen", price - run.Lueur) : null);
            }
            else
            {
                var upgradeDef = slot.HiddenUpgrade;
                var sign = UIFactory.CreatePanel(artRoot, "UpgradeSign", Color.white);
                // Just the icon, without the signpost around it.
                sign.sprite = UpgradeVisualDefaults.GetGlyph(upgradeDef.Id) ?? UpgradeVisualDefaults.GetIcon(upgradeDef.Id);
                sign.preserveAspect = true;
                sign.raycastTarget = false;
                // Bigger than before and standing on the shelf (see PlaceShopGlyph).
                PlaceShopGlyph(sign.rectTransform);
                hover.Init(_tooltip, upgradeDef.Name, TileUpgradePreview.Append(DescriptionTextFormatter.Colorize(upgradeDef.Description, 14), upgradeDef.Id),
                    ShopReason(Loc.T("shop.upgrade", UpgradeVisualDefaults.GetRarityLabel(upgradeDef.Rarity), UpgradeVisualDefaults.GetPoolLabel(upgradeDef.Pool).Replace(" Upgrade", "")), blocked ? (gardenFull ? Loc.T("shop.fullWhy", EconomyConstants.MaxActiveModifiers) : Loc.T("shop.unavailableWhy")) : null, price - run.Lueur), UITheme.TextMuted);
                hover.SetUpgradeCard(upgradeDef, blocked ? (gardenFull ? Loc.T("shop.fullWhy", EconomyConstants.MaxActiveModifiers) : Loc.T("shop.unavailableWhy")) : price > run.Lueur ? Loc.T("shop.needPollen", price - run.Lueur) : null);
            }
            string blockedLabel = slot.Kind == ShopSlotKind.Upgrade && !gardenFull ? Loc.T("shop.unavailable") : Loc.T("shop.full", EconomyConstants.MaxActiveModifiers);
            BuildPriceBadge(item, blocked ? blockedLabel : price.ToString(), run.Lueur >= price || blocked, !blocked);
        }

        /// <summary>
        /// One shelf item: an invisible full-size click target (the item IS the button) holding an "art" child the caller fills, with
        /// a hover swell, a keyboard/controller focus halo and tooltip, and a long-press tooltip for touch. A click without enough Pollen
        /// shakes the item instead of buying.
        /// </summary>
        private RectTransform CreateShelfItem(RectTransform container, string name, float size, bool canInteract, bool affordable, Action onClick, out RectTransform artRoot)
        {
            var root = UIFactory.CreatePanel(container, name, new Color(1f, 1f, 1f, 0f));
            root.raycastTarget = true;
            root.rectTransform.sizeDelta = new Vector2(size, size);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = size;
            layout.preferredHeight = size;

            // The item's foot rests on the shelf: a soft contact shadow under it.
            ShelfArt.AddContactShadow(root.rectTransform, size * 0.78f, size * 0.2f, 2f);

            // A soft golden halo behind the item, only visible while it has keyboard/controller focus.
            var halo = UIFactory.CreateSlicedImage(root.rectTransform, "FocusHalo", UISprites.CardBackground);
            halo.color = new Color(0.96f, 0.78f, 0.30f, 0.55f);
            halo.raycastTarget = false;
            halo.rectTransform.anchorMin = Vector2.zero;
            halo.rectTransform.anchorMax = Vector2.one;
            halo.rectTransform.offsetMin = new Vector2(-8f, -8f);
            halo.rectTransform.offsetMax = new Vector2(8f, 8f);
            halo.gameObject.SetActive(false);

            artRoot = UIFactory.CreateUIObject("Art", root.rectTransform);
            UIFactory.StretchFull(artRoot);
            if (!canInteract)
            {
                var group = artRoot.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0.55f;
                group.blocksRaycasts = false;
            }
            var hoverSwell = root.gameObject.AddComponent<ShelfItemHover>();
            hoverSwell.Init(artRoot, halo.gameObject);

            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = root;
            button.transition = Selectable.Transition.None;
            button.interactable = canInteract;
            var rect = root.rectTransform;
            button.onClick.AddListener(() =>
            {
                // Touch: the first tap (or a long press) selects the item and keeps its tooltip up, with "Tap again to buy"; only a second tap on it buys.
                bool longPress = hoverSwell.ConsumeLongPress();
                if (hoverSwell.LastPressWasTouch) // decided by the pointer of this very press: a mouse on a touch laptop buys with one click
                {
                    if (longPress || _armedItem != rect)
                    {
                        ArmShelfItem(rect, hoverSwell, affordable);
                        return;
                    }
                    DisarmShelfItem();
                }
                else if (longPress)
                {
                    return;
                }
                if (!affordable)
                {
                    if (!MotionSettings.Reduced)
                    {
                        StartCoroutine(ShakeCard(rect));
                    }
                    return;
                }
                onClick();
            });
            return rect;
        }

        private RectTransform _armedItem;
        private ShelfItemHover _armedHover;

        private void ArmShelfItem(RectTransform item, ShelfItemHover hover, bool affordable)
        {
            DisarmShelfItem();
            _armedItem = item;
            _armedHover = hover;
            hover.SetArmed(true);
            var tip = item.GetComponent<HoverTooltip>();
            if (tip != null)
            {
                tip.Pin(affordable ? Loc.T("shop.tapAgain") : null);
            }
        }

        private void DisarmShelfItem()
        {
            if (_armedItem != null)
            {
                var tip = _armedItem.GetComponent<HoverTooltip>();
                if (tip != null)
                {
                    tip.Unpin();
                }
                if (_armedHover != null)
                {
                    _armedHover.SetArmed(false);
                }
            }
            _armedItem = null;
            _armedHover = null;
        }

        /// <summary>A tap anywhere that is not on the selected item cancels the selection.</summary>
        private void CancelArmedItemOnOutsideTap()
        {
            if (_armedItem == null)
            {
                return;
            }
            Vector2 position;
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
            {
                position = Input.GetTouch(0).position;
            }
            else if (Input.GetMouseButtonDown(0))
            {
                position = Input.mousePosition;
            }
            else
            {
                return;
            }
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, results);
            foreach (var hit in results)
            {
                if (hit.gameObject.transform.IsChildOf(_armedItem))
                {
                    return;
                }
            }
            DisarmShelfItem();
        }

        /// <summary>A tooltip subtitle that says why an item cannot be bought right now (a blocked state, or the Pollen still missing), else the plain category line.</summary>
        private static string ShopReason(string category, string blockedWhy, int missingPollen)
        {
            if (!string.IsNullOrEmpty(blockedWhy))
            {
                return blockedWhy;
            }
            return missingPollen > 0 ? Loc.T("shop.needPollen", missingPollen) : category;
        }

        /// <summary>The price tag in an item's top-right corner: Pollen icon + number (red when the player cannot pay), or just a word ("Full (4)", "Sold").</summary>
        private void BuildPriceBadge(RectTransform item, string label, bool affordable, bool showIcon)
        {
            // The price is plain lettering over the item's head, like the Pollen counter: a Pollen icon and a thick-outlined number (no box).
            var tweaks = UITweaks.Current;
            var tag = UIFactory.CreateUIObject("Price", item);
            tag.anchorMin = new Vector2(0.5f, 1f);
            tag.anchorMax = new Vector2(0.5f, 1f);
            tag.pivot = new Vector2(0.5f, 0f);
            tag.anchoredPosition = tweaks.priceTagOffset;
            tag.localRotation = Quaternion.Euler(0f, 0f, tweaks.priceTagRotation);
            if (tweaks.priceShowBackground)
            {
                var back = tag.gameObject.AddComponent<Image>();
                back.sprite = UISprites.CardBackground;
                back.type = Image.Type.Sliced;
                back.color = tweaks.priceTagColor;
                back.raycastTarget = false;
                UIFactory.AddThickOutline(back, tweaks.priceTagOutline);
            }
            var layout = tag.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 2f;
            layout.padding = new RectOffset(6, 6, 2, 2);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            // Every tag has the same fixed height and its contents are centered in it (a word-only tag such as "Full (4)" or "Sold" has no icon to hold it up,
            // and a tag sized by its contents stood on its bottom edge with its text higher than its neighbors' numbers).
            layout.childForceExpandHeight = true;
            var fitter = tag.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            tag.sizeDelta = new Vector2(tag.sizeDelta.x, Mathf.Max(UITheme.Scaled(tweaks.priceTagFontSize) * 1.35f, tweaks.priceTagIconSize) + 6f);

            if (showIcon && VisualDefaults.PollenSprite != null)
            {
                var icon = UIFactory.CreatePanel(tag, "PriceIcon", Color.white);
                icon.sprite = VisualDefaults.PollenSprite;
                SpriteFlipbook.Attach(icon, "Icons");
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                // Not color alone: an unaffordable price also has a faded Pollen icon (and the tooltip says how much is missing).
                icon.color = affordable ? Color.white : new Color(1f, 1f, 1f, 0.5f);
                var iconLayout = icon.gameObject.AddComponent<LayoutElement>();
                iconLayout.preferredWidth = tweaks.priceTagIconSize;
                iconLayout.preferredHeight = tweaks.priceTagIconSize;
            }
            var text = UIFactory.CreateText(tag, "PriceLabel", label, tweaks.priceTagFontSize, affordable ? tweaks.priceTextColor : tweaks.priceTextUnaffordable);
            text.raycastTarget = false;
            // Never wrap: "Full (4)" is wider than a number, and a tag that wraps into two lines grows upward from its bottom edge (the middle slot's price stood higher).
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.alignment = TextAnchor.MiddleCenter;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = tweaks.priceTagOutline;
            outline.effectDistance = new Vector2(2.5f, -2.5f);
        }

        // Workshop items: four of them must fit between the two side panels (fertilizers left, next round right).
        private static float MaxItemSize { get { return UITweaks.Current.shopItemMaxSize; } }
        private static float PreferredItemSpacing { get { return UITweaks.Current.shopItemPreferredSpacing; } }
        private static float MinItemSize { get { return UITweaks.Current.shopItemMinSize; } }
        private static float MinItemSpacing { get { return UITweaks.Current.shopItemMinSpacing; } }
        private static float MaxItemSpacing { get { return UITweaks.Current.shopItemMaxSpacing; } }
        // Recomputed on every Refresh from the room left between the two tablets, so a narrower screen shrinks the items instead of overlapping the tablets.
        private ShelfLayout _shelfLayout;
        private float _itemSize = 100f; // recomputed from UITweaks at every Refresh (Resources cannot be read in a field initializer)
        private float _itemSpacing = 32f;

        private void BuildUpgradeCard(RunManager run, int index)
        {
            var slot = run.ShopUpgradeSlots[index];
            if (slot == null)
            {
                return;
            }
            var def = slot.HiddenUpgrade;
            bool isService = def.Id == UpgradeId.Compost || def.Id == UpgradeId.Forge || def.Id == UpgradeId.Transplant;

            int price = run.GetUpgradeSlotPrice(index);
            bool beltFull = def.Id == UpgradeId.ToolPack && !run.HasFreeToolSlot;
            bool bagTooSmall = def.Id == UpgradeId.Compost && run.Deck.DeckCount <= DeckManager.MinDeckSize;
            bool nothingToMove = def.Id == UpgradeId.Transplant && !run.HasTransplantableUpgrade();
            bool blocked = beltFull || bagTooSmall || nothingToMove;
            var item = CreateShelfItem(_upgradeCardsContainer, "UpgSlot_" + index, _itemSize,
                !slot.Purchased && !blocked && run.PendingUpgrade == null, run.Lueur >= price, () => OnUpgradeBuyClicked(index), out var artRoot);

            // Every Workshop object is its own picture (the Forge is a plain anvil: its upgrades are chosen after buying).
            var art = UIFactory.CreatePanel(artRoot, "Picture", Color.white);
            art.sprite = UpgradeVisualDefaults.GetWorkshopArt(def.Id == UpgradeId.Forge ? "Anvil" : def.Id.ToString());
            art.preserveAspect = true;
            art.raycastTarget = false;
            UIFactory.StretchFull(art.rectTransform);
            AddScrawledName(artRoot, def.Name, index);
            // Hover: the whole description.
            var hover = item.gameObject.AddComponent<HoverTooltip>();
            string body = def.Description;
            string why = beltFull ? "Your tool belt is full (use a tool first)." : bagTooSmall ? Loc.T("shop.minBagWhy") : nothingToMove ? "No seed of your bag carries a tile upgrade yet." : null;
            hover.Init(_tooltip, def.Name, DescriptionTextFormatter.Colorize(body, 14),
                ShopReason(Loc.T(isService ? "shop.workshopService" : "shop.workshopPack"), why, slot.Purchased ? 0 : price - run.Lueur), UITheme.TextMuted);

            string label = slot.Purchased ? Loc.T("shop.sold") : beltFull ? Loc.T("shop.unavailable") : bagTooSmall ? Loc.T("shop.minBag") : nothingToMove ? Loc.T("shop.unavailable") : price.ToString();
            BuildPriceBadge(item, label, run.Lueur >= price || slot.Purchased || blocked, !slot.Purchased && !blocked);
        }

        /// <summary>The object's name scrawled in crayon across the bottom of its picture: ink letters with a paper-coloured halo, a little crooked, doubled by a faint pencil stroke (decorative, no motion).</summary>
        private static void AddScrawledName(RectTransform artRoot, string name, int seed)
        {
            if (string.IsNullOrEmpty(name)) { return; }
            float tilt = ((seed * 37) % 7 - 3) * 1.6f;   // -4.8..4.8 degrees, always the same for a slot
            for (int pass = 0; pass < 2; pass++)
            {
                bool pencil = pass == 0;
                var text = UIFactory.CreateText(artRoot, pencil ? "NamePencil" : "Name", name, 17, pencil ? new Color(UITheme.Ink.r, UITheme.Ink.g, UITheme.Ink.b, 0.45f) : UITheme.Ink, TextAnchor.MiddleCenter);
                text.raycastTarget = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 9;
                text.resizeTextMaxSize = text.fontSize;
                text.fontStyle = FontStyle.Bold;
                var rt = text.rectTransform;
                rt.anchorMin = new Vector2(0f, 0.02f);
                rt.anchorMax = new Vector2(1f, 0.36f);
                rt.offsetMin = new Vector2(2f, 0f);
                rt.offsetMax = new Vector2(-2f, 0f);
                rt.localRotation = Quaternion.Euler(0f, 0f, tilt + (pencil ? 1.4f : 0f));
                rt.anchoredPosition += pencil ? new Vector2(1.5f, -1.5f) : Vector2.zero;
                if (!pencil)
                {
                    var halo = text.gameObject.AddComponent<Outline>();
                    halo.effectColor = new Color(UITheme.Background.r, UITheme.Background.g, UITheme.Background.b, 0.95f);
                    halo.effectDistance = new Vector2(1.5f, -1.5f);
                }
            }
        }

        private void OnRerollClicked()
        {
            if (RerollRequested != null)
            {
                RerollRequested();
            }
        }

        private void OnLeaveClicked()
        {
            // Whatever tooltip a touch left up (a selected item, a pinned hint) goes away with the shop.
            DisarmShelfItem();
            if (_tooltip != null)
            {
                _tooltip.Hide();
            }
            if (LeaveRequested != null)
            {
                LeaveRequested();
            }
        }

        private void OnBlisterBuyClicked(int index)
        {
            if (BlisterBuyRequested != null)
            {
                BlisterBuyRequested(index);
            }
        }

        private void OnUpgradeBuyClicked(int index)
        {
            if (UpgradeBuyRequested != null)
            {
                UpgradeBuyRequested(index);
            }
        }


        /// <summary>Short, decaying side-to-side shake on a card clicked without enough Lueur to afford it — same technique as HandView.ShakeSlot.</summary>
        private System.Collections.IEnumerator ShakeCard(RectTransform rect)
        {
            Vector2 originalPos = rect.anchoredPosition;
            float t = 0f;
            while (t < CantAffordShakeDuration)
            {
                t += Time.deltaTime;
                float progress = Mathf.Clamp01(t / CantAffordShakeDuration);
                float damping = 1f - progress;
                float offsetX = Mathf.Sin(progress * CantAffordShakeCycles * Mathf.PI * 2f) * CantAffordShakeMagnitude * damping;
                rect.anchoredPosition = originalPos + new Vector2(offsetX, 0f);
                yield return null;
            }
            rect.anchoredPosition = originalPos;
        }

        /// <summary>Quick overshoot scale pop on the Lueur readout, played on a successful purchase — pauses the ambient PulseLueurLabel wobble for its duration (both drive the same localScale) and resumes it afterward.</summary>
        public void PlayPurchasePop()
        {
            SfxManager.Play(SfxId.Buy);
            if (MotionSettings.Reduced)
            {
                return;
            }
            if (_purchasePopCoroutine != null)
            {
                StopCoroutine(_purchasePopCoroutine);
            }
            _purchasePopCoroutine = StartCoroutine(PurchasePopRoutine());
        }

        // Stopped when the shop closes: a pop still running then would reset the board's small Pollen chip to full size and restart the shop's wobble on it.
        private Coroutine _purchasePopCoroutine;

        private System.Collections.IEnumerator PurchasePopRoutine()
        {
            bool wasPulsing = _lueurPulseCoroutine != null;
            if (wasPulsing)
            {
                StopCoroutine(_lueurPulseCoroutine);
                _lueurPulseCoroutine = null;
            }
            float t = 0f;
            while (t < PurchasePopDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / PurchasePopDuration);
                float scale = p < PurchasePopPeakFraction
                    ? Mathf.Lerp(1f, PurchasePopPeakScale, p / PurchasePopPeakFraction)
                    : Mathf.Lerp(PurchasePopPeakScale, 1f, (p - PurchasePopPeakFraction) / (1f - PurchasePopPeakFraction));
                _lueurContainer.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
            _lueurContainer.localScale = Vector3.one;
            _purchasePopCoroutine = null;
            if (wasPulsing)
            {
                _lueurPulseCoroutine = StartCoroutine(PulseLueurLabel());
            }
        }

        /// <summary>
        /// Shrinks and fades out a just-bought Blister card in place, then calls <paramref name="onComplete"/>
        /// (the caller's own post-purchase Refresh/follow-up dispatch) once it's done — so the player sees the
        /// bought card actually leave instead of just flipping to a disabled "Sold" state, and the row only
        /// recenters (via BuildBlisterCards skipping Purchased slots) once that departure has played out.
        /// Falls back to calling onComplete immediately if the card can't be found (e.g. already gone).
        /// </summary>
        /// <summary>The shelf item of Blister slot <paramref name="index"/> as it stands now (before the row is rebuilt), or null.</summary>
        /// <summary>The shop's Seed bag button (where a seed won in a pack flies to), or null before the shop is built.</summary>
        public RectTransform SeedBagButton
        {
            get { return _bagButtonRect; }
        }

        public RectTransform GetBlisterItem(int index)
        {
            return _blisterCardsContainer.Find("BlisterSlot_" + index) as RectTransform;
        }

        public void PlayBlisterRemoval(int index, Action onComplete)
        {
            var cardTransform = _blisterCardsContainer.Find("BlisterSlot_" + index) as RectTransform;
            if (cardTransform == null)
            {
                onComplete();
                return;
            }
            if (MotionSettings.Reduced)
            {
                onComplete();
                return;
            }
            StartCoroutine(BlisterRemoveRoutine(cardTransform, onComplete));
        }

        private System.Collections.IEnumerator BlisterRemoveRoutine(RectTransform cardRect, Action onComplete)
        {
            var canvasGroup = cardRect.gameObject.AddComponent<CanvasGroup>();
            Vector3 startScale = cardRect.localScale;
            float t = 0f;
            while (t < BlisterRemoveDuration)
            {
                if (cardRect == null)
                {
                    break;
                }
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / BlisterRemoveDuration);
                float scale = Mathf.Lerp(1f, 0f, p);
                cardRect.localScale = startScale * scale;
                canvasGroup.alpha = 1f - p;
                yield return null;
            }
            onComplete();
        }

        /// <summary>Quick vertical flip-reveal on the Casino row, played after a reroll's new cards are already built (Refresh() runs synchronously right after RerollShop(), so there's no window to animate the old ones away) — scales from flat to a slight overshoot to settled, reading as the new cards flipping into place.</summary>
        public void PlayRerollFlip()
        {
            if (MotionSettings.Reduced)
            {
                return;
            }
            StartCoroutine(RerollFlipRoutine());
        }

        private System.Collections.IEnumerator RerollFlipRoutine()
        {
            var rt = _blisterCardsContainer;
            float t = 0f;
            while (t < RerollFlipDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / RerollFlipDuration);
                float scaleY = p < RerollFlipOvershootFraction
                    ? Mathf.Lerp(0f, RerollFlipOvershootScale, p / RerollFlipOvershootFraction)
                    : Mathf.Lerp(RerollFlipOvershootScale, 1f, (p - RerollFlipOvershootFraction) / (1f - RerollFlipOvershootFraction));
                rt.localScale = new Vector3(1f, scaleY, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }
    }
}
