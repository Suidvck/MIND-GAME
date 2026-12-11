using System;
using System.Collections.Generic;
using MindGame.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MindGame.Editor
{
    /// <summary>
    /// Constructs the 1920x1080 placeholder uGUI HUD, Mind-Read Log, Lure Modal, Backroom Combat HUD,
    /// End-State Overlay, EventSystem (InputSystemUIInputModule), and PlaceholderAudioService into the active scene.
    /// </summary>
    public static class UISceneBuilder
    {
        public const string CanvasRootName = "[UI_Canvas]";
        public const string EventSystemRootName = "EventSystem";
        public const string SystemsRootName = "[Systems]";
        public const string AudioPoolChildName = "AudioPool";
        public const string DefaultInputActionsPath =
            "Packages/com.unity.inputsystem/InputSystem/Runtime/Plugins/PlayerInput/DefaultInputActions.inputactions";

        private const int LogRowPoolSize = 24;
        private const int AudioPoolSize = 6;

        private static readonly Color PanelBgColor = new Color(0.08f, 0.10f, 0.14f, 0.90f);
        private static readonly Color SubPanelBgColor = new Color(0.11f, 0.14f, 0.19f, 0.94f);
        private static readonly Color HeaderTextColor = new Color(0.86f, 0.92f, 0.96f, 1f);
        private static readonly Color BodyTextColor = new Color(0.94f, 0.95f, 0.97f, 1f);
        private static readonly Color MutedTextColor = new Color(0.68f, 0.74f, 0.80f, 1f);

        private static readonly Color ButtonNeutralColor = new Color(0.20f, 0.25f, 0.32f, 0.98f);
        private static readonly Color ButtonActionColor = new Color(0.16f, 0.38f, 0.48f, 0.98f);
        private static readonly Color ButtonApproveColor = new Color(0.16f, 0.50f, 0.28f, 0.98f);
        private static readonly Color ButtonLureColor = new Color(0.62f, 0.42f, 0.12f, 0.98f);
        private static readonly Color ButtonDangerColor = new Color(0.68f, 0.16f, 0.16f, 0.98f);

        private static readonly Color SliderBgColor = new Color(0.16f, 0.18f, 0.22f, 1f);
        private static readonly Color SuspicionFillColor = new Color(0.84f, 0.22f, 0.18f, 1f);
        private static readonly Color TrustFillColor = new Color(0.18f, 0.72f, 0.46f, 1f);
        private static readonly Color PlayerHpFillColor = new Color(0.18f, 0.68f, 0.36f, 1f);
        private static readonly Color EnemyHpFillColor = new Color(0.80f, 0.20f, 0.20f, 1f);
        private static readonly Color TelegraphFillColor = new Color(0.95f, 0.74f, 0.16f, 1f);

        [MenuItem("MindGame/Build UI Into Active Scene")]
        public static void BuildUIIntoActiveScene()
        {
            Font legacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (legacyFont == null)
            {
                throw new InvalidOperationException("[UISceneBuilder] Failed to load built-in LegacyRuntime.ttf font.");
            }

            NpcQueueConfigSO queueConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.QueueConfigAssetPath);
            if (queueConfig == null)
            {
                PrototypeAssetGenerator.GenerateDefaultAssets();
                queueConfig = AssetDatabase.LoadAssetAtPath<NpcQueueConfigSO>(PrototypeAssetGenerator.QueueConfigAssetPath);
            }

            if (queueConfig == null)
            {
                throw new InvalidOperationException("[UISceneBuilder] Missing NpcQueueConfig.asset in Assets/_Project/Data/Config/.");
            }

            Scene activeScene = SceneManager.GetActiveScene();
            DestroyExistingUiRoots(activeScene);

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0)
            {
                uiLayer = 5;
            }

            // 1. PlaceholderAudioService on [Systems]
            MindGame.UI.PlaceholderAudioService audioService = BuildOrUpdateAudioService(activeScene);

            // 2. EventSystem with InputSystemUIInputModule
            EventSystem eventSystem = BuildEventSystem();

            // 3. [UI_Canvas] root + controllers
            GameObject canvasGo = new GameObject(CanvasRootName);
            canvasGo.layer = uiLayer;
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            canvasGo.AddComponent<GraphicRaycaster>();

            MindGame.UI.MindGameHUDController hudController = canvasGo.AddComponent<MindGame.UI.MindGameHUDController>();
            MindGame.UI.MindReadLogPanel logPanelController = canvasGo.AddComponent<MindGame.UI.MindReadLogPanel>();
            MindGame.UI.LureBaitModalView lureModalController = canvasGo.AddComponent<MindGame.UI.LureBaitModalView>();
            MindGame.UI.CombatHUDView combatHudController = canvasGo.AddComponent<MindGame.UI.CombatHUDView>();
            MindGame.UI.EndStateOverlayView endOverlayController = canvasGo.AddComponent<MindGame.UI.EndStateOverlayView>();

            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();

            // 4. Top Status Bar (Top-Stretch + HorizontalLayoutGroup)
            GameObject topBarGo = CreateStretchPanel(
                "TopBarPanel",
                canvasRect,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(16f, -124f),
                new Vector2(-16f, -16f),
                PanelBgColor);
            RectTransform topBarRect = topBarGo.GetComponent<RectTransform>();
            HorizontalLayoutGroup topBarHlg = topBarGo.AddComponent<HorizontalLayoutGroup>();
            topBarHlg.padding = new RectOffset(14, 14, 10, 10);
            topBarHlg.spacing = 14f;
            topBarHlg.childAlignment = TextAnchor.MiddleLeft;
            topBarHlg.childControlWidth = true;
            topBarHlg.childControlHeight = true;
            topBarHlg.childForceExpandWidth = false;
            topBarHlg.childForceExpandHeight = true;

            Image zoneBg = CreateLayoutChildPanel("ZoneBadge", topBarRect, new Color(0.14f, 0.34f, 0.48f, 0.96f), 240f, 250f, 0f);
            Text zoneTxt = CreateLabel("ZoneBadgeText", zoneBg.rectTransform, legacyFont, "ZONE: CHECKPOINT", 20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            StretchFull(zoneTxt.rectTransform, 8f, 8f);

            Image npcInfoImg = CreateLayoutChildPanel("NpcInfoBlock", topBarRect, SubPanelBgColor, 420f, 500f, 1.4f);
            RectTransform npcInfoRect = npcInfoImg.rectTransform;
            Text npcQueueAndNameTxt = CreateStretchText(
                "NpcQueueAndNameText",
                npcInfoRect,
                new Vector2(0f, 0.5f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(12f, 2f),
                new Vector2(-12f, -4f),
                legacyFont,
                "NPC 1/2 — Subject",
                22,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                BodyTextColor);
            Text npcCoverTxt = CreateStretchText(
                "NpcCoverStoryText",
                npcInfoRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(12f, 4f),
                new Vector2(-12f, -2f),
                legacyFont,
                "Cover Identity",
                17,
                FontStyle.Normal,
                TextAnchor.MiddleLeft,
                MutedTextColor);

            // Suspicion Bar
            Image suspicionGroupImg = CreateLayoutChildPanel("SuspicionGroup", topBarRect, SubPanelBgColor, 340f, 370f, 1.0f);
            RectTransform suspRect = suspicionGroupImg.rectTransform;
            CreateStretchText(
                "SuspicionTitle",
                suspRect,
                new Vector2(0f, 0.5f),
                new Vector2(0.55f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(12f, 2f),
                new Vector2(-4f, -6f),
                legacyFont,
                "SUSPICION",
                17,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                BodyTextColor);
            Text suspValueTxt = CreateStretchText(
                "SuspicionValueText",
                suspRect,
                new Vector2(0.55f, 0.5f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(4f, 2f),
                new Vector2(-12f, -6f),
                legacyFont,
                "0 / 100",
                18,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                new Color(0.98f, 0.54f, 0.48f, 1f));
            Slider suspSlider = CreateStretchSlider(
                "SuspicionSlider",
                suspRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(12f, 12f),
                new Vector2(-12f, 36f),
                0f,
                100f,
                true,
                SliderBgColor,
                SuspicionFillColor);

            // Trust Bar
            Image trustGroupImg = CreateLayoutChildPanel("TrustGroup", topBarRect, SubPanelBgColor, 340f, 370f, 1.0f);
            RectTransform trustRect = trustGroupImg.rectTransform;
            CreateStretchText(
                "TrustTitle",
                trustRect,
                new Vector2(0f, 0.5f),
                new Vector2(0.55f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(12f, 2f),
                new Vector2(-4f, -6f),
                legacyFont,
                "TRUST",
                17,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                BodyTextColor);
            Text trustValueTxt = CreateStretchText(
                "TrustValueText",
                trustRect,
                new Vector2(0.55f, 0.5f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(4f, 2f),
                new Vector2(-12f, -6f),
                legacyFont,
                "0 / 100",
                18,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                new Color(0.45f, 0.94f, 0.68f, 1f));
            Slider trustSlider = CreateStretchSlider(
                "TrustSlider",
                trustRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(12f, 12f),
                new Vector2(-12f, 36f),
                0f,
                100f,
                true,
                SliderBgColor,
                TrustFillColor);

            // Attention Badge
            Image attentionBg = CreateLayoutChildPanel("AttentionBadge", topBarRect, new Color(0.78f, 0.16f, 0.16f, 0.96f), 270f, 290f, 0.2f);
            Text attentionTxt = CreateLabel("AttentionBadgeText", attentionBg.rectTransform, legacyFont, "LOOKING AT PLAYER", 19, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            StretchFull(attentionTxt.rectTransform, 8f, 8f);

            // 5. Checkpoint Action Panel (Left-Stretch)
            GameObject checkpointPanelGo = CreateStretchPanel(
                "CheckpointActionPanel",
                canvasRect,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(16f, 24f),
                new Vector2(446f, -140f),
                PanelBgColor);
            RectTransform checkpointRect = checkpointPanelGo.GetComponent<RectTransform>();
            VerticalLayoutGroup cpVlg = checkpointPanelGo.AddComponent<VerticalLayoutGroup>();
            cpVlg.padding = new RectOffset(14, 14, 14, 14);
            cpVlg.spacing = 10f;
            cpVlg.childAlignment = TextAnchor.UpperCenter;
            cpVlg.childControlWidth = true;
            cpVlg.childControlHeight = false;
            cpVlg.childForceExpandWidth = true;
            cpVlg.childForceExpandHeight = false;

            List<Button> checkpointButtons = new List<Button>(10);

            CreateLayoutLabel("Header_CheckpointActions", checkpointRect, legacyFont, "CHECKPOINT ACTIONS", 20, FontStyle.Bold, TextAnchor.MiddleLeft, HeaderTextColor, 32f);
            Text heldItemTxt = CreateLayoutLabel("HeldItemStatusText", checkpointRect, legacyFont, "Held Item: None", 17, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.55f, 0.90f, 0.98f, 1f), 28f);

            Button giveHeldBtn = CreateLayoutButton("Btn_GiveHeldItem", checkpointRect, legacyFont, "Give Held Shelf Item", 17, ButtonActionColor, 44f, out _, out _);
            checkpointButtons.Add(giveHeldBtn);

            CreateLayoutLabel("Header_Shelf", checkpointRect, legacyFont, "SHELF MANIPULATION", 16, FontStyle.Bold, TextAnchor.MiddleLeft, MutedTextColor, 26f);
            Button coffeeBtn = CreateLayoutButton("Btn_GiveCoffee", checkpointRect, legacyFont, "Give Coffee", 18, ButtonNeutralColor, 46f, out _, out _);
            Button cigaretteBtn = CreateLayoutButton("Btn_GiveCigarette", checkpointRect, legacyFont, "Give Cigarette", 18, ButtonNeutralColor, 46f, out _, out _);
            Button newspaperBtn = CreateLayoutButton("Btn_GiveNewspaper", checkpointRect, legacyFont, "Give Newspaper", 18, ButtonNeutralColor, 46f, out _, out _);
            checkpointButtons.Add(coffeeBtn);
            checkpointButtons.Add(cigaretteBtn);
            checkpointButtons.Add(newspaperBtn);

            CreateLayoutLabel("Header_Steal", checkpointRect, legacyFont, "STEAL & MIND-READ", 16, FontStyle.Bold, TextAnchor.MiddleLeft, MutedTextColor, 26f);
            Button steal1Btn = CreateLayoutButton("Btn_StealTier1", checkpointRect, legacyFont, "Steal Tier 1 (Surface) [READY]", 17, ButtonActionColor, 52f, out Image steal1Img, out Text steal1Txt);
            Button steal2Btn = CreateLayoutButton("Btn_StealTier2", checkpointRect, legacyFont, "Steal Tier 2 (Personal) [LOCKED]", 17, ButtonNeutralColor, 52f, out Image steal2Img, out Text steal2Txt);
            Button steal3Btn = CreateLayoutButton("Btn_StealTier3", checkpointRect, legacyFont, "Steal Tier 3 (Core) [LOCKED]", 17, ButtonNeutralColor, 52f, out Image steal3Img, out Text steal3Txt);
            checkpointButtons.Add(steal1Btn);
            checkpointButtons.Add(steal2Btn);
            checkpointButtons.Add(steal3Btn);

            CreateLayoutLabel("Header_Decision", checkpointRect, legacyFont, "INTERROGATION DECISION", 16, FontStyle.Bold, TextAnchor.MiddleLeft, MutedTextColor, 26f);
            Button approveBtn = CreateLayoutButton("Btn_Approve", checkpointRect, legacyFont, "Approve (Let Pass)", 18, ButtonApproveColor, 54f, out _, out _);
            Button lureBtn = CreateLayoutButton("Btn_LureToBackroom", checkpointRect, legacyFont, "Lure to Backroom", 18, ButtonLureColor, 54f, out _, out _);
            Button attackPublicBtn = CreateLayoutButton("Btn_AttackPublicRisk", checkpointRect, legacyFont, "Attack Here (Public Risk)", 17, ButtonDangerColor, 54f, out _, out _);
            checkpointButtons.Add(approveBtn);
            checkpointButtons.Add(lureBtn);
            checkpointButtons.Add(attackPublicBtn);

            // 6. Right-Side Mind-Read Log Panel (Right-Stretch)
            GameObject logPanelGo = CreateStretchPanel(
                "MindReadLogPanel",
                canvasRect,
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0.5f),
                new Vector2(-456f, 24f),
                new Vector2(-16f, -140f),
                PanelBgColor);
            RectTransform logPanelRect = logPanelGo.GetComponent<RectTransform>();
            CreateStretchText(
                "Header_MindReadLog",
                logPanelRect,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(14f, -52f),
                new Vector2(-14f, -14f),
                legacyFont,
                "MIND-READ & INTEL LOG",
                20,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                HeaderTextColor);

            GameObject scrollGo = CreateStretchPanel(
                "LogScrollView",
                logPanelRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(12f, 12f),
                new Vector2(-12f, -60f),
                SubPanelBgColor);
            RectTransform scrollRectTransform = scrollGo.GetComponent<RectTransform>();
            ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform));
            viewportGo.transform.SetParent(scrollRectTransform, false);
            RectTransform viewportRect = viewportGo.GetComponent<RectTransform>();
            StretchFull(viewportRect, 6f, 6f);
            viewportGo.AddComponent<RectMask2D>();

            GameObject emptyHintGo = new GameObject("EmptyHintText", typeof(RectTransform));
            emptyHintGo.transform.SetParent(viewportRect, false);
            RectTransform emptyHintRect = emptyHintGo.GetComponent<RectTransform>();
            StretchFull(emptyHintRect, 14f, 14f);
            Text emptyHintTxt = emptyHintGo.AddComponent<Text>();
            emptyHintTxt.font = legacyFont;
            emptyHintTxt.fontSize = 17;
            emptyHintTxt.alignment = TextAnchor.UpperLeft;
            emptyHintTxt.color = MutedTextColor;
            emptyHintTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            emptyHintTxt.verticalOverflow = VerticalWrapMode.Overflow;
            emptyHintTxt.raycastTarget = false;
            emptyHintTxt.text = "Steal personal items while the NPC looks away or is distracted to extract intel.";

            GameObject contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportRect, false);
            RectTransform contentRect = contentGo.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup contentVlg = contentGo.AddComponent<VerticalLayoutGroup>();
            contentVlg.padding = new RectOffset(6, 6, 6, 6);
            contentVlg.spacing = 8f;
            contentVlg.childAlignment = TextAnchor.UpperCenter;
            contentVlg.childControlWidth = true;
            contentVlg.childControlHeight = true;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;

            ContentSizeFitter contentFitter = contentGo.AddComponent<ContentSizeFitter>();
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;

            GameObject[] rowObjects = new GameObject[LogRowPoolSize];
            Image[] rowBackgrounds = new Image[LogRowPoolSize];
            Text[] rowTexts = new Text[LogRowPoolSize];
            for (int i = 0; i < LogRowPoolSize; i++)
            {
                GameObject rowGo = new GameObject($"LogEntry_{i}", typeof(RectTransform));
                rowGo.transform.SetParent(contentRect, false);
                Image rowBg = rowGo.AddComponent<Image>();
                rowBg.color = new Color(0.14f, 0.22f, 0.28f, 0.94f);
                rowBg.raycastTarget = false;

                VerticalLayoutGroup rowVlg = rowGo.AddComponent<VerticalLayoutGroup>();
                rowVlg.padding = new RectOffset(10, 10, 8, 8);
                rowVlg.childAlignment = TextAnchor.UpperLeft;
                rowVlg.childControlWidth = true;
                rowVlg.childControlHeight = true;
                rowVlg.childForceExpandWidth = true;
                rowVlg.childForceExpandHeight = false;

                ContentSizeFitter rowFitter = rowGo.AddComponent<ContentSizeFitter>();
                rowFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                rowFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                GameObject rowTextGo = new GameObject("Text", typeof(RectTransform));
                rowTextGo.transform.SetParent(rowGo.transform, false);
                Text rowTxt = rowTextGo.AddComponent<Text>();
                rowTxt.font = legacyFont;
                rowTxt.fontSize = 16;
                rowTxt.color = BodyTextColor;
                rowTxt.alignment = TextAnchor.UpperLeft;
                rowTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                rowTxt.verticalOverflow = VerticalWrapMode.Overflow;
                rowTxt.raycastTarget = false;
                rowTxt.text = string.Empty;

                rowGo.SetActive(false);
                rowObjects[i] = rowGo;
                rowBackgrounds[i] = rowBg;
                rowTexts[i] = rowTxt;
            }

            // 7. Combat HUD View (Stretch-Safe across 16:9, 16:10, 4:3, 21:9)
            GameObject combatRootGo = CreateStretchPanel(
                "CombatHudRoot",
                canvasRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(24f, 24f),
                new Vector2(-472f, -140f),
                new Color(0f, 0f, 0f, 0f));
            Image combatRootBg = combatRootGo.GetComponent<Image>();
            combatRootBg.raycastTarget = false;
            RectTransform combatRootRect = combatRootGo.GetComponent<RectTransform>();

            // Combat Top Bars
            GameObject playerHpBox = CreateEdgeAnchoredPanel(
                "PlayerHpBox",
                combatRootRect,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -14f),
                new Vector2(560f, 112f),
                PanelBgColor);
            RectTransform playerHpBoxRect = playerHpBox.GetComponent<RectTransform>();
            CreateStretchText(
                "PlayerCombatLabel",
                playerHpBoxRect,
                new Vector2(0f, 0.5f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(14f, 4f),
                new Vector2(-4f, -10f),
                legacyFont,
                "GUARD (PLAYER)",
                20,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                HeaderTextColor);
            Text playerHpTxt = CreateStretchText(
                "PlayerHpText",
                playerHpBoxRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(4f, 4f),
                new Vector2(-14f, -10f),
                legacyFont,
                "PLAYER HP: 100 / 100",
                20,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                new Color(0.54f, 0.96f, 0.68f, 1f));
            Slider playerHpSlider = CreateStretchSlider(
                "PlayerHpSlider",
                playerHpBoxRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(14f, 18f),
                new Vector2(-14f, 52f),
                0f,
                100f,
                true,
                SliderBgColor,
                PlayerHpFillColor);

            GameObject enemyHpBox = CreateEdgeAnchoredPanel(
                "EnemyHpBox",
                combatRootRect,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-16f, -14f),
                new Vector2(560f, 112f),
                PanelBgColor);
            RectTransform enemyHpBoxRect = enemyHpBox.GetComponent<RectTransform>();
            Text enemyNameTxt = CreateStretchText(
                "EnemyNameText",
                enemyHpBoxRect,
                new Vector2(0f, 0.5f),
                new Vector2(0.52f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(14f, 4f),
                new Vector2(-4f, -10f),
                legacyFont,
                "HOSTILE SUBJECT",
                20,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                new Color(0.98f, 0.68f, 0.68f, 1f));
            Text enemyHpTxt = CreateStretchText(
                "EnemyHpText",
                enemyHpBoxRect,
                new Vector2(0.52f, 0.5f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(4f, 4f),
                new Vector2(-14f, -10f),
                legacyFont,
                "ENEMY HP: 100 / 100",
                20,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                new Color(0.98f, 0.56f, 0.56f, 1f));
            Slider enemyHpSlider = CreateStretchSlider(
                "EnemyHpSlider",
                enemyHpBoxRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(14f, 18f),
                new Vector2(-14f, 52f),
                0f,
                100f,
                true,
                SliderBgColor,
                EnemyHpFillColor);

            // Mind-Read Buff Badge
            Image buffBadgeBg = CreateEdgeAnchoredPanel(
                "MindReadBuffBadge",
                combatRootRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -142f),
                new Vector2(960f, 52f),
                new Color(0.06f, 0.44f, 0.52f, 0.96f)).GetComponent<Image>();
            Text buffTxt = CreateLabel("MindReadBuffText", buffBadgeBg.rectTransform, legacyFont, "MIND-READ BUFF ACTIVE", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.84f, 1f, 1f, 1f));
            StretchFull(buffTxt.rectTransform, 12f, 4f);

            // Telegraph Warning Banner
            Image telegraphBannerBg = CreateEdgeAnchoredPanel(
                "TelegraphBanner",
                combatRootRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -208f),
                new Vector2(960f, 92f),
                new Color(0.14f, 0.16f, 0.21f, 0.94f)).GetComponent<Image>();
            Text telegraphTxt = CreateStretchText(
                "EnemyStateTelegraphText",
                telegraphBannerBg.rectTransform,
                new Vector2(0f, 0.4f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(16f, 4f),
                new Vector2(-16f, -8f),
                legacyFont,
                "ENEMY READY",
                24,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                Color.white);
            Slider telegraphSlider = CreateStretchSlider(
                "TelegraphProgressSlider",
                telegraphBannerBg.rectTransform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(24f, 12f),
                new Vector2(-24f, 30f),
                0f,
                1f,
                false,
                SliderBgColor,
                TelegraphFillColor);

            // Combat Event Banner
            Image combatEventBg = CreateEdgeAnchoredPanel(
                "CombatEventBanner",
                combatRootRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -312f),
                new Vector2(840f, 50f),
                new Color(0.08f, 0.10f, 0.14f, 0.84f)).GetComponent<Image>();
            combatEventBg.raycastTarget = false;
            Text combatEventBannerTxt = CreateLabel("CombatEventBannerText", combatEventBg.rectTransform, legacyFont, string.Empty, 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.46f, 1f));
            StretchFull(combatEventBannerTxt.rectTransform, 12f, 4f);

            // Bottom Combat Buttons
            GameObject combatControlsBar = CreateEdgeAnchoredPanel(
                "CombatControlsBar",
                combatRootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 12f),
                new Vector2(1120f, 114f),
                PanelBgColor);
            RectTransform combatControlsRect = combatControlsBar.GetComponent<RectTransform>();
            CreateStretchText(
                "CombatInputHint",
                combatControlsRect,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(20f, -36f),
                new Vector2(-20f, -8f),
                legacyFont,
                "Move: WASD / Arrows   |   Light Attack: J / LMB   |   Heavy Attack: K / RMB   |   Parry / Block: Space / Left Shift",
                16,
                FontStyle.Normal,
                TextAnchor.MiddleCenter,
                MutedTextColor);

            List<Button> combatButtons = new List<Button>(3);
            Button lightBtn = CreateAnchoredButton("Btn_LightAttack", combatControlsRect, 40f, 12f, 320f, 60f, legacyFont, "Light Attack (J)", 20, ButtonActionColor, out _, out _);
            Button heavyBtn = CreateAnchoredButton("Btn_HeavyAttack", combatControlsRect, 400f, 12f, 320f, 60f, legacyFont, "Heavy Attack (K)", 20, ButtonLureColor, out _, out _);
            Button parryBtn = CreateAnchoredButton("Btn_ParryBlock", combatControlsRect, 760f, 12f, 320f, 60f, legacyFont, "Parry / Block (Space)", 20, new Color(0.20f, 0.34f, 0.48f, 0.98f), out Image parryImg, out Text parryTxt);
            MindGame.UI.ParryBlockButtonHandler parryHandler = parryBtn.gameObject.AddComponent<MindGame.UI.ParryBlockButtonHandler>();
            parryHandler.ConfigureReferences(combatHudController);
            combatButtons.Add(lightBtn);
            combatButtons.Add(heavyBtn);
            combatButtons.Add(parryBtn);

            // 8. Lure Bait Modal View (fullscreen dim + centered 860x500 box)
            GameObject lureModalRoot = CreateFullscreenPanel("LureBaitModalRoot", canvasRect, new Color(0.02f, 0.03f, 0.05f, 0.78f));
            RectTransform lureBackdropRect = lureModalRoot.GetComponent<RectTransform>();
            GameObject lureBox = CreateCenteredPanel("LureModalDialog", lureBackdropRect, 860f, 500f, PanelBgColor);
            RectTransform lureBoxRect = lureBox.GetComponent<RectTransform>();
            VerticalLayoutGroup lureVlg = lureBox.AddComponent<VerticalLayoutGroup>();
            lureVlg.padding = new RectOffset(28, 28, 24, 24);
            lureVlg.spacing = 16f;
            lureVlg.childAlignment = TextAnchor.UpperCenter;
            lureVlg.childControlWidth = true;
            lureVlg.childControlHeight = false;
            lureVlg.childForceExpandWidth = true;
            lureVlg.childForceExpandHeight = false;

            Text lureHeaderTxt = CreateLayoutLabel("LureModalHeader", lureBoxRect, legacyFont, "LURE TO BACKROOM — SELECT INTERROGATION BAIT", 22, FontStyle.Bold, TextAnchor.MiddleCenter, HeaderTextColor, 46f);

            List<Button> lureModalButtons = new List<Button>(4);
            Button[] baitBtns = new Button[3];
            Text[] baitTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                Button baitBtn = CreateLayoutButton($"Btn_BaitOption_{i}", lureBoxRect, legacyFont, $"Option {i + 1}", 19, ButtonActionColor, 88f, out _, out Text baitTxt);
                baitTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                baitTxt.verticalOverflow = VerticalWrapMode.Truncate;
                baitBtns[i] = baitBtn;
                baitTexts[i] = baitTxt;
                lureModalButtons.Add(baitBtn);
            }

            Button lureCancelBtn = CreateLayoutButton("Btn_CancelLure", lureBoxRect, legacyFont, "Cancel — Return to Checkpoint", 19, ButtonNeutralColor, 54f, out _, out _);
            lureModalButtons.Add(lureCancelBtn);

            // 9. End-State Overlay View (fullscreen dim + centered 760x470 card)
            GameObject endOverlayRoot = CreateFullscreenPanel("EndStateOverlayRoot", canvasRect, new Color(0.02f, 0.02f, 0.04f, 0.86f));
            RectTransform endBackdropRect = endOverlayRoot.GetComponent<RectTransform>();
            GameObject endCard = CreateCenteredPanel("EndStateCard", endBackdropRect, 760f, 470f, PanelBgColor);
            RectTransform endCardRect = endCard.GetComponent<RectTransform>();
            VerticalLayoutGroup endVlg = endCard.AddComponent<VerticalLayoutGroup>();
            endVlg.padding = new RectOffset(28, 28, 26, 26);
            endVlg.spacing = 18f;
            endVlg.childAlignment = TextAnchor.UpperCenter;
            endVlg.childControlWidth = true;
            endVlg.childControlHeight = false;
            endVlg.childForceExpandWidth = true;
            endVlg.childForceExpandHeight = false;

            Image endHeaderBanner = CreateLayoutImage("EndHeaderBanner", endCardRect, new Color(0.14f, 0.56f, 0.28f, 0.98f), 76f);
            Text endHeaderTxt = CreateLabel("EndHeaderText", endHeaderBanner.rectTransform, legacyFont, "WIN — MISSION ACCOMPLISHED", 30, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            StretchFull(endHeaderTxt.rectTransform, 12f, 6f);

            Text endReasonTxt = CreateLayoutLabel("EndReasonText", endCardRect, legacyFont, "Reason: AllThreatsNeutralized", 22, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.88f, 0.52f, 1f), 40f);
            Text endDetailTxt = CreateLayoutLabel("EndDetailText", endCardRect, legacyFont, "Detail explanation.", 20, FontStyle.Normal, TextAnchor.MiddleCenter, BodyTextColor, 114f);
            endDetailTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            endDetailTxt.verticalOverflow = VerticalWrapMode.Truncate;

            Text endCountersTxt = CreateLayoutLabel("EndCountersText", endCardRect, legacyFont, "Civilians Approved: 0   |   Spies Neutralized: 0", 21, FontStyle.Bold, TextAnchor.MiddleCenter, HeaderTextColor, 44f);
            Button restartBtn = CreateLayoutButton("Btn_RestartPrototype", endCardRect, legacyFont, "Restart Prototype", 23, ButtonActionColor, 66f, out _, out _);

            List<Button> endButtons = new List<Button>(1) { restartBtn };

            // 10. Wire every MindGame.UI controller
            hudController.ConfigureReferences(
                queueConfig,
                topBarGo,
                zoneBg,
                zoneTxt,
                npcQueueAndNameTxt,
                npcCoverTxt,
                suspSlider,
                suspValueTxt,
                trustSlider,
                trustValueTxt,
                attentionBg,
                attentionTxt,
                checkpointPanelGo,
                heldItemTxt,
                giveHeldBtn,
                coffeeBtn,
                cigaretteBtn,
                newspaperBtn,
                steal1Btn,
                steal1Txt,
                steal1Img,
                steal2Btn,
                steal2Txt,
                steal2Img,
                steal3Btn,
                steal3Txt,
                steal3Img,
                approveBtn,
                lureBtn,
                attackPublicBtn);

            logPanelController.ConfigureReferences(
                logPanelGo,
                scrollRect,
                contentRect,
                emptyHintGo,
                rowObjects,
                rowBackgrounds,
                rowTexts);

            lureModalController.ConfigureReferences(
                lureModalRoot,
                lureHeaderTxt,
                baitBtns,
                baitTexts,
                lureCancelBtn);

            combatHudController.ConfigureReferences(
                combatRootGo,
                playerHpSlider,
                playerHpTxt,
                enemyHpSlider,
                enemyHpTxt,
                enemyNameTxt,
                telegraphBannerBg,
                telegraphTxt,
                telegraphSlider,
                combatEventBannerTxt,
                buffBadgeBg.gameObject,
                buffTxt,
                lightBtn,
                heavyBtn,
                parryBtn,
                parryTxt,
                parryImg,
                parryHandler);

            endOverlayController.ConfigureReferences(
                endOverlayRoot,
                endHeaderBanner,
                endHeaderTxt,
                endReasonTxt,
                endDetailTxt,
                endCountersTxt,
                restartBtn);

            SetLayerRecursively(canvasGo, uiLayer);

            // Force canvas layout while active so every RectTransform computes final bounds before overlap audit
            Canvas.ForceUpdateCanvases();
            if (canvasRect.rect.width < 1920f || canvasRect.rect.height < 1080f)
            {
                canvasRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1920f);
                canvasRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 1080f);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(topBarRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(checkpointRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(logPanelRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(combatRootRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(lureBoxRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(endCardRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

            RunUIAudit(
                activeScene,
                legacyFont,
                eventSystem,
                topBarRect,
                checkpointRect,
                logPanelRect,
                combatRootRect,
                checkpointButtons,
                combatButtons,
                lureModalButtons,
                endButtons);

            // Set initial default panel visibility for clean start state
            buffBadgeBg.gameObject.SetActive(false);
            combatRootGo.SetActive(false);
            lureModalRoot.SetActive(false);
            endOverlayRoot.SetActive(false);

            EditorUtility.SetDirty(audioService);
            EditorUtility.SetDirty(eventSystem);
            EditorUtility.SetDirty(hudController);
            EditorUtility.SetDirty(logPanelController);
            EditorUtility.SetDirty(lureModalController);
            EditorUtility.SetDirty(combatHudController);
            EditorUtility.SetDirty(endOverlayController);
            EditorUtility.SetDirty(parryHandler);

            EditorSceneManager.MarkSceneDirty(activeScene);
            ServiceRegistry.ClearAll();
        }

        private static MindGame.UI.PlaceholderAudioService BuildOrUpdateAudioService(Scene scene)
        {
            GameObject systemsGo = FindRootByName(scene, SystemsRootName);
            if (systemsGo == null)
            {
                systemsGo = new GameObject(SystemsRootName);
            }

            Transform existingPool = systemsGo.transform.Find(AudioPoolChildName);
            if (existingPool != null)
            {
                UnityEngine.Object.DestroyImmediate(existingPool.gameObject);
            }

            MindGame.UI.PlaceholderAudioService[] existingServices = systemsGo.GetComponents<MindGame.UI.PlaceholderAudioService>();
            for (int i = 0; i < existingServices.Length; i++)
            {
                if (existingServices[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(existingServices[i]);
                }
            }

            MindGame.UI.PlaceholderAudioService audioService = systemsGo.AddComponent<MindGame.UI.PlaceholderAudioService>();
            GameObject poolRoot = new GameObject(AudioPoolChildName);
            poolRoot.transform.SetParent(systemsGo.transform, false);

            AudioSource[] sources = new AudioSource[AudioPoolSize];
            for (int i = 0; i < AudioPoolSize; i++)
            {
                GameObject srcGo = new GameObject($"AudioSource_{i}");
                srcGo.transform.SetParent(poolRoot.transform, false);
                AudioSource src = srcGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.volume = 1f;
                sources[i] = src;
            }

            audioService.ConfigureReferences(sources, 0.45f);
            return audioService;
        }

        private static EventSystem BuildEventSystem()
        {
            GameObject esGo = new GameObject(EventSystemRootName);
            EventSystem eventSystem = esGo.AddComponent<EventSystem>();
            InputSystemUIInputModule uiModule = esGo.AddComponent<InputSystemUIInputModule>();

            if (uiModule.actionsAsset == null)
            {
                InputActionAsset defaultAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(DefaultInputActionsPath);
                if (defaultAsset != null)
                {
                    AssignActionsFromAsset(uiModule, defaultAsset);
                }
                else
                {
                    uiModule.AssignDefaultActions();
                }
            }

            return eventSystem;
        }

        private static void AssignActionsFromAsset(InputSystemUIInputModule module, InputActionAsset asset)
        {
            module.actionsAsset = asset;
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(DefaultInputActionsPath);
            if (subAssets == null)
            {
                return;
            }

            for (int i = 0; i < subAssets.Length; i++)
            {
                if (!(subAssets[i] is InputActionReference actionRef) || actionRef.action == null)
                {
                    continue;
                }

                string actionName = actionRef.action.name;
                switch (actionName)
                {
                    case "Point":
                        module.point = actionRef;
                        break;
                    case "Navigate":
                        module.move = actionRef;
                        break;
                    case "Submit":
                        module.submit = actionRef;
                        break;
                    case "Cancel":
                        module.cancel = actionRef;
                        break;
                    case "Click":
                        module.leftClick = actionRef;
                        break;
                    case "RightClick":
                        module.rightClick = actionRef;
                        break;
                    case "MiddleClick":
                        module.middleClick = actionRef;
                        break;
                    case "ScrollWheel":
                        module.scrollWheel = actionRef;
                        break;
                    case "TrackedDevicePosition":
                        module.trackedDevicePosition = actionRef;
                        break;
                    case "TrackedDeviceOrientation":
                        module.trackedDeviceOrientation = actionRef;
                        break;
                }
            }
        }

        private static void DestroyExistingUiRoots(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                if (string.Equals(root.name, CanvasRootName, StringComparison.Ordinal) ||
                    string.Equals(root.name, EventSystemRootName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static GameObject FindRootByName(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && string.Equals(roots[i].name, rootName, StringComparison.Ordinal))
                {
                    return roots[i];
                }
            }

            return null;
        }

        private static GameObject CreateStretchPanel(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.AddComponent<Image>();
            img.sprite = null;
            img.material = null;
            img.color = color;
            return go;
        }

        private static GameObject CreateEdgeAnchoredPanel(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = go.AddComponent<Image>();
            img.sprite = null;
            img.material = null;
            img.color = color;
            return go;
        }

        private static Image CreateLayoutChildPanel(
            string name,
            RectTransform parent,
            Color color,
            float minWidth,
            float preferredWidth,
            float flexibleWidth)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Image img = go.AddComponent<Image>();
            img.sprite = null;
            img.material = null;
            img.color = color;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minWidth = minWidth;
            le.preferredWidth = preferredWidth;
            le.flexibleWidth = flexibleWidth;
            return img;
        }

        private static GameObject CreateFullscreenPanel(string name, RectTransform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            StretchFull(rt, 0f, 0f);

            Image img = go.AddComponent<Image>();
            img.sprite = null;
            img.material = null;
            img.color = color;
            return go;
        }

        private static GameObject CreateCenteredPanel(string name, RectTransform parent, float width, float height, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);

            Image img = go.AddComponent<Image>();
            img.sprite = null;
            img.material = null;
            img.color = color;
            return go;
        }

        private static Image CreateLayoutImage(string name, RectTransform parent, Color color, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);

            Image img = go.AddComponent<Image>();
            img.sprite = null;
            img.material = null;
            img.color = color;
            return img;
        }

        private static Text CreateLabel(
            string name,
            RectTransform parent,
            Font font,
            string content,
            int fontSize,
            FontStyle style,
            TextAnchor alignment,
            Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = alignment;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;
            return txt;
        }

        private static Text CreateStretchText(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Font font,
            string content,
            int fontSize,
            FontStyle style,
            TextAnchor alignment,
            Color color)
        {
            Text txt = CreateLabel(name, parent, font, content, fontSize, style, alignment, color);
            RectTransform rt = txt.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return txt;
        }

        private static Text CreateLayoutLabel(
            string name,
            RectTransform parent,
            Font font,
            string content,
            int fontSize,
            FontStyle style,
            TextAnchor alignment,
            Color color,
            float height)
        {
            Text txt = CreateLabel(name, parent, font, content, fontSize, style, alignment, color);
            txt.rectTransform.sizeDelta = new Vector2(0f, height);
            return txt;
        }

        private static Button CreateLayoutButton(
            string name,
            RectTransform parent,
            Font font,
            string label,
            int fontSize,
            Color bgColor,
            float height,
            out Image bgImage,
            out Text labelText)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);

            return ConfigureButton(go, font, label, fontSize, bgColor, out bgImage, out labelText);
        }

        private static Button CreateAnchoredButton(
            string name,
            RectTransform parent,
            float x,
            float y,
            float width,
            float height,
            Font font,
            string label,
            int fontSize,
            Color bgColor,
            out Image bgImage,
            out Text labelText)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);

            return ConfigureButton(go, font, label, fontSize, bgColor, out bgImage, out labelText);
        }

        private static Button ConfigureButton(
            GameObject go,
            Font font,
            string label,
            int fontSize,
            Color bgColor,
            out Image bgImage,
            out Text labelText)
        {
            bgImage = go.AddComponent<Image>();
            bgImage.sprite = null;
            bgImage.material = null;
            bgImage.color = bgColor;

            Button button = go.AddComponent<Button>();
            button.targetGraphic = bgImage;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.80f, 0.80f, 0.80f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.72f);
            colors.colorMultiplier = 1f;
            button.colors = colors;

            labelText = CreateLabel("Text", go.GetComponent<RectTransform>(), font, label, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            StretchFull(labelText.rectTransform, 10f, 4f);
            return button;
        }

        private static Slider CreateStretchSlider(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 offsetMin,
            Vector2 offsetMax,
            float minVal,
            float maxVal,
            bool wholeNumbers,
            Color bgColor,
            Color fillColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image bg = go.AddComponent<Image>();
            bg.sprite = null;
            bg.material = null;
            bg.color = bgColor;
            bg.raycastTarget = false;

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(rt, false);
            RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
            StretchFull(fillAreaRect, 3f, 3f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(fillAreaRect, false);
            RectTransform fillRect = fillGo.GetComponent<RectTransform>();
            StretchFull(fillRect, 0f, 0f);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = null;
            fillImg.material = null;
            fillImg.color = fillColor;
            fillImg.raycastTarget = false;

            Slider slider = go.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.wholeNumbers = wholeNumbers;
            slider.fillRect = fillRect;
            slider.value = minVal;
            return slider;
        }

        private static void StretchFull(RectTransform rt, float horizontalPad, float verticalPad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(horizontalPad, verticalPad);
            rt.offsetMax = new Vector2(-horizontalPad, -verticalPad);
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            Transform tr = go.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                SetLayerRecursively(tr.GetChild(i).gameObject, layer);
            }
        }

        private static void RunUIAudit(
            Scene scene,
            Font legacyFont,
            EventSystem eventSystem,
            RectTransform topBarRect,
            RectTransform checkpointRect,
            RectTransform logPanelRect,
            RectTransform combatRootRect,
            List<Button> checkpointButtons,
            List<Button> combatButtons,
            List<Button> lureButtons,
            List<Button> endButtons)
        {
            int missingScripts = 0;
            int nullRefs = 0;
            int invalidFonts = 0;
            int tmpComponents = 0;
            int textCount = 0;
            int overlapErrors = 0;

            List<GameObject> allObjects = new List<GameObject>(256);
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CollectHierarchy(roots[i], allObjects);
            }

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject go = allObjects[i];
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

                Text txt = go.GetComponent<Text>();
                if (txt != null)
                {
                    textCount++;
                    if (txt.font != legacyFont)
                    {
                        invalidFonts++;
                        Debug.LogError($"[UISceneBuilder] Text '{go.name}' does not use LegacyRuntime.ttf.");
                    }
                }

                MonoBehaviour[] behaviors = go.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviors.Length; b++)
                {
                    MonoBehaviour mb = behaviors[b];
                    if (mb == null)
                    {
                        continue;
                    }

                    string fullName = mb.GetType().FullName ?? string.Empty;
                    if (fullName.StartsWith("TMPro.", StringComparison.Ordinal))
                    {
                        tmpComponents++;
                        Debug.LogError($"[UISceneBuilder] Forbidden TextMeshPro component '{fullName}' found on '{go.name}'.");
                    }

                    string ns = mb.GetType().Namespace;
                    if (string.IsNullOrEmpty(ns) || !ns.StartsWith("MindGame.UI", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    SerializedObject so = new SerializedObject(mb);
                    SerializedProperty prop = so.GetIterator();
                    while (prop.NextVisible(true))
                    {
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null)
                        {
                            nullRefs++;
                            Debug.LogError($"[UISceneBuilder] Null serialized reference: {mb.GetType().Name}.{prop.propertyPath} on '{go.name}'.");
                        }
                    }
                }
            }

            if (eventSystem == null || eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                throw new InvalidOperationException("[UISceneBuilder] EventSystem is missing InputSystemUIInputModule.");
            }

            overlapErrors += CheckRectOverlaps("CheckpointButtons", checkpointButtons);
            overlapErrors += CheckRectOverlaps("CombatButtons", combatButtons);
            overlapErrors += CheckRectOverlaps("LureButtons", lureButtons);
            overlapErrors += CheckRectOverlaps("EndButtons", endButtons);

            overlapErrors += CheckPairOverlap("TopBar vs CheckpointPanel", topBarRect, checkpointRect);
            overlapErrors += CheckPairOverlap("TopBar vs MindReadLog", topBarRect, logPanelRect);
            overlapErrors += CheckPairOverlap("TopBar vs CombatHud", topBarRect, combatRootRect);
            overlapErrors += CheckPairOverlap("CheckpointPanel vs MindReadLog", checkpointRect, logPanelRect);
            overlapErrors += CheckPairOverlap("CombatHud vs MindReadLog", combatRootRect, logPanelRect);

            Debug.Log(
                $"[UISceneBuilder] Audit: textCount={textCount}, invalidFonts={invalidFonts}, tmpComponents={tmpComponents}, " +
                $"missingScripts={missingScripts}, nullRefs={nullRefs}, overlapErrors={overlapErrors}");

            if (missingScripts > 0 || nullRefs > 0 || invalidFonts > 0 || tmpComponents > 0 || overlapErrors > 0)
            {
                throw new InvalidOperationException(
                    $"[UISceneBuilder] UI audit failed: missingScripts={missingScripts}, nullRefs={nullRefs}, " +
                    $"invalidFonts={invalidFonts}, tmpComponents={tmpComponents}, overlapErrors={overlapErrors}.");
            }
        }

        private static int CheckRectOverlaps(string groupName, List<Button> buttons)
        {
            int overlaps = 0;
            for (int i = 0; i < buttons.Count; i++)
            {
                Rect rectA = GetScreenRect(buttons[i].GetComponent<RectTransform>());
                for (int j = i + 1; j < buttons.Count; j++)
                {
                    Rect rectB = GetScreenRect(buttons[j].GetComponent<RectTransform>());
                    if (RectsOverlapStrict(rectA, rectB))
                    {
                        overlaps++;
                        Debug.LogError($"[UISceneBuilder] Button overlap in {groupName}: '{buttons[i].name}' {rectA} vs '{buttons[j].name}' {rectB}");
                    }
                }
            }

            return overlaps;
        }

        private static int CheckPairOverlap(string label, RectTransform a, RectTransform b)
        {
            Rect rectA = GetScreenRect(a);
            Rect rectB = GetScreenRect(b);
            if (RectsOverlapStrict(rectA, rectB))
            {
                Debug.LogError($"[UISceneBuilder] Panel overlap {label}: {rectA} vs {rectB}");
                return 1;
            }

            return 0;
        }

        private static Rect GetScreenRect(RectTransform rt)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float minX = corners[0].x;
            float maxX = corners[2].x;
            float minY = corners[0].y;
            float maxY = corners[2].y;
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static bool RectsOverlapStrict(Rect a, Rect b)
        {
            const float tolerance = 0.5f;
            return a.xMin + tolerance < b.xMax &&
                   a.xMax - tolerance > b.xMin &&
                   a.yMin + tolerance < b.yMax &&
                   a.yMax - tolerance > b.yMin;
        }

        private static void CollectHierarchy(GameObject current, List<GameObject> results)
        {
            if (current == null)
            {
                return;
            }

            results.Add(current);
            Transform tr = current.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                CollectHierarchy(tr.GetChild(i).gameObject, results);
            }
        }
    }
}
