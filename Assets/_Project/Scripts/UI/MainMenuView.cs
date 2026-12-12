using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>Campaign title screen layered over the live town camera. Updates only on phase events.</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text title;
        [SerializeField] private Text subtitle;
        [SerializeField] private Button resume, start, chapters, quit;
        [SerializeField] private RawImage titleArt;
        private const string TitleArtPath = "Art/Menu/TitleKeyArt";
        public GameObject Root => root;
        public void ConfigureReferences(GameObject panel, Text heading, Text strapline, Button resumeButton, Button startButton, Button chapterButton, Button quitButton, RawImage art = null)
        { root=panel; title=heading; subtitle=strapline; resume=resumeButton; start=startButton; chapters=chapterButton; quit=quitButton; titleArt=art; }
        private void Awake() { if (resume != null) resume.onClick.AddListener(Resume); if (start != null) start.onClick.AddListener(StartOperation); if (chapters != null) chapters.onClick.AddListener(OpenChapters); if (quit != null) quit.onClick.AddListener(Quit); }
        private void OnEnable() { GameEvents.OnPhaseChanged += OnPhase; }
        private void OnDisable() { GameEvents.OnPhaseChanged -= OnPhase; }
        private void Start() { if(titleArt!=null){Texture2D texture=Resources.Load<Texture2D>(TitleArtPath);titleArt.texture=texture;titleArt.enabled=texture!=null;} if (ServiceRegistry.TryGet(out ITownSessionController s)) OnPhase(s.CurrentPhase); else if (root != null) root.SetActive(false); }
        private void OnPhase(GamePhase phase) { if (root != null) root.SetActive(phase == GamePhase.MainMenu); if (phase == GamePhase.MainMenu && resume != null && ServiceRegistry.TryGet(out ICampaignFlowController c)) resume.gameObject.SetActive(c.HasActiveOperation); }
        private static void Resume() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.ResumeActiveOperation(); }
        private static void StartOperation() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.StartChapter("ch1_foundry_whisper"); }
        private static void OpenChapters() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.OpenChapterSelect(); }
        private static void Quit() { if (ServiceRegistry.TryGet(out ICampaignFlowController c)) c.QuitApplication(); }
    }
}
