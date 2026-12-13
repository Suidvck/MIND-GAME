using MindGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace MindGame.UI
{
    /// <summary>Dialogue overlay for live 3D cinematic shots; never substitutes still artwork for the scene.</summary>
    public sealed class IntroCutsceneView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text stamp, narration, progress;
        [SerializeField] private Button continueButton, skipButton;
        private int lastInputFrame = -1;
        private GameObject videoLayer;
        private RawImage videoImage;
        private Text videoHint;
        private VideoPlayer videoPlayer;
        private RenderTexture videoTexture;
        private string activeVideoPath = string.Empty;

        public GameObject Root => root;

        public void ConfigureReferences(GameObject panel, Text location, Text line, Text pips, Button next, Button skip)
        {
            root = panel;
            stamp = location;
            narration = line;
            progress = pips;
            continueButton = next;
            skipButton = skip;
        }

        private void Awake()
        {
            if (continueButton != null) continueButton.onClick.AddListener(Next);
            if (skipButton != null) skipButton.onClick.AddListener(Skip);
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += OnPhase;
            GameEvents.OnCutsceneUpdated += OnSnapshot;
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= OnPhase;
            GameEvents.OnCutsceneUpdated -= OnSnapshot;
        }

        private void Start()
        {
            ApplyCinematicStyle();
            if (ServiceRegistry.TryGet(out ITownSessionController session)) OnPhase(session.CurrentPhase);
            else if (root != null) root.SetActive(false);
        }

        private void Update()
        {
            if (root == null || !root.activeSelf) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) { Skip(); return; }
                if (keyboard.spaceKey.wasPressedThisFrame) { Next(); return; }
            }

        }

        private void ApplyCinematicStyle()
        {
            if (root == null) return;
            Transform card = root.transform.Find("CutsceneNarrationCard");
            if (card != null)
            {
                RectTransform cardRect = card.GetComponent<RectTransform>();
                if (cardRect != null) cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x, Mathf.Max(cardRect.sizeDelta.y, 250f));
                UiCinematicSkin.ApplyPanel(card.GetComponent<Image>(), true);
            }
            UiCinematicSkin.ApplyButtons(root.transform, continueButton);
            ConfigureText(narration, 18, 26);
            ConfigureText(stamp, 14, 20);
            ConfigureText(progress, 14, 18);
        }

        private static void ConfigureText(Text text, int minSize, int maxSize)
        {
            if (text == null) return;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minSize;
            text.resizeTextMaxSize = maxSize;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.color = Color.white;
            text.raycastTarget = false;
            text.transform.SetAsLastSibling();
        }

        private void OnPhase(GamePhase phase)
        {
            if (root != null) root.SetActive(phase == GamePhase.IntroCutscene);
            if (phase != GamePhase.IntroCutscene) StopVideo();
        }

        private void OnDestroy()
        {
            StopVideo();
            if (videoTexture != null) { videoTexture.Release(); Destroy(videoTexture); videoTexture = null; }
        }

        private void OnSnapshot(CutsceneOverlaySnapshot snapshot)
        {
            bool wantsVideo = snapshot.isPlaying && !string.IsNullOrEmpty(snapshot.videoStreamingPath);
            if (wantsVideo) EnsureVideo(snapshot.videoStreamingPath); else StopVideo();
            SetCardsVisible(!wantsVideo);
            if (wantsVideo) return;
            if (stamp != null) stamp.text = snapshot.locationStamp ?? string.Empty;
            if (narration != null) narration.text = snapshot.narrationText ?? string.Empty;
            if (progress != null) progress.text = BuildProgress(snapshot.beatIndex, snapshot.totalBeats);
        }

        private static string BuildProgress(int beatIndex, int totalBeats)
        {
            if (totalBeats <= 0) return string.Empty;
            int currentBeat = Mathf.Clamp(beatIndex + 1, 1, totalBeats);
            return $"ฉาก {currentBeat:00} / {totalBeats:00}";
        }

        private void SetCardsVisible(bool visible)
        {
            if (root == null) return;
            Transform card = root.transform.Find("CutsceneNarrationCard");
            if (card != null && card.gameObject.activeSelf != visible) card.gameObject.SetActive(visible);
        }

        private void BuildVideoLayer()
        {
            if (videoLayer != null || root == null) return;
            videoLayer = new GameObject("CutsceneVideoLayer", typeof(RectTransform));
            RectTransform layerRect = videoLayer.GetComponent<RectTransform>();
            layerRect.SetParent(root.transform, false);
            layerRect.anchorMin = Vector2.zero;
            layerRect.anchorMax = Vector2.one;
            layerRect.offsetMin = Vector2.zero;
            layerRect.offsetMax = Vector2.zero;
            Image black = videoLayer.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;

            GameObject imageGo = new GameObject("VideoImage", typeof(RectTransform));
            RectTransform imageRect = imageGo.GetComponent<RectTransform>();
            imageRect.SetParent(layerRect, false);
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
            videoImage = imageGo.AddComponent<RawImage>();
            videoImage.raycastTarget = false;
            AspectRatioFitter fitter = imageGo.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;

            GameObject hintGo = new GameObject("SkipHint", typeof(RectTransform));
            RectTransform hintRect = hintGo.GetComponent<RectTransform>();
            hintRect.SetParent(layerRect, false);
            hintRect.anchorMin = new Vector2(1f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(1f, 0f);
            hintRect.anchoredPosition = new Vector2(-24f, 18f);
            hintRect.sizeDelta = new Vector2(360f, 32f);
            videoHint = hintGo.AddComponent<Text>();
            Text fontSource = skipButton != null ? skipButton.GetComponentInChildren<Text>(true) : null;
            if (fontSource != null) videoHint.font = fontSource.font;
            videoHint.text = "[Esc] ข้าม";
            videoHint.fontSize = 18;
            videoHint.alignment = TextAnchor.LowerRight;
            videoHint.color = new Color(1f, 1f, 1f, 0.55f);
            videoHint.raycastTarget = false;

            videoPlayer = videoLayer.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.source = VideoSource.Url;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            videoPlayer.skipOnDrop = true;
            videoPlayer.loopPointReached += OnVideoFinished;
            videoPlayer.errorReceived += OnVideoError;
        }

        private void EnsureVideo(string streamingPath)
        {
            BuildVideoLayer();
            if (videoPlayer == null) return;
            videoLayer.transform.SetAsLastSibling();
            videoLayer.SetActive(true);
            if (activeVideoPath == streamingPath) return;
            activeVideoPath = streamingPath;
            if (videoTexture == null)
            {
                videoTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
                videoTexture.Create();
            }
            videoImage.texture = videoTexture;
            videoPlayer.targetTexture = videoTexture;
            videoPlayer.url = System.IO.Path.Combine(Application.streamingAssetsPath, streamingPath);
            videoPlayer.Play();
        }

        private void StopVideo()
        {
            if (string.IsNullOrEmpty(activeVideoPath) && (videoLayer == null || !videoLayer.activeSelf)) return;
            activeVideoPath = string.Empty;
            if (videoPlayer != null) videoPlayer.Stop();
            if (videoLayer != null) videoLayer.SetActive(false);
            SetCardsVisible(true);
        }

        private void OnVideoFinished(VideoPlayer source) { Skip(); }

        private void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogError("[IntroCutsceneView] Cutscene video failed: " + message, this);
            Skip();
        }
        private void Next()
        {
            if (Time.frameCount == lastInputFrame) return;
            lastInputFrame = Time.frameCount;
            if (ServiceRegistry.TryGet(out ICampaignFlowController campaign)) campaign.AdvanceCutsceneBeat();
        }

        private void Skip()
        {
            if (Time.frameCount == lastInputFrame) return;
            lastInputFrame = Time.frameCount;
            if (ServiceRegistry.TryGet(out ICampaignFlowController campaign)) campaign.SkipCutscene();
        }
    }
}
