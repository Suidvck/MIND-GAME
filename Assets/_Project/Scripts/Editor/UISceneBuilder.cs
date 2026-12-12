using System;
using System.Collections.Generic;
using System.IO;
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
    /// Constructs the Ultra-Minimal / Diegetic-First Town uGUI Canvas (<10% default exploration UI coverage),
    /// Dialogue Interaction strip, Intel Notes overlay, Back Alley Combat HUD, End-State Overlay,
    /// EventSystem (InputSystemUIInputModule), and PlaceholderAudioService into the active scene.
    /// </summary>
    public static class UISceneBuilder
    {
        public const string CanvasRootName = "[UI_Canvas]";
        public const string EventSystemRootName = "EventSystem";
        public const string SystemsRootName = "[Systems]";
        public const string AudioPoolChildName = "AudioPool";
        public const string BackgroundMusicChildName = "BackgroundMusic";
        public const string BackgroundMusicAssetPath = "Assets/_Project/Audio/BGM/Stealth_in_the_Woods.mp3";
        public const string DefaultInputActionsPath =
            "Packages/com.unity.inputsystem/InputSystem/Runtime/Plugins/PlayerInput/DefaultInputActions.inputactions";

        public const float MaxDefaultUiCoverageFraction = 0.10f;

        private const int IntelRowPoolSize = 18;
        private const int AudioPoolSize = 6;

        private static readonly Color PanelBgColor = new Color(0.07f, 0.09f, 0.13f, 0.91f);
        private static readonly Color SubPanelBgColor = new Color(0.11f, 0.14f, 0.19f, 0.94f);
        private static readonly Color HeaderTextColor = new Color(0.86f, 0.92f, 0.96f, 1f);
        private static readonly Color BodyTextColor = new Color(0.94f, 0.95f, 0.97f, 1f);
        private static readonly Color MutedTextColor = new Color(0.68f, 0.75f, 0.82f, 1f);

        private static readonly Color ButtonNeutralColor = new Color(0.20f, 0.25f, 0.32f, 0.98f);
        private static readonly Color ButtonActionColor = new Color(0.15f, 0.38f, 0.48f, 0.98f);
        private static readonly Color ButtonLureColor = new Color(0.62f, 0.40f, 0.12f, 0.98f);
        private static readonly Color ButtonParryColor = new Color(0.20f, 0.34f, 0.48f, 0.98f);

        private static readonly Color SliderBgColor = new Color(0.16f, 0.18f, 0.22f, 1f);
        private static readonly Color PlayerHpFillColor = new Color(0.18f, 0.68f, 0.36f, 1f);
        private static readonly Color EnemyHpFillColor = new Color(0.80f, 0.20f, 0.20f, 1f);
        private static readonly Color TelegraphFillColor = new Color(0.95f, 0.74f, 0.16f, 1f);

        private static readonly Vector2Int[] AuditResolutions =
        {
            new Vector2Int(1920, 1080),
            new Vector2Int(1920, 1200),
            new Vector2Int(1280, 960),
            new Vector2Int(2560, 1080)
        };
        private const string ProceduralUiFolder = "Assets/_Project/Art/UI/Procedural";
        private static Sprite cachedFrameSprite;

        private static void BuildProceduralUiSprites()
        {
            EnsureUiFolder("Assets/_Project/Art"); EnsureUiFolder("Assets/_Project/Art/UI"); EnsureUiFolder(ProceduralUiFolder);
            WriteSprite("ObsidianGlassFrame",256,256,(x,y,w,h)=>{
                int edge=Math.Min(Math.Min(x,y),Math.Min(w-1-x,h-1-y)); int chamfer=Math.Min(Math.Min(x+y,w-1-x+y),Math.Min(x+h-1-y,w-1-x+h-1-y));
                if(chamfer<10)return new Color32(0,0,0,0);
                if(edge<1)return new Color32(200,162,83,255);
                return new Color32(11,15,21,246);
            },new Vector4(18,18,18,18));
            WriteSprite("RadialAtmosphereVignette",512,512,(x,y,w,h)=>{float dx=(x-w*.5f)/(w*.5f),dy=(y-h*.5f)/(h*.5f);float a=Mathf.Clamp01((Mathf.Sqrt(dx*dx+dy*dy)-.42f)*.68f);return new Color32(2,5,10,(byte)(a*190));},Vector4.zero);
            WriteSprite("LeftDarkGradient",512,256,(x,y,w,h)=>new Color32(4,7,12,(byte)(220*(1f-(float)x/w))),Vector4.zero);
            WriteSprite("BottomDarkGradient",512,256,(x,y,w,h)=>new Color32(4,7,12,(byte)(220*(1f-(float)y/h))),Vector4.zero);
            WriteSprite("BrassHairlineAccent",256,16,(x,y,w,h)=>new Color32(200,162,83,(byte)(y>1&&y<h-2?220:0)),Vector4.zero);
            WriteSprite("KeycapFrame",64,64,(x,y,w,h)=>{int e=Math.Min(Math.Min(x,y),Math.Min(w-1-x,h-1-y));return e<1?new Color32(200,162,83,255):new Color32(11,15,21,245);},new Vector4(8,8,8,8));
            AssetDatabase.Refresh();
            cachedFrameSprite=AssetDatabase.LoadAssetAtPath<Sprite>(ProceduralUiFolder+"/ObsidianGlassFrame.png");
        }
        private static void EnsureUiFolder(string path){if(AssetDatabase.IsValidFolder(path))return;string parent=Path.GetDirectoryName(path).Replace('\\','/');string leaf=Path.GetFileName(path);EnsureUiFolder(parent);AssetDatabase.CreateFolder(parent,leaf);}
        private static void WriteSprite(string name,int width,int height,Func<int,int,int,int,Color32> pixel,Vector4 border)
        {
            string path=ProceduralUiFolder+"/"+name+".png"; Texture2D tex=new Texture2D(width,height,TextureFormat.RGBA32,false);Color32[] pixels=new Color32[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)pixels[y*width+x]=pixel(x,y,width,height);
            tex.SetPixels32(pixels);tex.Apply(false,false);File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);TextureImporter importer=AssetImporter.GetAtPath(path) as TextureImporter;if(importer!=null){importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spriteBorder=border;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.SaveAndReimport();}
        }

        [MenuItem("MindGame/Build UI Into Active Scene")]
        public static void BuildUIIntoActiveScene()
        {
            Font uiFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/UI/NotoSansThai.ttf");
            if (uiFont == null)
            {
                throw new InvalidOperationException("[UISceneBuilder] Could not load the required Thai UI font at Assets/_Project/Art/UI/NotoSansThai.ttf.");
            }

            Scene activeScene = SceneManager.GetActiveScene();
            BuildProceduralUiSprites();
            DestroyExistingUiRoots(activeScene);

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer < 0)
            {
                uiLayer = 5;
            }

            // 1. PlaceholderAudioService on [Systems] + align TownInteractionController dialogue hotkey ownership
            MindGame.UI.PlaceholderAudioService audioService = BuildOrUpdateAudioService(activeScene);

            MindGame.Gameplay.TownInteractionController townInteraction =
                UnityEngine.Object.FindFirstObjectByType<MindGame.Gameplay.TownInteractionController>(FindObjectsInactive.Include);
            if (townInteraction != null)
            {
                townInteraction.SetDialogueHotkeysEnabled(false);
                EditorUtility.SetDirty(townInteraction);
            }

            // 2. EventSystem with InputSystemUIInputModule
            EventSystem eventSystem = BuildEventSystem();

            // 3. [UI_Canvas] root + v2 Ultra-Minimal controllers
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

            MindGame.UI.MinimalTownHudController townHudController = canvasGo.AddComponent<MindGame.UI.MinimalTownHudController>();
            MindGame.UI.DialogueInteractionView dialogueView = canvasGo.AddComponent<MindGame.UI.DialogueInteractionView>();
            MindGame.UI.IntelNotesOverlayView intelNotesView = canvasGo.AddComponent<MindGame.UI.IntelNotesOverlayView>();
            MindGame.UI.CombatHUDView combatHudController = canvasGo.AddComponent<MindGame.UI.CombatHUDView>();
            MindGame.UI.EndStateOverlayView endOverlayController = canvasGo.AddComponent<MindGame.UI.EndStateOverlayView>();
            MindGame.UI.MainMenuView mainMenuView = canvasGo.AddComponent<MindGame.UI.MainMenuView>();
            MindGame.UI.ChapterSelectView chapterSelectView = canvasGo.AddComponent<MindGame.UI.ChapterSelectView>();
            MindGame.UI.IntroCutsceneView introCutsceneView = canvasGo.AddComponent<MindGame.UI.IntroCutsceneView>();

            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();

            // 4. MissionBriefBar (Top-Left, compact, active by default, <4% of 1920x1080)
            GameObject missionBriefGo = CreateEdgeAnchoredPanel(
                "MissionBriefBar",
                canvasRect,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(18f, -16f),
                new Vector2(560f, 66f),
                new Color(0.06f, 0.08f, 0.12f, 0.84f),
                false);
            RectTransform missionBriefRect = missionBriefGo.GetComponent<RectTransform>();
            Text missionObjectiveTxt = CreateStretchText(
                "MissionObjectiveText",
                missionBriefRect,
                new Vector2(0f, 0.42f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(14f, 2f),
                new Vector2(-14f, -6f),
                uiFont,
                "สำรวจลาน สังเกตชาวเมือง แล้วลอบเข้าไปด้านหลังเพื่อเปิดโปงสายลับ",
                16,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                BodyTextColor);
            Text controlsLegendTxt = CreateStretchText(
                "ControlsLegendText",
                missionBriefRect,
                new Vector2(0f, 0f),
                new Vector2(0.48f, 0.42f),
                new Vector2(0.5f, 0.5f),
                new Vector2(14f, 6f),
                new Vector2(-14f, -2f),
                uiFont,
                "WASD เดิน  C ย่อตัว  Space ทำตัวปกติ  Tab แฟ้มข้อมูล",
                11,
                FontStyle.Normal,
                TextAnchor.MiddleLeft,
                MutedTextColor);
            Text crouchIndicatorTxt=CreateStretchText("CrouchStealthIndicator",missionBriefRect,new Vector2(0.72f,0.03f),new Vector2(0.98f,0.40f),new Vector2(1f,0.5f),Vector2.zero,Vector2.zero,uiFont,"ย่อตัว",12,FontStyle.Bold,TextAnchor.MiddleRight,new Color(0.42f,0.92f,0.96f,1f));
            crouchIndicatorTxt.gameObject.SetActive(false);
            Text actingCasualIndicatorTxt=CreateStretchText("ActingCasualIndicator",missionBriefRect,new Vector2(.52f,.03f),new Vector2(.70f,.40f),new Vector2(1f,.5f),Vector2.zero,Vector2.zero,uiFont,"ทำตัวปกติ",12,FontStyle.Bold,TextAnchor.MiddleRight,new Color(.78f,.68f,.42f,1f));
            actingCasualIndicatorTxt.gameObject.SetActive(false);

            // 5. HeldPropChip (Bottom-Left, hidden by default unless carrying a physical prop)
            GameObject heldPropChipGo = CreateEdgeAnchoredPanel(
                "HeldPropChip",
                canvasRect,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(18f, 18f),
                new Vector2(250f, 44f),
                PanelBgColor,
                false);
            RectTransform heldPropChipRect = heldPropChipGo.GetComponent<RectTransform>();
            Image heldPropAccentImg = CreateStretchPanel(
                "HeldPropAccent",
                heldPropChipRect,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(6f, 6f),
                new Vector2(14f, -6f),
                new Color(0.58f, 0.36f, 0.18f, 1f),
                false).GetComponent<Image>();
            GameObject heldIconGo=new GameObject("HeldPropIcon",typeof(RectTransform));heldIconGo.transform.SetParent(heldPropChipGo.transform,false);RectTransform heldIconRect=heldIconGo.GetComponent<RectTransform>();heldIconRect.anchorMin=new Vector2(0f,.15f);heldIconRect.anchorMax=new Vector2(0f,.85f);heldIconRect.pivot=new Vector2(0f,.5f);heldIconRect.anchoredPosition=new Vector2(22f,0f);heldIconRect.sizeDelta=new Vector2(32f,0f);RawImage heldPropIcon=heldIconGo.AddComponent<RawImage>();heldPropIcon.enabled=false;heldPropIcon.raycastTarget=false;
            Text heldPropTxt = CreateStretchText(
                "HeldPropText",
                heldPropChipRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(60f, 4f),
                new Vector2(-10f, -4f),
                uiFont,
                "กำลังถือ: กาแฟร้อน",
                16,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                BodyTextColor);

            // 6. WhisperSubtitleBar (Bottom-Center, hidden when idle, auto-fades)
            GameObject whisperRootGo = CreateEdgeAnchoredPanel(
                "WhisperSubtitleBar",
                canvasRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 18f),
                new Vector2(820f, 68f),
                new Color(0.06f, 0.08f, 0.12f, 0.88f),
                false);
            RectTransform whisperRootRect = whisperRootGo.GetComponent<RectTransform>();
            Image whisperBg = whisperRootGo.GetComponent<Image>();
            CanvasGroup whisperGroup = whisperRootGo.AddComponent<CanvasGroup>();
            whisperGroup.alpha = 1f;
            whisperGroup.interactable = false;
            whisperGroup.blocksRaycasts = false;
            Text whisperSpeakerTxt = CreateStretchText(
                "WhisperSpeakerText",
                whisperRootRect,
                new Vector2(0f, 0.62f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(16f, 0f),
                new Vector2(-16f, -6f),
                uiFont,
                "อ่านใจ",
                14,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                new Color(0.42f, 0.92f, 0.96f, 1f));
            Text whisperBodyTxt = CreateStretchText(
                "WhisperBodyText",
                whisperRootRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0.64f),
                new Vector2(0.5f, 0.5f),
                new Vector2(16f, 6f),
                new Vector2(-16f, 0f),
                uiFont,
                "ข้อความกระซิบ",
                16,
                FontStyle.Normal,
                TextAnchor.MiddleLeft,
                BodyTextColor);

            GameObject escortPanelGo=CreateEdgeAnchoredPanel("EscortStatusPanel",canvasRect,new Vector2(.5f,1f),new Vector2(.5f,1f),new Vector2(.5f,1f),new Vector2(0f,-16f),new Vector2(620f,86f),PanelBgColor,false);
            RectTransform escortPanelRect=escortPanelGo.GetComponent<RectTransform>();
            Text escortTitleTxt=CreateStretchText("EscortStatusTitle",escortPanelRect,new Vector2(.03f,.64f),new Vector2(.97f,.98f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,uiFont,"พาเป้าหมายไปยังตรอกหลังโรงหล่อ",15,FontStyle.Bold,TextAnchor.MiddleLeft,HeaderTextColor);
            Text escortDetailTxt=CreateStretchText("EscortStatusDetail",escortPanelRect,new Vector2(.03f,.20f),new Vector2(.97f,.56f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,uiFont,"0%  ·  ความระแวงเพิ่มขึ้น — เดินไปที่ประตูตะวันออก",13,FontStyle.Bold,TextAnchor.MiddleLeft,new Color(.94f,.72f,.35f,1f));
            GameObject escortBarGo=CreateEdgeAnchoredPanel("EscortSuspicionBar",escortPanelRect,new Vector2(.03f,.08f),new Vector2(.97f,.08f),new Vector2(0f,.5f),Vector2.zero,new Vector2(0f,5f),new Color(.16f,.18f,.2f,1f),false);
            Image escortTrackImg=escortBarGo.GetComponent<Image>();escortTrackImg.sprite=null;escortTrackImg.type=Image.Type.Simple;
            Image escortFillImg=CreateEdgeAnchoredPanel("EscortSuspicionFill",escortBarGo.GetComponent<RectTransform>(),new Vector2(0f,0f),new Vector2(1f,1f),new Vector2(0f,.5f),Vector2.zero,Vector2.zero,new Color(.9f,.62f,.18f,1f),false).GetComponent<Image>();
            escortFillImg.sprite=null;escortFillImg.type=Image.Type.Simple;
            RectTransform escortFillRect=escortFillImg.rectTransform;

            GameObject scrutinyPanelGo=CreateEdgeAnchoredPanel("ScrutinyPromptPanel",canvasRect,new Vector2(.5f,1f),new Vector2(.5f,1f),new Vector2(.5f,1f),new Vector2(0f,-16f),new Vector2(620f,86f),PanelBgColor,false);
            RectTransform scrutinyPanelRect=scrutinyPanelGo.GetComponent<RectTransform>();
            Text scrutinyTitleTxt=CreateStretchText("ScrutinyPromptTitle",scrutinyPanelRect,new Vector2(.03f,.64f),new Vector2(.97f,.98f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,uiFont,"เป้าหมายหันกลับมาแล้ว!",16,FontStyle.Bold,TextAnchor.MiddleLeft,new Color(1f,.57f,.38f,1f));
            Text scrutinyHintTxt=CreateStretchText("ScrutinyPromptHint",scrutinyPanelRect,new Vector2(.03f,.20f),new Vector2(.97f,.56f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,uiFont,"กด [เว้นวรรค] เพื่อทำตัวให้เป็นปกติ!",13,FontStyle.Bold,TextAnchor.MiddleLeft,BodyTextColor);
            GameObject scrutinyBarGo=CreateEdgeAnchoredPanel("ScrutinyCountdownBar",scrutinyPanelRect,new Vector2(.03f,.08f),new Vector2(.97f,.08f),new Vector2(0f,.5f),Vector2.zero,new Vector2(0f,5f),new Color(.16f,.18f,.2f,1f),false);
            Image scrutinyTrackImg=scrutinyBarGo.GetComponent<Image>();scrutinyTrackImg.sprite=null;scrutinyTrackImg.type=Image.Type.Simple;
            Image scrutinyFillImg=CreateEdgeAnchoredPanel("ScrutinyCountdownFill",scrutinyBarGo.GetComponent<RectTransform>(),new Vector2(0f,0f),new Vector2(1f,1f),new Vector2(0f,.5f),Vector2.zero,Vector2.zero,new Color(.86f,.24f,.2f,1f),false).GetComponent<Image>();
            scrutinyFillImg.sprite=null;scrutinyFillImg.type=Image.Type.Simple;RectTransform scrutinyFillRect=scrutinyFillImg.rectTransform;

            GameObject fakePanelGo=CreateEdgeAnchoredPanel("FakeIntelPanel",canvasRect,new Vector2(.5f,1f),new Vector2(.5f,1f),new Vector2(.5f,1f),new Vector2(0f,-16f),new Vector2(620f,86f),PanelBgColor,false);
            RectTransform fakePanelRect=fakePanelGo.GetComponent<RectTransform>();
            Text fakeTitleTxt=CreateStretchText("FakeIntelPanelTitle",fakePanelRect,new Vector2(.03f,.65f),new Vector2(.97f,.98f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,uiFont,"ขั้นตอนสุดท้าย — ส่งข่าวกรองปลอม",15,FontStyle.Bold,TextAnchor.MiddleLeft,HeaderTextColor);
            Text fakeHintTxt=CreateStretchText("FakeIntelPanelHint",fakePanelRect,new Vector2(.03f,.14f),new Vector2(.65f,.52f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,uiFont,"เดินไปยังจุดส่งของลับในตรอก [E] หรือกดส่ง",12,FontStyle.Normal,TextAnchor.MiddleLeft,BodyTextColor);
            Button transmitFakeButton=CreateEdgeAnchoredButton("TransmitFakeIntelButton",fakePanelRect,new Vector2(1f,.24f),new Vector2(1f,.24f),new Vector2(1f,.5f),new Vector2(-10f,0f),new Vector2(205f,32f),uiFont,"ประทับตราและส่งข่าวกรองปลอม",11,ButtonLureColor,out _,out _);
            escortPanelGo.SetActive(false); scrutinyPanelGo.SetActive(false); fakePanelGo.SetActive(false);

            // 7. WorldPromptPill (Lower-Center, hidden when !snapshot.hasPrompt)
            GameObject worldPromptGo = CreateEdgeAnchoredPanel(
                "WorldPromptPill",
                canvasRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 96f),
                new Vector2(560f, 56f),
                PanelBgColor,
                false);
            RectTransform worldPromptRect = worldPromptGo.GetComponent<RectTransform>();
            Image worldPromptBg = worldPromptGo.GetComponent<Image>();
            VerticalLayoutGroup promptVlg = worldPromptGo.AddComponent<VerticalLayoutGroup>();
            promptVlg.padding = new RectOffset(14, 14, 6, 6);
            promptVlg.spacing = 2f;
            promptVlg.childAlignment = TextAnchor.MiddleCenter;
            promptVlg.childControlWidth = true;
            promptVlg.childControlHeight = true;
            promptVlg.childForceExpandWidth = true;
            promptVlg.childForceExpandHeight = true;

            Text primaryPromptTxt = CreateLabel(
                "PrimaryPromptText",
                worldPromptRect,
                uiFont,
                "[E] พูดคุยกับชาวเมือง",
                18,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                Color.white);
            Text secondaryPromptTxt = CreateLabel(
                "SecondaryPromptText",
                worldPromptRect,
                uiFont,
                "[F] ถอนเส้นผม  ·  [R] ล้วงกระเป๋า",
                14,
                FontStyle.Normal,
                TextAnchor.MiddleCenter,
                new Color(0.68f, 0.92f, 0.98f, 1f));

            // 8. DialogueInteractionRoot (Bottom-Center compact strip, hidden 100% by default)
            GameObject dialogueRootGo = CreateEdgeAnchoredPanel(
                "DialogueInteractionRoot",
                canvasRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 18f),
                new Vector2(1120f, 316f),
                PanelBgColor,
                true);
            RectTransform dialogueRootRect = dialogueRootGo.GetComponent<RectTransform>();
            GameObject residentPortraitGo=new GameObject("ResidentPortrait",typeof(RectTransform));residentPortraitGo.transform.SetParent(dialogueRootRect,false);RectTransform portraitRect=residentPortraitGo.GetComponent<RectTransform>();portraitRect.anchorMin=new Vector2(.02f,.56f);portraitRect.anchorMax=new Vector2(.12f,.94f);portraitRect.offsetMin=portraitRect.offsetMax=Vector2.zero;RawImage residentPortrait=residentPortraitGo.AddComponent<RawImage>();residentPortrait.enabled=false;residentPortrait.raycastTarget=false;

            Text dialogueSpeakerTxt = CreateStretchText(
                "DialogueSpeakerNameText",
                dialogueRootRect,
                new Vector2(0.13f, 1f),
                new Vector2(0.45f, 1f),
                new Vector2(0f, 1f),
                new Vector2(20f, -48f),
                new Vector2(-8f, -12f),
                uiFont,
                "ชื่อชาวเมือง",
                21,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                HeaderTextColor);
            Text dialogueCoverTxt = CreateStretchText(
                "DialogueCoverStoryText",
                dialogueRootRect,
                new Vector2(0.45f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(8f, -48f),
                new Vector2(-20f, -12f),
                uiFont,
                "ข้อมูลบังหน้า",
                16,
                FontStyle.Normal,
                TextAnchor.MiddleRight,
                MutedTextColor);
            Text dialogueLineTxt = CreateStretchText(
                "DialogueLineText",
                dialogueRootRect,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(142f, -118f),
                new Vector2(-20f, -52f),
                uiFont,
                "\"Dialogue line.\"",
                18,
                FontStyle.Normal,
                TextAnchor.UpperLeft,
                BodyTextColor);

            GameObject normalActionsGo = CreateStretchPanel(
                "NormalActionsRow",
                dialogueRootRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(20f, 16f),
                new Vector2(-20f, 74f),
                new Color(0f, 0f, 0f, 0f),
                false);
            RectTransform normalActionsRect = normalActionsGo.GetComponent<RectTransform>();
            HorizontalLayoutGroup normalHlg = normalActionsGo.AddComponent<HorizontalLayoutGroup>();
            normalHlg.spacing = 12f;
            normalHlg.childAlignment = TextAnchor.MiddleCenter;
            normalHlg.childControlWidth = true;
            normalHlg.childControlHeight = true;
            normalHlg.childForceExpandWidth = true;
            normalHlg.childForceExpandHeight = true;

            Button observeTalkBtn = CreateLayoutButton("Btn_ObserveTalk", normalActionsRect, uiFont, "[1] สังเกตและพูดคุย", 16, ButtonActionColor, 54f, out _, out _);
            Button giveHeldBtn = CreateLayoutButton("Btn_GiveHeldItem", normalActionsRect, uiFont, "[2] มอบสิ่งของ", 15, ButtonActionColor, 54f, out _, out Text giveHeldTxt);
            Button lureToAlleyBtn = CreateLayoutButton("Btn_LureToAlley", normalActionsRect, uiFont, "[3] ชวนไปตรอกหลัง", 16, ButtonLureColor, 54f, out _, out _);
            Button leaveDialogueBtn = CreateLayoutButton("Btn_LeaveDialogue", normalActionsRect, uiFont, "[Esc] ออกจากบทสนทนา", 16, ButtonNeutralColor, 54f, out _, out _);
            List<Button> normalDialogueButtons = new List<Button>(4)
            {
                observeTalkBtn,
                giveHeldBtn,
                lureToAlleyBtn,
                leaveDialogueBtn
            };

            GameObject lureBaitsGo = CreateStretchPanel(
                "LureBaitsContainer",
                dialogueRootRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(20f, 14f),
                new Vector2(-20f, 194f),
                new Color(0f, 0f, 0f, 0f),
                false);
            RectTransform lureBaitsRect = lureBaitsGo.GetComponent<RectTransform>();
            VerticalLayoutGroup baitsVlg = lureBaitsGo.AddComponent<VerticalLayoutGroup>();
            baitsVlg.spacing = 6f;
            baitsVlg.childAlignment = TextAnchor.LowerCenter;
            baitsVlg.childControlWidth = true;
            baitsVlg.childControlHeight = false;
            baitsVlg.childForceExpandWidth = true;
            baitsVlg.childForceExpandHeight = false;

            Button[] baitBtns = new Button[3];
            Text[] baitTxts = new Text[3];
            List<Button> lureDialogueButtons = new List<Button>(4);
            for (int i = 0; i < 3; i++)
            {
                Button baitBtn = CreateLayoutButton($"Btn_DialogueBait_{i}", lureBaitsRect, uiFont, $"[{i + 1}] เลือกข้ออ้าง", 15, ButtonActionColor, 42f, out _, out Text baitTxt);
                baitTxt.alignment = TextAnchor.MiddleLeft;
                StretchFull(baitTxt.rectTransform, 14f, 4f);
                baitBtns[i] = baitBtn;
                baitTxts[i] = baitTxt;
                lureDialogueButtons.Add(baitBtn);
            }

            Button lureBackBtn = CreateLayoutButton("Btn_DialogueLureBack", lureBaitsRect, uiFont, "[Esc] ย้อนกลับ", 15, ButtonNeutralColor, 34f, out _, out _);
            lureDialogueButtons.Add(lureBackBtn);

            // 9. IntelNotesOverlayRoot (On-demand [Tab] modal, hidden by default)
            GameObject intelRootGo = CreateFullscreenPanel("IntelNotesOverlayRoot", canvasRect, new Color(0.02f, 0.03f, 0.05f, 0.78f));
            RectTransform intelBackdropRect = intelRootGo.GetComponent<RectTransform>();
            GameObject intelCardGo = CreateCenteredPanel("IntelNotesCard", intelBackdropRect, 840f, 620f, PanelBgColor);
            RectTransform intelCardRect = intelCardGo.GetComponent<RectTransform>();

            Text intelHeaderTxt = CreateStretchText(
                "IntelHeaderText",
                intelCardRect,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(20f, -62f),
                new Vector2(-156f, -16f),
                uiFont,
                "แฟ้มข่าวกรอง — บันทึกที่รวบรวมได้",
                21,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                HeaderTextColor);
            Text residentRosterTxt=CreateStretchText("ResidentDossierRoster",intelCardRect,new Vector2(0f,1f),new Vector2(1f,1f),new Vector2(.5f,1f),new Vector2(20f,-166f),new Vector2(-20f,-76f),uiFont,"รายชื่อชาวเมือง",15,FontStyle.Bold,TextAnchor.UpperLeft,BodyTextColor);
            Button intelCloseBtn = CreateEdgeAnchoredButton(
                "Btn_CloseIntelNotes",
                intelCardRect,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-20f, -18f),
                new Vector2(124f, 40f),
                uiFont,
                "[Esc] ปิด",
                15,
                ButtonNeutralColor,
                out _,
                out _);

            Button[] realStampButtons=new Button[6];
            Button[] fakeStampButtons=new Button[6];
            Text[] verdictLabelTexts=new Text[6];
            Text[] residentNameTexts=new Text[6];
            List<RectTransform> intelControls=new List<RectTransform>(16){intelHeaderTxt.rectTransform,residentRosterTxt.rectTransform,intelCloseBtn.GetComponent<RectTransform>()};
            List<RectTransform> verdictRowParents=new List<RectTransform>(6);
            string[] residentNpcIds={"npc_civilian_ivan","npc_civilian_nadia","npc_spy_viktor","npc_civilian_boris","npc_civilian_elena","npc_civilian_dmitri"};
            string[] residentDisplayNames={"IVAN PETROV","NADIA MOROZOVA","VIKTOR VOLKOV","BORIS KALININ","ELENA KRYLOVA","DMITRI SOKOLOV"};
            for(int i=0;i<6;i++)
            {
                GameObject verdictRow=CreateEdgeAnchoredPanel("ResidentVerdictRow_"+i,intelCardRect,new Vector2(0f,1f),new Vector2(1f,1f),new Vector2(.5f,1f),new Vector2(0f,-174f-i*25f),new Vector2(-40f,23f),new Color(.10f,.13f,.17f,.96f),false);
                RectTransform verdictRowRect=verdictRow.GetComponent<RectTransform>();
                intelControls.Add(verdictRowRect);
                verdictRowParents.Add(verdictRowRect);
                residentNameTexts[i]=CreateStretchText("ResidentName_"+i,verdictRowRect,new Vector2(0f,0f),new Vector2(.43f,1f),new Vector2(0f,.5f),new Vector2(8f,0f),Vector2.zero,uiFont,residentDisplayNames[i],12,FontStyle.Bold,TextAnchor.MiddleLeft,BodyTextColor);
                verdictLabelTexts[i]=CreateStretchText("ResidentVerdict_"+i,verdictRowRect,new Vector2(.44f,0f),new Vector2(.65f,1f),new Vector2(.5f,.5f),Vector2.zero,Vector2.zero,uiFont,"ยังไม่ยืนยัน",10,FontStyle.Bold,TextAnchor.MiddleCenter,MutedTextColor);
                realStampButtons[i]=CreateEdgeAnchoredButton("StampReal_"+i,verdictRowRect,new Vector2(.70f,.5f),new Vector2(.70f,.5f),new Vector2(0f,.5f),Vector2.zero,new Vector2(92f,20f),uiFont,"จริง",10,new Color(.12f,.42f,.27f,1f),out _,out _);
                fakeStampButtons[i]=CreateEdgeAnchoredButton("StampFake_"+i,verdictRowRect,new Vector2(.70f,.5f),new Vector2(.70f,.5f),new Vector2(0f,.5f),new Vector2(98f,0f),new Vector2(92f,20f),uiFont,"ปลอม",10,new Color(.52f,.14f,.17f,1f),out _,out _);
            }

            GameObject intelScrollGo = CreateStretchPanel(
                "IntelScrollView",
                intelCardRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(20f, 20f),
                new Vector2(-20f, -350f),
                SubPanelBgColor,
                true);
            intelControls.Add(intelScrollGo.GetComponent<RectTransform>());
            RectTransform intelScrollRectTransform = intelScrollGo.GetComponent<RectTransform>();
            ScrollRect intelScrollRect = intelScrollGo.AddComponent<ScrollRect>();
            intelScrollRect.horizontal = false;
            intelScrollRect.vertical = true;
            intelScrollRect.movementType = ScrollRect.MovementType.Clamped;
            intelScrollRect.scrollSensitivity = 28f;

            GameObject intelViewportGo = new GameObject("Viewport", typeof(RectTransform));
            intelViewportGo.transform.SetParent(intelScrollRectTransform, false);
            RectTransform intelViewportRect = intelViewportGo.GetComponent<RectTransform>();
            StretchFull(intelViewportRect, 6f, 6f);
            intelViewportGo.AddComponent<RectMask2D>();

            GameObject intelEmptyHintGo = new GameObject("EmptyIntelHintText", typeof(RectTransform));
            intelEmptyHintGo.transform.SetParent(intelViewportRect, false);
            RectTransform intelEmptyHintRect = intelEmptyHintGo.GetComponent<RectTransform>();
            StretchFull(intelEmptyHintRect, 14f, 14f);
            Text intelEmptyHintTxt = intelEmptyHintGo.AddComponent<Text>();
            intelEmptyHintTxt.font = uiFont;
            intelEmptyHintTxt.fontSize = 17;
            intelEmptyHintTxt.alignment = TextAnchor.UpperLeft;
            intelEmptyHintTxt.color = MutedTextColor;
            intelEmptyHintTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            intelEmptyHintTxt.verticalOverflow = VerticalWrapMode.Overflow;
            intelEmptyHintTxt.raycastTarget = false;
            intelEmptyHintTxt.text = "ยังไม่มีข่าวกรองจากการอ่านใจหรือล้วงกระเป๋า\nย่องไปด้านหลังชาวเมืองในลาน: [F] ถอนเส้นผม, [R] ล้วงกระเป๋า";

            GameObject intelContentGo = new GameObject("Content", typeof(RectTransform));
            intelContentGo.transform.SetParent(intelViewportRect, false);
            RectTransform intelContentRect = intelContentGo.GetComponent<RectTransform>();
            intelContentRect.anchorMin = new Vector2(0f, 1f);
            intelContentRect.anchorMax = new Vector2(1f, 1f);
            intelContentRect.pivot = new Vector2(0.5f, 1f);
            intelContentRect.anchoredPosition = Vector2.zero;
            intelContentRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup intelContentVlg = intelContentGo.AddComponent<VerticalLayoutGroup>();
            intelContentVlg.padding = new RectOffset(6, 6, 6, 6);
            intelContentVlg.spacing = 8f;
            intelContentVlg.childAlignment = TextAnchor.UpperCenter;
            intelContentVlg.childControlWidth = true;
            intelContentVlg.childControlHeight = true;
            intelContentVlg.childForceExpandWidth = true;
            intelContentVlg.childForceExpandHeight = false;

            ContentSizeFitter intelContentFitter = intelContentGo.AddComponent<ContentSizeFitter>();
            intelContentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            intelContentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            intelScrollRect.viewport = intelViewportRect;
            intelScrollRect.content = intelContentRect;

            GameObject[] intelRowObjects = new GameObject[IntelRowPoolSize];
            Image[] intelRowBackgrounds = new Image[IntelRowPoolSize];
            Text[] intelRowTexts = new Text[IntelRowPoolSize];
            for (int i = 0; i < IntelRowPoolSize; i++)
            {
                GameObject rowGo = new GameObject($"IntelRow_{i}", typeof(RectTransform));
                rowGo.transform.SetParent(intelContentRect, false);
                Image rowBg = rowGo.AddComponent<Image>();
                rowBg.color = new Color(0.10f, 0.28f, 0.34f, 0.96f);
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
                rowTxt.font = uiFont;
                rowTxt.fontSize = 16;
                rowTxt.color = BodyTextColor;
                rowTxt.alignment = TextAnchor.UpperLeft;
                rowTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                rowTxt.verticalOverflow = VerticalWrapMode.Overflow;
                rowTxt.raycastTarget = false;
                rowTxt.text = string.Empty;

                rowGo.SetActive(false);
                intelRowObjects[i] = rowGo;
                intelRowBackgrounds[i] = rowBg;
                intelRowTexts[i] = rowTxt;
            }

            // 10. CombatHudRoot (Slim Back Alley Combat HUD, hidden 100% during TownExploration)
            GameObject combatRootGo = CreateStretchPanel(
                "CombatHudRoot",
                canvasRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(16f, 16f),
                new Vector2(-16f, -16f),
                new Color(0f, 0f, 0f, 0f),
                false);
            RectTransform combatRootRect = combatRootGo.GetComponent<RectTransform>();

            GameObject playerHpBox = CreateEdgeAnchoredPanel(
                "PlayerHpBox",
                combatRootRect,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -14f),
                new Vector2(520f, 74f),
                PanelBgColor,
                false);
            RectTransform playerHpBoxRect = playerHpBox.GetComponent<RectTransform>();
            CreateStretchText(
                "PlayerCombatLabel",
                playerHpBoxRect,
                new Vector2(0f, 0.52f),
                new Vector2(0.48f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(14f, 2f),
                new Vector2(-4f, -6f),
                uiFont,
                "นักสืบ",
                17,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                HeaderTextColor);
            Text playerHpTxt = CreateStretchText(
                "PlayerHpText",
                playerHpBoxRect,
                new Vector2(0.48f, 0.52f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(4f, 2f),
                new Vector2(-14f, -6f),
                uiFont,
                "พลังชีวิตผู้เล่น: 100 / 100",
                17,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                new Color(0.54f, 0.96f, 0.68f, 1f));
            Slider playerHpSlider = CreateStretchSlider(
                "PlayerHpSlider",
                playerHpBoxRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(14f, 12f),
                new Vector2(-14f, 34f),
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
                new Vector2(520f, 74f),
                PanelBgColor,
                false);
            RectTransform enemyHpBoxRect = enemyHpBox.GetComponent<RectTransform>();
            Text enemyNameTxt = CreateStretchText(
                "EnemyNameText",
                enemyHpBoxRect,
                new Vector2(0f, 0.52f),
                new Vector2(0.52f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(14f, 2f),
                new Vector2(-4f, -6f),
                uiFont,
                "เป้าหมายศัตรู",
                17,
                FontStyle.Bold,
                TextAnchor.MiddleLeft,
                new Color(0.98f, 0.68f, 0.68f, 1f));
            Text enemyHpTxt = CreateStretchText(
                "EnemyHpText",
                enemyHpBoxRect,
                new Vector2(0.52f, 0.52f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(4f, 2f),
                new Vector2(-14f, -6f),
                uiFont,
                "พลังชีวิตศัตรู: 100 / 100",
                17,
                FontStyle.Bold,
                TextAnchor.MiddleRight,
                new Color(0.98f, 0.56f, 0.56f, 1f));
            Slider enemyHpSlider = CreateStretchSlider(
                "EnemyHpSlider",
                enemyHpBoxRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(14f, 12f),
                new Vector2(-14f, 34f),
                0f,
                100f,
                true,
                SliderBgColor,
                EnemyHpFillColor);

            GameObject buffBadgeGo = CreateEdgeAnchoredPanel(
                "MindReadBuffBadge",
                combatRootRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -100f),
                new Vector2(840f, 42f),
                new Color(0.06f, 0.44f, 0.52f, 0.96f),
                false);
            RectTransform buffBadgeRect = buffBadgeGo.GetComponent<RectTransform>();
            Text buffTxt = CreateLabel("MindReadBuffText", buffBadgeRect, uiFont, "โบนัสอ่านใจทำงาน", 18, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.84f, 1f, 1f, 1f));
            StretchFull(buffTxt.rectTransform, 12f, 4f);

            GameObject telegraphBannerGo = CreateEdgeAnchoredPanel(
                "TelegraphBanner",
                combatRootRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -152f),
                new Vector2(840f, 72f),
                new Color(0.14f, 0.16f, 0.21f, 0.94f),
                false);
            RectTransform telegraphBannerRect = telegraphBannerGo.GetComponent<RectTransform>();
            Image telegraphBannerBg = telegraphBannerGo.GetComponent<Image>();
            Text telegraphTxt = CreateStretchText(
                "EnemyStateTelegraphText",
                telegraphBannerRect,
                new Vector2(0f, 0.42f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                new Vector2(16f, 2f),
                new Vector2(-16f, -6f),
                uiFont,
                "ศัตรูพร้อมแล้ว",
                21,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                Color.white);
            Slider telegraphSlider = CreateStretchSlider(
                "TelegraphProgressSlider",
                telegraphBannerRect,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(20f, 10f),
                new Vector2(-20f, 24f),
                0f,
                1f,
                false,
                SliderBgColor,
                TelegraphFillColor);

            GameObject combatEventGo = CreateEdgeAnchoredPanel(
                "CombatEventBanner",
                combatRootRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -234f),
                new Vector2(760f, 40f),
                new Color(0.08f, 0.10f, 0.14f, 0.84f),
                false);
            RectTransform combatEventRect = combatEventGo.GetComponent<RectTransform>();
            Text combatEventBannerTxt = CreateLabel("CombatEventBannerText", combatEventRect, uiFont, string.Empty, 17, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.46f, 1f));
            StretchFull(combatEventBannerTxt.rectTransform, 12f, 4f);

            GameObject combatControlsBar = CreateEdgeAnchoredPanel(
                "CombatControlsBar",
                combatRootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 14f),
                new Vector2(920f, 92f),
                PanelBgColor,
                false);
            RectTransform combatControlsRect = combatControlsBar.GetComponent<RectTransform>();
            Text combatHintTxt = CreateStretchText(
                "CombatInputHint",
                combatControlsRect,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(16f, -30f),
                new Vector2(-16f, -6f),
                uiFont,
                "WASD เดิน | J โจมตีเบา | K โจมตีหนัก | เว้นวรรค ปัดป้อง/ตั้งรับ",
                15,
                FontStyle.Normal,
                TextAnchor.MiddleCenter,
                MutedTextColor);

            Button lightBtn = CreateAnchoredButton("Btn_LightAttack", combatControlsRect, 22f, 10f, 276f, 48f, uiFont, "โจมตีเบา (J)", 18, ButtonActionColor, out _, out _);
            Button heavyBtn = CreateAnchoredButton("Btn_HeavyAttack", combatControlsRect, 322f, 10f, 276f, 48f, uiFont, "โจมตีหนัก (K)", 18, ButtonLureColor, out _, out _);
            Button parryBtn = CreateAnchoredButton("Btn_ParryBlock", combatControlsRect, 622f, 10f, 276f, 48f, uiFont, "ปัดป้อง / ตั้งรับ (เว้นวรรค)", 18, ButtonParryColor, out Image parryImg, out Text parryTxt);
            MindGame.UI.ParryBlockButtonHandler parryHandler = parryBtn.gameObject.AddComponent<MindGame.UI.ParryBlockButtonHandler>();
            parryHandler.ConfigureReferences(combatHudController);
            List<Button> combatButtons = new List<Button>(3) { lightBtn, heavyBtn, parryBtn };

            // 10b. Theft timing and police pursuit feedback.
            MindGame.UI.StealthJuiceOverlayView stealthJuice = canvasGo.AddComponent<MindGame.UI.StealthJuiceOverlayView>();
            GameObject qtePanel = CreateCenteredPanel("TheftQtePanel", canvasRect, 620f, 220f, PanelBgColor);
            RectTransform qteRect = qtePanel.GetComponent<RectTransform>();
            Text qteTitle = CreateStretchText("TheftQteTitle", qteRect, new Vector2(.06f,.70f), new Vector2(.94f,.95f), new Vector2(.5f,.5f), Vector2.zero, Vector2.zero, uiFont, "ล้วงกระเป๋า — กดให้ตรงจังหวะ", 20, FontStyle.Bold, TextAnchor.MiddleCenter, HeaderTextColor);
            Text qteDirection = CreateStretchText("TheftQteDirection", qteRect, new Vector2(.28f,.30f), new Vector2(.72f,.68f), new Vector2(.5f,.5f), Vector2.zero, Vector2.zero, uiFont, "←", 48, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(.42f,.92f,.96f,1f));
            Text qteBeat = CreateStretchText("TheftQteBeat", qteRect, new Vector2(.06f,.06f), new Vector2(.94f,.26f), new Vector2(.5f,.5f), Vector2.zero, Vector2.zero, uiFont, "จังหวะ 1 / 3", 15, FontStyle.Bold, TextAnchor.MiddleCenter, BodyTextColor);
            GameObject qteTrackGo = CreateEdgeAnchoredPanel("TheftQteTimerTrack", qteRect, new Vector2(.08f,.02f), new Vector2(.92f,.02f), new Vector2(0f,.5f), Vector2.zero, new Vector2(0f,5f), SliderBgColor, false);
            Image qteTimer = CreateEdgeAnchoredPanel("TheftQteTimerFill", qteTrackGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0f,.5f), Vector2.zero, Vector2.zero, new Color(.95f,.60f,.18f,1f), false).GetComponent<Image>();
            qteTimer.type = Image.Type.Filled; qteTimer.fillMethod = Image.FillMethod.Horizontal; qteTimer.fillOrigin = (int)Image.OriginHorizontal.Left;
            GameObject pursuitPanel = CreateEdgeAnchoredPanel("PolicePursuitPanel", canvasRect, new Vector2(.5f,1f), new Vector2(.5f,1f), new Vector2(.5f,1f), new Vector2(0f,-116f), new Vector2(720f,72f), PanelBgColor, false);
            RectTransform pursuitRect = pursuitPanel.GetComponent<RectTransform>();
            Text pursuitStatus = CreateStretchText("PolicePursuitStatus", pursuitRect, new Vector2(.03f,.36f), new Vector2(.97f,.94f), new Vector2(.5f,.5f), Vector2.zero, Vector2.zero, uiFont, "ตำรวจไล่ตาม • หนีพ้น 0 / 3 • หลบสายตาและหนีให้พ้น", 15, FontStyle.Bold, TextAnchor.MiddleCenter, HeaderTextColor);
            GameObject pursuitTrack = CreateEdgeAnchoredPanel("PolicePursuitTrack", pursuitRect, new Vector2(.04f,.08f), new Vector2(.96f,.08f), new Vector2(0f,.5f), Vector2.zero, new Vector2(0f,5f), SliderBgColor, false);
            Image pursuitProgress = CreateEdgeAnchoredPanel("PolicePursuitProgress", pursuitTrack.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0f,.5f), Vector2.zero, Vector2.zero, new Color(.86f,.24f,.2f,1f), false).GetComponent<Image>();
            pursuitProgress.type = Image.Type.Filled; pursuitProgress.fillMethod = Image.FillMethod.Horizontal; pursuitProgress.fillOrigin = (int)Image.OriginHorizontal.Left;
            GameObject dangerGo = CreateFullscreenPanel("StealthDangerFlash", canvasRect, new Color(.75f,.04f,.03f,0f));
            Image dangerFlash = dangerGo.GetComponent<Image>(); dangerFlash.raycastTarget = false;
            qtePanel.SetActive(false); pursuitPanel.SetActive(false);
            stealthJuice.ConfigureReferences(qtePanel, qteTitle, qteDirection, qteBeat, qteTimer, pursuitPanel, pursuitStatus, pursuitProgress, dangerFlash);

            // 11. EndStateOverlayRoot (fullscreen dim + centered 740x440 card, hidden by default)
            GameObject endOverlayRoot = CreateFullscreenPanel("EndStateOverlayRoot", canvasRect, new Color(0.02f, 0.02f, 0.04f, 0.86f));
            RectTransform endBackdropRect = endOverlayRoot.GetComponent<RectTransform>();
            GameObject endCard = CreateCenteredPanel("EndStateCard", endBackdropRect, 740f, 510f, PanelBgColor);
            RectTransform endCardRect = endCard.GetComponent<RectTransform>();
            VerticalLayoutGroup endVlg = endCard.AddComponent<VerticalLayoutGroup>();
            endVlg.padding = new RectOffset(24, 24, 24, 24);
            endVlg.spacing = 14f;
            endVlg.childAlignment = TextAnchor.UpperCenter;
            endVlg.childControlWidth = true;
            endVlg.childControlHeight = false;
            endVlg.childForceExpandWidth = true;
            endVlg.childForceExpandHeight = false;

            Image endHeaderBanner = CreateLayoutImage("EndHeaderBanner", endCardRect, new Color(0.14f, 0.56f, 0.28f, 0.98f), 72f);
            Text endHeaderTxt = CreateLabel("EndHeaderText", endHeaderBanner.rectTransform, uiFont, "ชนะ — ภารกิจสำเร็จ", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            StretchFull(endHeaderTxt.rectTransform, 12f, 6f);

            Text endReasonTxt = CreateLayoutLabel("EndReasonText", endCardRect, uiFont, "สาเหตุ: กำจัดภัยคุกคามทั้งหมดแล้ว", 21, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.88f, 0.52f, 1f), 38f);
            Text endDetailTxt = CreateLayoutLabel("EndDetailText", endCardRect, uiFont, "รายละเอียดภารกิจ", 19, FontStyle.Normal, TextAnchor.MiddleCenter, BodyTextColor, 108f);
            endDetailTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            endDetailTxt.verticalOverflow = VerticalWrapMode.Truncate;

            Text endCountersTxt = CreateLayoutLabel("EndCountersText", endCardRect, uiFont, "สายลับที่จัดการแล้ว: 0 / 1   |   ข่าวกรองที่เก็บได้: 0", 20, FontStyle.Bold, TextAnchor.MiddleCenter, HeaderTextColor, 40f);
            Button restartBtn = CreateLayoutButton("Btn_RestartPrototype", endCardRect, uiFont, "เริ่มภารกิจใหม่", 18, ButtonActionColor, 50f, out _, out _);
            Button endSelectChapter=CreateLayoutButton("Btn_EndSelectChapter",endCardRect,uiFont,"เลือกบท",17,ButtonNeutralColor,46f,out _,out _);
            Button endMainMenu=CreateLayoutButton("Btn_EndMainMenu",endCardRect,uiFont,"เมนูหลัก",17,ButtonNeutralColor,46f,out _,out _);
            List<Button> endButtons = new List<Button>(3) { restartBtn, endSelectChapter, endMainMenu };

            // v3 campaign screens; roots are event-driven and remain hidden outside their phase.
            GameObject menuRoot = CreateFullscreenPanel("MainMenuRoot", canvasRect, new Color(0.01f, 0.02f, 0.035f, 0.78f));
            RectTransform menuRect = menuRoot.GetComponent<RectTransform>();
            GameObject menuArtGo=new GameObject("TitleKeyArt",typeof(RectTransform));menuArtGo.transform.SetParent(menuRect,false);RectTransform menuArtRect=menuArtGo.GetComponent<RectTransform>();menuArtRect.anchorMin=new Vector2(.52f,0f);menuArtRect.anchorMax=Vector2.one;menuArtRect.offsetMin=Vector2.zero;menuArtRect.offsetMax=Vector2.zero;RawImage menuArt=menuArtGo.AddComponent<RawImage>();menuArt.raycastTarget=false;
            GameObject menuPanel = CreateEdgeAnchoredPanel("MainMenuObsidianPanel", menuRect, Vector2.zero, new Vector2(0.52f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.025f, 0.035f, 0.05f, 0.96f), false);
            RectTransform menuPanelRect = menuPanel.GetComponent<RectTransform>();
            List<RectTransform> menuControls=new List<RectTransform>(7);
            Text menuTitle = CreateStretchText("MainMenuTitle", menuPanelRect, new Vector2(0.09f, 0.70f), new Vector2(0.92f, 0.88f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, uiFont, "MIND GAME", 56, FontStyle.Bold, TextAnchor.MiddleLeft, HeaderTextColor);
            Text menuSubtitle = CreateStretchText("MainMenuSubtitle", menuPanelRect, new Vector2(0.09f, 0.62f), new Vector2(0.94f, 0.68f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, uiFont, "เขต 9 · สงครามเย็นและภารกิจต่อต้านข่าวกรอง", 18, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.78f, 0.62f, 0.30f, 1f));
            Image menuDivider=CreateStretchPanel("MainMenuBrassDivider",menuPanelRect,new Vector2(.09f,.688f),new Vector2(.52f,.691f),new Vector2(0f,.5f),Vector2.zero,Vector2.zero,new Color(.78f,.62f,.30f,1f),false).GetComponent<Image>();
            Button menuResume = CreateAnchoredButton("Btn_ResumeOperation", menuPanelRect, 96f, 420f, 420f, 54f, uiFont, "ทำภารกิจต่อ", 18, ButtonNeutralColor, out _, out _);
            Button menuStart = CreateAnchoredButton("Btn_StartOperation", menuPanelRect, 96f, 350f, 420f, 54f, uiFont, "เริ่มภารกิจ", 18, ButtonActionColor, out _, out _);
            Button menuChapters = CreateAnchoredButton("Btn_SelectChapter", menuPanelRect, 96f, 280f, 420f, 54f, uiFont, "เลือกบท", 18, ButtonNeutralColor, out _, out _);
            Button menuQuit = CreateAnchoredButton("Btn_Quit", menuPanelRect, 96f, 210f, 420f, 54f, uiFont, "ออกจากเกม", 18, ButtonNeutralColor, out _, out _);
            menuControls.Add(menuTitle.rectTransform);menuControls.Add(menuSubtitle.rectTransform);menuControls.Add(menuDivider.rectTransform);menuControls.Add(menuResume.GetComponent<RectTransform>());menuControls.Add(menuStart.GetComponent<RectTransform>());menuControls.Add(menuChapters.GetComponent<RectTransform>());menuControls.Add(menuQuit.GetComponent<RectTransform>());
            mainMenuView.ConfigureReferences(menuRoot, menuTitle, menuSubtitle, menuResume, menuStart, menuChapters, menuQuit, menuArt);

            GameObject chapterRoot = CreateFullscreenPanel("ChapterSelectRoot", canvasRect, new Color(0.01f, 0.02f, 0.035f, 0.90f));
            RectTransform chapterRect = chapterRoot.GetComponent<RectTransform>();
            Text chapterHeading = CreateStretchText("ChapterSelectHeading", chapterRect, new Vector2(0.08f, 0.83f), new Vector2(0.92f, 0.93f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, uiFont, "แฟ้มคดี  /  เขต 9", 32, FontStyle.Bold, TextAnchor.MiddleLeft, HeaderTextColor);
            List<RectTransform> chapterCards=new List<RectTransform>(3);List<RectTransform> chapterControls=new List<RectTransform>(3){chapterHeading.rectTransform};List<RectTransform> chapterTextRects=new List<RectTransform>(3);List<RectTransform> chapterBannerRects=new List<RectTransform>(3);
            Text[] chapterTexts = new Text[3]; Button[] chapterButtons = new Button[3]; RawImage[] chapterBanners=new RawImage[3];
            for (int i=0;i<3;i++)
            {
                GameObject card=CreateEdgeAnchoredPanel("ChapterDossier_"+(i+1),chapterRect,new Vector2(.05f+i*.31f,.5f),new Vector2(.33f+i*.31f,.5f),new Vector2(0f,.5f),Vector2.zero,new Vector2(0f,360f),new Color(0.025f,0.035f,0.05f,0.97f),true);
                RectTransform cr=card.GetComponent<RectTransform>();chapterCards.Add(cr);
                GameObject bannerGo=new GameObject("ChapterBanner_"+(i+1),typeof(RectTransform));bannerGo.transform.SetParent(cr,false);RectTransform br=bannerGo.GetComponent<RectTransform>();br.anchorMin=new Vector2(.04f,.55f);br.anchorMax=new Vector2(.96f,.94f);br.offsetMin=br.offsetMax=Vector2.zero;chapterBannerRects.Add(br);
                chapterBanners[i]=bannerGo.AddComponent<RawImage>();chapterBanners[i].raycastTarget=false;
                chapterTexts[i]=CreateStretchText("ChapterDossierText_"+(i+1),cr,new Vector2(0.06f,0.08f),new Vector2(0.94f,0.53f),new Vector2(0.5f,0.5f),Vector2.zero,Vector2.zero,uiFont,string.Empty,19,FontStyle.Normal,TextAnchor.UpperLeft,BodyTextColor);chapterTextRects.Add(chapterTexts[i].rectTransform);chapterTexts[i].supportRichText=true;
                chapterButtons[i]=card.AddComponent<Button>();chapterButtons[i].targetGraphic=card.GetComponent<Image>();
            }
            Button chapterLaunch=CreateAnchoredButton("Btn_LaunchOperation",chapterRect,770f,90f,360f,56f,uiFont,"เริ่มภารกิจ",18,ButtonActionColor,out _,out _);
            Button chapterBack=CreateAnchoredButton("Btn_BackToMenu",chapterRect,170f,90f,300f,56f,uiFont,"กลับ",18,ButtonNeutralColor,out _,out _);
            chapterControls.Add(chapterLaunch.GetComponent<RectTransform>());chapterControls.Add(chapterBack.GetComponent<RectTransform>());
            chapterSelectView.ConfigureReferences(chapterRoot,chapterTexts,chapterButtons,chapterLaunch,chapterBack,chapterBanners);

            GameObject cutsceneRoot=CreateFullscreenPanel("IntroCutsceneRoot",canvasRect,new Color(0.005f,0.01f,0.02f,0.22f)); RectTransform cutRect=cutsceneRoot.GetComponent<RectTransform>();
            CreateEdgeAnchoredPanel("CinematicLetterboxTop",cutRect,new Vector2(0f,1f),Vector2.one,new Vector2(0.5f,1f),Vector2.zero,new Vector2(0f,110f),Color.black,false);
            CreateEdgeAnchoredPanel("CinematicLetterboxBottom",cutRect,Vector2.zero,new Vector2(1f,0f),new Vector2(0.5f,0f),Vector2.zero,new Vector2(0f,110f),Color.black,false);
            GameObject cinematicCard=CreateEdgeAnchoredPanel("CutsceneNarrationCard",cutRect,new Vector2(0.08f,0f),new Vector2(0.92f,0f),new Vector2(0.5f,0f),new Vector2(0f,130f),new Vector2(0f,210f),new Color(0.02f,0.03f,0.045f,0.84f),false); RectTransform cineRect=cinematicCard.GetComponent<RectTransform>();
            GameObject cutArtGo=new GameObject("CutsceneKeyframeArt",typeof(RectTransform)); cutArtGo.transform.SetParent(cutRect,false); StretchFull(cutArtGo.GetComponent<RectTransform>(),0f,110f); RawImage cutArt=cutArtGo.AddComponent<RawImage>(); cutArt.color=Color.white; cutArt.raycastTarget=false;
            Text cutStamp=CreateStretchText("CutsceneLocationStamp",cutRect,new Vector2(0.08f,0.82f),new Vector2(0.92f,0.90f),new Vector2(0f,0.5f),Vector2.zero,Vector2.zero,uiFont,"เขต 9 · จัตุรัสฝั่งตะวันออก · 21:40",18,FontStyle.Bold,TextAnchor.MiddleLeft,HeaderTextColor);
            Text cutNarration=CreateStretchText("CutsceneNarration",cineRect,new Vector2(0.05f,0.40f),new Vector2(0.95f,0.88f),new Vector2(0.5f,0.5f),Vector2.zero,Vector2.zero,uiFont,"",24,FontStyle.Normal,TextAnchor.MiddleLeft,BodyTextColor);
            Text cutPips=CreateStretchText("CutsceneProgressPips",cineRect,new Vector2(0.05f,0.16f),new Vector2(0.25f,0.36f),new Vector2(0f,0.5f),Vector2.zero,Vector2.zero,uiFont,"◇ ◇ ◇ ◇",18,FontStyle.Bold,TextAnchor.MiddleLeft,new Color(0.78f,0.62f,0.30f,1f));
            Button cutContinue=CreateAnchoredButton("Btn_CutsceneContinue",cineRect,620f,18f,270f,48f,uiFont,"[เว้นวรรค / คลิก] ดำเนินต่อ",15,ButtonActionColor,out _,out _);
            Button cutSkip=CreateAnchoredButton("Btn_CutsceneSkip",cineRect,900f,18f,170f,48f,uiFont,"[Esc] ข้าม",15,ButtonNeutralColor,out _,out _);
            List<RectTransform> introControls=new List<RectTransform>(5){cutStamp.rectTransform,cutNarration.rectTransform,cutPips.rectTransform,cutContinue.GetComponent<RectTransform>(),cutSkip.GetComponent<RectTransform>()};
            introCutsceneView.ConfigureReferences(cutsceneRoot,cutStamp,cutNarration,cutPips,cutArt,cutContinue,cutSkip);

            menuRoot.SetActive(false); chapterRoot.SetActive(false); cutsceneRoot.SetActive(false);

            // 12. Wire all v2 UI controllers (0 null serialized references)
            townHudController.ConfigureReferences(
                missionBriefGo,
                missionObjectiveTxt,
                controlsLegendTxt,
                heldPropChipGo,
                heldPropAccentImg,
                heldPropTxt,
                worldPromptGo,
                worldPromptBg,
                primaryPromptTxt,
                secondaryPromptTxt,
                whisperRootGo,
                whisperGroup,
                whisperBg,
                whisperSpeakerTxt,
                whisperBodyTxt);
            townHudController.ConfigureCrouchIndicator(crouchIndicatorTxt.gameObject,heldPropIcon);
            townHudController.ConfigureV4Panels(actingCasualIndicatorTxt.gameObject,escortPanelGo,escortTitleTxt,escortDetailTxt,escortFillRect,escortFillImg,
                scrutinyPanelGo,scrutinyTitleTxt,scrutinyHintTxt,scrutinyFillRect,fakePanelGo,transmitFakeButton);

            dialogueView.ConfigureReferences(
                dialogueRootGo,
                dialogueSpeakerTxt,
                dialogueCoverTxt,
                dialogueLineTxt,
                normalActionsGo,
                observeTalkBtn,
                giveHeldBtn,
                giveHeldTxt,
                lureToAlleyBtn,
                leaveDialogueBtn,
                lureBaitsGo,
                baitBtns,
                baitTxts,
                lureBackBtn);
            dialogueView.ConfigurePortrait(residentPortrait);

            intelNotesView.ConfigureReferences(
                intelRootGo,
                intelHeaderTxt,
                intelCloseBtn,
                intelScrollRect,
                intelContentRect,
                intelEmptyHintGo,
                intelRowObjects,
                intelRowBackgrounds,
                intelRowTexts,
                residentRosterTxt);
            intelNotesView.ConfigureVerdictRows(realStampButtons,fakeStampButtons,verdictLabelTexts,residentNameTexts,residentNpcIds);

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
                buffBadgeGo,
                buffTxt,
                lightBtn,
                heavyBtn,
                parryBtn,
                parryTxt,
                parryImg,
                parryHandler,
                combatHintTxt);

            endOverlayController.ConfigureReferences(
                endOverlayRoot,
                endHeaderBanner,
                endHeaderTxt,
                endReasonTxt,
                endDetailTxt,
                endCountersTxt,
                restartBtn,
                endSelectChapter,
                endMainMenu);

            SetLayerRecursively(canvasGo, uiLayer);

            // Force canvas layout while active so every RectTransform computes final bounds before overlap audit
            Canvas.ForceUpdateCanvases();
            if (canvasRect.rect.width < 1920f || canvasRect.rect.height < 1080f)
            {
                canvasRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1920f);
                canvasRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 1080f);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(dialogueRootRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(normalActionsRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(lureBaitsRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(intelCardRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(intelContentRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(combatRootRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(combatControlsRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(endCardRect);

            // Apply initial default visibility states (Ultra-Minimal Town Exploration default)
            missionBriefGo.SetActive(true);
            heldPropChipGo.SetActive(false);
            worldPromptGo.SetActive(false);
            whisperRootGo.SetActive(false);
            lureBaitsGo.SetActive(false);
            dialogueRootGo.SetActive(false);
            intelRootGo.SetActive(false);
            buffBadgeGo.SetActive(false);
            combatRootGo.SetActive(false);
            endOverlayRoot.SetActive(false);
            escortPanelGo.SetActive(false); scrutinyPanelGo.SetActive(false); fakePanelGo.SetActive(false);

            RunUIAudit(
                activeScene,
                uiFont,
                scaler,
                canvasRect,
                eventSystem,
                missionBriefRect,
                heldPropChipRect,
                worldPromptRect,
                whisperRootRect,
                dialogueRootRect,
                intelCardRect,
                combatRootRect,
                playerHpBoxRect,
                enemyHpBoxRect,
                buffBadgeRect,
                telegraphBannerRect,
                combatEventRect,
                combatControlsRect,
                endCardRect,
                normalDialogueButtons,
                lureDialogueButtons,
                combatButtons,
                endButtons,
                intelControls,
                menuControls,
                chapterCards,
                chapterControls,
                chapterTextRects,
                chapterBannerRects,
                introControls);
            AuditV4TopPanels(scaler,missionBriefRect,heldPropChipRect,worldPromptRect,whisperRootRect,escortPanelRect,scrutinyPanelRect,fakePanelRect,intelCardRect,verdictRowParents);

            EditorUtility.SetDirty(audioService);
            EditorUtility.SetDirty(eventSystem);
            EditorUtility.SetDirty(townHudController);
            EditorUtility.SetDirty(dialogueView);
            EditorUtility.SetDirty(intelNotesView);
            EditorUtility.SetDirty(combatHudController);
            EditorUtility.SetDirty(endOverlayController);
            EditorUtility.SetDirty(mainMenuView); EditorUtility.SetDirty(chapterSelectView); EditorUtility.SetDirty(introCutsceneView);
            EditorUtility.SetDirty(parryHandler);

            EditorSceneManager.MarkSceneDirty(activeScene);
            ServiceRegistry.ClearAll();
        }

        public static void RebuildMindGameUiAndSave()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/MindGame.unity", OpenSceneMode.Single);
            BuildUIIntoActiveScene();
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException("[UISceneBuilder] Failed to save Assets/_Project/Scenes/MindGame.unity after rebuilding UI.");
            }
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
            Transform existingMusic = systemsGo.transform.Find(BackgroundMusicChildName);
            if (existingMusic != null)
            {
                UnityEngine.Object.DestroyImmediate(existingMusic.gameObject);
            }

            AudioClip backgroundMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(BackgroundMusicAssetPath);
            if (backgroundMusic == null)
            {
                throw new InvalidOperationException("[UISceneBuilder] Required background music could not be imported at " + BackgroundMusicAssetPath);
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

            GameObject musicGo = new GameObject(BackgroundMusicChildName);
            musicGo.transform.SetParent(systemsGo.transform, false);
            AudioSource musicSource = musicGo.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.volume = 0.12f;

            audioService.ConfigureReferences(sources, 0.45f, musicSource, backgroundMusic, 0.12f);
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
            Color color,
            bool raycastTarget)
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
            img.sprite = cachedFrameSprite;
            if (img.sprite != null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }
            img.material = null;
            img.color = color;
            img.raycastTarget = raycastTarget;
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
            Color color,
            bool raycastTarget)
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
            img.sprite = cachedFrameSprite;
            if (img.sprite != null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }
            img.material = null;
            img.color = color;
            img.raycastTarget = raycastTarget;
            return go;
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

        private static Button CreateEdgeAnchoredButton(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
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
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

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
            Font uiFont,
            CanvasScaler scaler,
            RectTransform canvasRect,
            EventSystem eventSystem,
            RectTransform missionBriefRect,
            RectTransform heldPropChipRect,
            RectTransform worldPromptRect,
            RectTransform whisperRootRect,
            RectTransform dialogueRootRect,
            RectTransform intelCardRect,
            RectTransform combatRootRect,
            RectTransform playerHpBoxRect,
            RectTransform enemyHpBoxRect,
            RectTransform buffBadgeRect,
            RectTransform telegraphBannerRect,
            RectTransform combatEventRect,
            RectTransform combatControlsRect,
            RectTransform endCardRect,
            List<Button> normalDialogueButtons,
            List<Button> lureDialogueButtons,
            List<Button> combatButtons,
            List<Button> endButtons,
            List<RectTransform> intelControls,
            List<RectTransform> menuControls,
            List<RectTransform> chapterCards,
            List<RectTransform> chapterControls,
            List<RectTransform> chapterTextRects,
            List<RectTransform> chapterBannerRects,
            List<RectTransform> introControls)
        {
            int missingScripts = 0;
            int nullRefs = 0;
            int invalidFonts = 0;
            int tmpComponents = 0;
            int textCount = 0;
            int overlapErrors = 0;
            int clipErrors = 0;
            bool hasMenu=false, hasChapter=false, hasCutscene=false, hasMinimal=false, hasDialogue=false, hasIntel=false, hasCombat=false, hasEnd=false;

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
                if(go.GetComponent<MindGame.UI.MainMenuView>()!=null)hasMenu=true;
                if(go.GetComponent<MindGame.UI.ChapterSelectView>()!=null)hasChapter=true;
                if(go.GetComponent<MindGame.UI.IntroCutsceneView>()!=null)hasCutscene=true;
                if(go.GetComponent<MindGame.UI.MinimalTownHudController>()!=null)hasMinimal=true;
                if(go.GetComponent<MindGame.UI.DialogueInteractionView>()!=null)hasDialogue=true;
                if(go.GetComponent<MindGame.UI.IntelNotesOverlayView>()!=null)hasIntel=true;
                if(go.GetComponent<MindGame.UI.CombatHUDView>()!=null)hasCombat=true;
                if(go.GetComponent<MindGame.UI.EndStateOverlayView>()!=null)hasEnd=true;

                Text txt = go.GetComponent<Text>();
                if (txt != null)
                {
                    textCount++;
                    if (txt.font != uiFont)
                    {
                        invalidFonts++;
                        Debug.LogError($"[UISceneBuilder] Text '{go.name}' does not use NotoSansThai.ttf.");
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

            InputSystemUIInputModule uiModule = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (uiModule.actionsAsset == null)
            {
                throw new InvalidOperationException("[UISceneBuilder] InputSystemUIInputModule.actionsAsset is null.");
            }

            // Button group overlap audit on reference 1920x1080 canvas
            overlapErrors += CheckRectOverlaps("NormalDialogueButtons", normalDialogueButtons);
            overlapErrors += CheckRectOverlaps("LureDialogueButtons", lureDialogueButtons);
            overlapErrors += CheckRectOverlaps("CombatButtons", combatButtons);
            overlapErrors += CheckRectOverlaps("EndButtons", endButtons);

            // Multi-resolution clipping & pairwise overlap audit across 1920x1080, 1920x1200, 1280x960, 2560x1080
            for (int r = 0; r < AuditResolutions.Length; r++)
            {
                Vector2Int res = AuditResolutions[r];
                ComputeLogicalCanvasSize(scaler, res.x, res.y, out float canvasW, out float canvasH);
                AuditRectGroup("MainMenu controls",menuControls,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditRectGroup("Chapter cards",chapterCards,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditRectGroup("Chapter controls",chapterControls,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditRectGroup("Chapter card text",chapterTextRects,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditRectGroup("Chapter banners",chapterBannerRects,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditRectGroup("Intro cutscene controls",introControls,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditRectGroup("Intel dossier controls",intelControls,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditButtonGroup("Dialogue action buttons",normalDialogueButtons,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditButtonGroup("Lure choice buttons",lureDialogueButtons,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditButtonGroup("Combat buttons",combatButtons,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditButtonGroup("End-state buttons",endButtons,res,canvasW,canvasH,ref overlapErrors,ref clipErrors);
                AuditCrossGroup("Chapter cards",chapterCards,"Chapter controls",chapterControls,res,canvasW,canvasH,ref overlapErrors);
                AuditCrossGroup("Chapter text",chapterTextRects,"Chapter banners",chapterBannerRects,res,canvasW,canvasH,ref overlapErrors);

                Rect briefRect = ComputeLogicalPanelRect(missionBriefRect, canvasW, canvasH);
                Rect chipRect = ComputeLogicalPanelRect(heldPropChipRect, canvasW, canvasH);
                Rect promptRect = ComputeLogicalPanelRect(worldPromptRect, canvasW, canvasH);
                Rect whisperRect = ComputeLogicalPanelRect(whisperRootRect, canvasW, canvasH);
                Rect dlgRect = ComputeLogicalPanelRect(dialogueRootRect, canvasW, canvasH);
                Rect intelRect = ComputeLogicalPanelRect(intelCardRect, canvasW, canvasH);
                Rect combatSafeRect = ComputeLogicalPanelRect(combatRootRect, canvasW, canvasH);
                Rect endRect = ComputeLogicalPanelRect(endCardRect, canvasW, canvasH);

                Rect[] topLevelRects =
                {
                    briefRect,
                    chipRect,
                    promptRect,
                    whisperRect,
                    dlgRect,
                    intelRect,
                    combatSafeRect,
                    endRect
                };
                string[] topLevelNames =
                {
                    "MissionBriefBar",
                    "HeldPropChip",
                    "WorldPromptPill",
                    "WhisperSubtitleBar",
                    "DialogueInteractionRoot",
                    "IntelNotesCard",
                    "CombatHudRoot",
                    "EndStateCard"
                };

                for (int p = 0; p < topLevelRects.Length; p++)
                {
                    if (IsRectClipped(topLevelRects[p], canvasW, canvasH))
                    {
                        clipErrors++;
                        Debug.LogError($"[UISceneBuilder] Clipping on {res.x}x{res.y} (canvas {canvasW:F1}x{canvasH:F1}): {topLevelNames[p]} rect={topLevelRects[p]}");
                    }
                }

                // Pairwise overlap among Town exploration HUD panels
                overlapErrors += CheckLogicalPairOverlap(res, "MissionBriefBar", briefRect, "HeldPropChip", chipRect);
                overlapErrors += CheckLogicalPairOverlap(res, "MissionBriefBar", briefRect, "WorldPromptPill", promptRect);
                overlapErrors += CheckLogicalPairOverlap(res, "MissionBriefBar", briefRect, "WhisperSubtitleBar", whisperRect);
                overlapErrors += CheckLogicalPairOverlap(res, "HeldPropChip", chipRect, "WorldPromptPill", promptRect);
                overlapErrors += CheckLogicalPairOverlap(res, "HeldPropChip", chipRect, "WhisperSubtitleBar", whisperRect);
                overlapErrors += CheckLogicalPairOverlap(res, "WorldPromptPill", promptRect, "WhisperSubtitleBar", whisperRect);

                // Dialogue strip vs persistent/semi-persistent Town HUD panels
                overlapErrors += CheckLogicalPairOverlap(res, "MissionBriefBar", briefRect, "DialogueInteractionRoot", dlgRect);
                overlapErrors += CheckLogicalPairOverlap(res, "HeldPropChip", chipRect, "DialogueInteractionRoot", dlgRect);

                // Combat sub-panels inside CombatHudRoot
                Rect pHpRect = ComputeChildRectInCanvas(playerHpBoxRect, combatSafeRect);
                Rect eHpRect = ComputeChildRectInCanvas(enemyHpBoxRect, combatSafeRect);
                Rect bBadgeRect = ComputeChildRectInCanvas(buffBadgeRect, combatSafeRect);
                Rect teleRect = ComputeChildRectInCanvas(telegraphBannerRect, combatSafeRect);
                Rect evtRect = ComputeChildRectInCanvas(combatEventRect, combatSafeRect);
                Rect ctrlRect = ComputeChildRectInCanvas(combatControlsRect, combatSafeRect);

                Rect[] combatSubRects = { pHpRect, eHpRect, bBadgeRect, teleRect, evtRect, ctrlRect };
                string[] combatSubNames =
                {
                    "PlayerHpBox",
                    "EnemyHpBox",
                    "MindReadBuffBadge",
                    "TelegraphBanner",
                    "CombatEventBanner",
                    "CombatControlsBar"
                };

                for (int c = 0; c < combatSubRects.Length; c++)
                {
                    if (IsRectClipped(combatSubRects[c], canvasW, canvasH))
                    {
                        clipErrors++;
                        Debug.LogError($"[UISceneBuilder] Combat sub-panel clipped on {res.x}x{res.y}: {combatSubNames[c]} rect={combatSubRects[c]}");
                    }

                    for (int c2 = c + 1; c2 < combatSubRects.Length; c2++)
                    {
                        overlapErrors += CheckLogicalPairOverlap(res, combatSubNames[c], combatSubRects[c], combatSubNames[c2], combatSubRects[c2]);
                    }
                }
            }

            // Default TownExploration visibility & <10% screen coverage verification
            if (!missionBriefRect.gameObject.activeSelf ||
                heldPropChipRect.gameObject.activeSelf ||
                worldPromptRect.gameObject.activeSelf ||
                whisperRootRect.gameObject.activeSelf ||
                dialogueRootRect.gameObject.activeSelf ||
                intelCardRect.transform.parent.gameObject.activeSelf ||
                combatRootRect.gameObject.activeSelf ||
                endCardRect.transform.parent.gameObject.activeSelf)
            {
                throw new InvalidOperationException("[UISceneBuilder] Default TownExploration UI visibility state violated.");
            }

            float activeUiArea = 0f;
            for (int i = 0; i < canvasRect.childCount; i++)
            {
                Transform child = canvasRect.GetChild(i);
                if (child == null || !child.gameObject.activeSelf)
                {
                    continue;
                }

                RectTransform childRt = child.GetComponent<RectTransform>();
                if (childRt == null)
                {
                    continue;
                }

                Rect r = ComputeLogicalPanelRect(childRt, 1920f, 1080f);
                float xMin = Mathf.Clamp(r.xMin, 0f, 1920f);
                float xMax = Mathf.Clamp(r.xMax, 0f, 1920f);
                float yMin = Mathf.Clamp(r.yMin, 0f, 1080f);
                float yMax = Mathf.Clamp(r.yMax, 0f, 1080f);
                if (xMax > xMin && yMax > yMin)
                {
                    activeUiArea += (xMax - xMin) * (yMax - yMin);
                }
            }

            float totalScreenArea = 1920f * 1080f;
            float coverageFraction = activeUiArea / totalScreenArea;
            float coveragePercent = coverageFraction * 100f;

            Debug.Log(
                $"[UISceneBuilder] Audit: defaultCoverage={coveragePercent:F2}% (<10%), textCount={textCount}, " +
                $"invalidFonts={invalidFonts}, tmpComponents={tmpComponents}, missingScripts={missingScripts}, " +
                $"nullRefs={nullRefs}, overlapErrors={overlapErrors}, clipErrors={clipErrors}");

            if (missingScripts > 0 ||
                nullRefs > 0 ||
                invalidFonts > 0 ||
                tmpComponents > 0 ||
                overlapErrors > 0 ||
                clipErrors > 0 ||
                coverageFraction >= MaxDefaultUiCoverageFraction)
            {
                throw new InvalidOperationException(
                    $"[UISceneBuilder] UI audit failed: coverage={coveragePercent:F2}%, missingScripts={missingScripts}, " +
                    $"nullRefs={nullRefs}, invalidFonts={invalidFonts}, tmpComponents={tmpComponents}, " +
                    $"overlapErrors={overlapErrors}, clipErrors={clipErrors}.");
            }
            if(!hasMenu||!hasChapter||!hasCutscene||!hasMinimal||!hasDialogue||!hasIntel||!hasCombat||!hasEnd)
                throw new InvalidOperationException("[UISceneBuilder] One or more required v3 UI views are missing.");
            string[] spriteNames={"ObsidianGlassFrame","RadialAtmosphereVignette","LeftDarkGradient","BottomDarkGradient","BrassHairlineAccent","KeycapFrame"};
            for(int i=0;i<spriteNames.Length;i++)if(AssetDatabase.LoadAssetAtPath<Sprite>(ProceduralUiFolder+"/"+spriteNames[i]+".png")==null)throw new InvalidOperationException("[UISceneBuilder] Missing procedural Sprite: "+spriteNames[i]);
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

        private static void AuditV4TopPanels(CanvasScaler scaler, RectTransform mission, RectTransform held, RectTransform prompt, RectTransform whisper, RectTransform escort, RectTransform scrutiny, RectTransform fakeIntel, RectTransform intelCard, List<RectTransform> verdictRows)
        {
            RectTransform[] panels={escort,scrutiny,fakeIntel};
            string[] names={"EscortStatusPanel","ScrutinyPromptPanel","FakeIntelPanel"};
            RectTransform[] peers={mission,held,prompt,whisper};
            string[] peerNames={"MissionBriefBar","HeldPropChip","WorldPromptPill","WhisperSubtitleBar"};
            for(int r=0;r<AuditResolutions.Length;r++)
            {
                Vector2Int resolution=AuditResolutions[r];
                ComputeLogicalCanvasSize(scaler,resolution.x,resolution.y,out float canvasW,out float canvasH);
                int childOverlaps=0;int childClips=0;
                AuditDirectChildRects(mission,resolution,canvasW,canvasH,ref childOverlaps,ref childClips);
                AuditDirectChildRects(escort,resolution,canvasW,canvasH,ref childOverlaps,ref childClips);
                AuditDirectChildRects(scrutiny,resolution,canvasW,canvasH,ref childOverlaps,ref childClips);
                AuditDirectChildRects(fakeIntel,resolution,canvasW,canvasH,ref childOverlaps,ref childClips);
                AuditDirectChildRects(intelCard,resolution,canvasW,canvasH,ref childOverlaps,ref childClips);
                for(int v=0;v<verdictRows.Count;v++)AuditDirectChildRects(verdictRows[v],resolution,canvasW,canvasH,ref childOverlaps,ref childClips);
                if(childOverlaps>0||childClips>0)throw new InvalidOperationException("[UISceneBuilder] V4 child layout failed at "+resolution.x+"x"+resolution.y+": overlaps="+childOverlaps+", clips="+childClips);
                for(int i=0;i<panels.Length;i++)
                {
                    Rect panelRect=ComputeAbsoluteRect(panels[i],canvasW,canvasH);
                    if(IsRectClipped(panelRect,canvasW,canvasH))throw new InvalidOperationException("[UISceneBuilder] "+names[i]+" clipped at "+resolution.x+"x"+resolution.y+".");
                    for(int j=0;j<peers.Length;j++)
                    {
                        Rect peerRect=ComputeAbsoluteRect(peers[j],canvasW,canvasH);
                        int overlaps=CheckLogicalPairOverlap(resolution,names[i],panelRect,peerNames[j],peerRect);
                        if(overlaps>0)throw new InvalidOperationException("[UISceneBuilder] "+names[i]+" overlaps "+peerNames[j]+" at "+resolution.x+"x"+resolution.y+".");
                    }
                }
                Debug.Log("[UISceneBuilder] V4 responsive child/panel layout passed at "+resolution.x+"x"+resolution.y+" (overlaps=0, clips=0).");
            }
            if(escort.gameObject.activeSelf||scrutiny.gameObject.activeSelf||fakeIntel.gameObject.activeSelf)
                throw new InvalidOperationException("[UISceneBuilder] V4 phase panels must be inactive by default.");
        }

        private static void AuditDirectChildRects(RectTransform parent,Vector2Int resolution,float canvasW,float canvasH,ref int overlaps,ref int clips)
        {
            Rect parentRect=ComputeAbsoluteRect(parent,canvasW,canvasH);
            for(int i=0;i<parent.childCount;i++)
            {
                RectTransform child=parent.GetChild(i) as RectTransform;
                if(child==null)continue;
                Rect a=ComputeAbsoluteRect(child,canvasW,canvasH);
                if(a.xMin<parentRect.xMin-.5f||a.xMax>parentRect.xMax+.5f||a.yMin<parentRect.yMin-.5f||a.yMax>parentRect.yMax+.5f)
                {clips++;Debug.LogError("[UISceneBuilder] Child clipped at "+resolution.x+"x"+resolution.y+": "+parent.name+"/"+child.name+" "+a);}
                for(int j=i+1;j<parent.childCount;j++)
                {
                    RectTransform other=parent.GetChild(j) as RectTransform;
                    if(other==null)continue;
                    Rect b=ComputeAbsoluteRect(other,canvasW,canvasH);
                    overlaps+=CheckLogicalPairOverlap(resolution,parent.name+"/"+child.name,a,parent.name+"/"+other.name,b);
                }
            }
        }

        private static int CheckLogicalPairOverlap(Vector2Int res, string nameA, Rect rectA, string nameB, Rect rectB)
        {
            if (RectsOverlapStrict(rectA, rectB))
            {
                Debug.LogError($"[UISceneBuilder] Panel overlap on {res.x}x{res.y}: {nameA} {rectA} vs {nameB} {rectB}");
                return 1;
            }

            return 0;
        }

        private static void AuditRectGroup(string name,List<RectTransform> items,Vector2Int res,float canvasW,float canvasH,ref int overlaps,ref int clips)
        {
            for(int i=0;i<items.Count;i++)
            {
                Rect a=ComputeAbsoluteRect(items[i],canvasW,canvasH);
                if(IsRectClipped(a,canvasW,canvasH)){clips++;Debug.LogError($"[UISceneBuilder] {name} clipped on {res.x}x{res.y}: {items[i].name} {a}");}
                for(int j=i+1;j<items.Count;j++){Rect b=ComputeAbsoluteRect(items[j],canvasW,canvasH);overlaps+=CheckLogicalPairOverlap(res,name+"/"+items[i].name,a,name+"/"+items[j].name,b);}
            }
        }

        private static void AuditCrossGroup(string nameA,List<RectTransform> aItems,string nameB,List<RectTransform> bItems,Vector2Int res,float canvasW,float canvasH,ref int overlaps)
        {
            for(int i=0;i<aItems.Count;i++){Rect a=ComputeAbsoluteRect(aItems[i],canvasW,canvasH);for(int j=0;j<bItems.Count;j++){Rect b=ComputeAbsoluteRect(bItems[j],canvasW,canvasH);overlaps+=CheckLogicalPairOverlap(res,nameA+"/"+aItems[i].name,a,nameB+"/"+bItems[j].name,b);}}
        }

        private static void AuditButtonGroup(string name,List<Button> buttons,Vector2Int res,float canvasW,float canvasH,ref int overlaps,ref int clips)
        {
            for(int i=0;i<buttons.Count;i++)
            {
                RectTransform aTransform=buttons[i].GetComponent<RectTransform>();Rect a=ComputeAbsoluteRect(aTransform,canvasW,canvasH);
                if(IsRectClipped(a,canvasW,canvasH)){clips++;Debug.LogError($"[UISceneBuilder] {name} clipped on {res.x}x{res.y}: {buttons[i].name} {a}");}
                for(int j=i+1;j<buttons.Count;j++){Rect b=ComputeAbsoluteRect(buttons[j].GetComponent<RectTransform>(),canvasW,canvasH);overlaps+=CheckLogicalPairOverlap(res,name+"/"+buttons[i].name,a,name+"/"+buttons[j].name,b);}
            }
        }

        private static Rect ComputeAbsoluteRect(RectTransform rt,float canvasW,float canvasH)
        {
            if(rt.parent is not RectTransform parent || parent.parent==null)return ComputeLogicalPanelRect(rt,canvasW,canvasH);
            Rect parentRect=ComputeAbsoluteRect(parent,canvasW,canvasH);Rect local=ComputeLogicalPanelRect(rt,parentRect.width,parentRect.height);
            return Rect.MinMaxRect(parentRect.xMin+local.xMin,parentRect.yMin+local.yMin,parentRect.xMin+local.xMax,parentRect.yMin+local.yMax);
        }

        private static bool IsRectClipped(Rect rect, float canvasW, float canvasH)
        {
            return rect.xMin < -0.5f ||
                   rect.xMax > canvasW + 0.5f ||
                   rect.yMin < -0.5f ||
                   rect.yMax > canvasH + 0.5f;
        }

        private static void ComputeLogicalCanvasSize(CanvasScaler scaler, int resW, int resH, out float canvasW, out float canvasH)
        {
            float refW = Mathf.Max(1f, scaler.referenceResolution.x);
            float refH = Mathf.Max(1f, scaler.referenceResolution.y);
            float scale = Mathf.Min(resW / refW, resH / refH);
            canvasW = resW / scale;
            canvasH = resH / scale;
        }

        private static Rect ComputeLogicalPanelRect(RectTransform rt, float parentW, float parentH)
        {
            float anchorMinX = rt.anchorMin.x * parentW;
            float anchorMaxX = rt.anchorMax.x * parentW;
            float anchorMinY = rt.anchorMin.y * parentH;
            float anchorMaxY = rt.anchorMax.y * parentH;

            float xMin = anchorMinX + rt.offsetMin.x;
            float xMax = anchorMaxX + rt.offsetMax.x;
            float yMin = anchorMinY + rt.offsetMin.y;
            float yMax = anchorMaxY + rt.offsetMax.y;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static Rect ComputeChildRectInCanvas(RectTransform child, Rect parentCanvasRect)
        {
            Rect localRect = ComputeLogicalPanelRect(child, parentCanvasRect.width, parentCanvasRect.height);
            return Rect.MinMaxRect(
                parentCanvasRect.xMin + localRect.xMin,
                parentCanvasRect.yMin + localRect.yMin,
                parentCanvasRect.xMin + localRect.xMax,
                parentCanvasRect.yMin + localRect.yMax);
        }

        private static Rect GetScreenRect(RectTransform rt)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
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
