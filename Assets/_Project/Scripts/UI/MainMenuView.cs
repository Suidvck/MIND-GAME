using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>Campaign start screen with sourced city key art and clean dossier framing.</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text title;
        [SerializeField] private Text subtitle;
        [SerializeField] private Button resume, start, chapters, quit;
        [SerializeField] private RawImage titleArt;
        public GameObject Root => root;
        public void ConfigureReferences(GameObject panel, Text heading, Text strapline, Button resumeButton, Button startButton, Button chapterButton, Button quitButton, RawImage art = null)
        { root=panel; title=heading; subtitle=strapline; resume=resumeButton; start=startButton; chapters=chapterButton; quit=quitButton; titleArt=art; }
        private void Awake() { if (resume != null) resume.onClick.AddListener(Resume); if (start != null) start.onClick.AddListener(StartOperation); if (chapters != null) chapters.onClick.AddListener(OpenChapters); if (quit != null) quit.onClick.AddListener(Quit); }
        private void OnEnable() { GameEvents.OnPhaseChanged += OnPhase; }
        private void OnDisable() { GameEvents.OnPhaseChanged -= OnPhase; }
        private void Start()
        {
            ApplyCampaignStyle();
            if (ServiceRegistry.TryGet(out ITownSessionController s)) OnPhase(s.CurrentPhase);
            else if (root != null) root.SetActive(false);
        }

        private void ApplyCampaignStyle()
        {
            if (titleArt != null)
            {
                RectTransform artRect = titleArt.rectTransform;
                artRect.anchorMin = new Vector2(0.46f, 0f);
                artRect.anchorMax = Vector2.one;
                artRect.offsetMin = Vector2.zero;
                artRect.offsetMax = Vector2.zero;
                Texture2D texture = UiCinematicSkin.LoadKeyArt();
                titleArt.texture = texture;
                titleArt.enabled = texture != null;
                titleArt.color = new Color(0.68f, 0.75f, 0.84f, 1f);
                if (texture != null)
                {
                    AspectRatioFitter fitter = titleArt.GetComponent<AspectRatioFitter>();
                    if (fitter == null) fitter = titleArt.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fitter.aspectRatio = (float)texture.width / texture.height;
                }
            }

            if (root != null)
            {
                Transform panel = root.transform.Find("MainMenuObsidianPanel");
                if (panel != null)
                {
                    RectTransform panelRect = panel.GetComponent<RectTransform>();
                    if (panelRect != null)
                    {
                        panelRect.anchorMin = Vector2.zero;
                        panelRect.anchorMax = new Vector2(0.46f, 1f);
                        panelRect.offsetMin = Vector2.zero;
                        panelRect.offsetMax = Vector2.zero;
                    }
                    UiCinematicSkin.ApplyPanel(panel.GetComponent<Image>());
                }
                UiCinematicSkin.ApplyButtons(root.transform, start);
            }

            if (title != null) title.color = new Color(0.92f, 0.95f, 0.98f, 1f);
            if (subtitle != null) subtitle.color = new Color(0.82f, 0.69f, 0.43f, 1f);
        }
        private void OnPhase(GamePhase phase) { if (root != null) root.SetActive(phase == GamePhase.MainMenu); if (phase == GamePhase.MainMenu && resume != null && ServiceRegistry.TryGet(out ICampaignFlowController c)) resume.gameObject.SetActive(c.HasActiveOperation); }
        private static void Resume() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.ResumeActiveOperation(); }
        private static void StartOperation() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.StartChapter("ch1_foundry_whisper"); }
        private static void OpenChapters() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.OpenChapterSelect(); }
        private static void Quit() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.QuitApplication(); }
    }
}
