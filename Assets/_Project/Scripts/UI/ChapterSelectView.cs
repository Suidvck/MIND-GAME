using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>Three-card chapter dossier, driven by campaign phase and chapter definitions.</summary>
    public sealed class ChapterSelectView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text[] cardTexts;
        [SerializeField] private Button[] cardButtons;
        [SerializeField] private RawImage[] cardBanners;
        [SerializeField] private Button launch, back;
        private readonly List<ChapterDefinitionData> chapters = new List<ChapterDefinitionData>(3);
        private int selected;
        private readonly string[] loadedBannerPaths = new string[3];
        public GameObject Root => root;
        public void ConfigureReferences(GameObject panel, Text[] texts, Button[] buttons, Button launchButton, Button backButton, RawImage[] banners = null)
        { root=panel; cardTexts=texts; cardButtons=buttons; launch=launchButton; back=backButton; cardBanners=banners; }
        private void Awake() { if (launch != null) launch.onClick.AddListener(Launch); if (back != null) back.onClick.AddListener(Back); if(cardButtons!=null) for(int i=0;i<cardButtons.Length;i++){int index=i; cardButtons[i].onClick.AddListener(()=>Select(index));} }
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
            if (root == null) return;
            if (cardButtons != null)
            {
                for (int i = 0; i < cardButtons.Length; i++)
                {
                    Button button = cardButtons[i];
                    if (button != null) UiCinematicSkin.ApplyPanel(button.targetGraphic as Image);
                }
            }

            UiCinematicSkin.ApplyButtons(root.transform, launch);
        }
        private void OnPhase(GamePhase p) { bool visible=p==GamePhase.ChapterSelect; if(root!=null)root.SetActive(visible); if(visible) Refresh(); }
        private void Refresh()
        {
            chapters.Clear();
            if (!ServiceRegistry.TryGet(out ICampaignFlowController campaign)) return;

            IReadOnlyList<ChapterDefinitionData> data = campaign.Chapters;
            for (int i = 0; i < data.Count && i < 3; i++)
            {
                ChapterDefinitionData chapter = data[i];
                chapters.Add(chapter);

                if (cardTexts != null && i < cardTexts.Length && cardTexts[i] != null)
                {
                    Text cardText = cardTexts[i];
                    cardText.resizeTextForBestFit = true;
                    cardText.resizeTextMinSize = 14;
                    cardText.resizeTextMaxSize = 19;
                    string lockedLabel = chapter.isLocked && !string.IsNullOrEmpty(chapter.lockedReason)
                        ? "\n<color=#D85A58>" + chapter.lockedReason + "</color>"
                        : string.Empty;
                    cardText.text = chapter.title + "\n" + chapter.locationHeader + "\n" + chapter.difficultyLabel
                        + "\n" + chapter.briefingSummary + lockedLabel;
                }

                if (cardBanners != null && i < cardBanners.Length && cardBanners[i] != null)
                {
                    string path = chapter.bannerArtResourcePath;
                    if (loadedBannerPaths[i] != path)
                    {
                        loadedBannerPaths[i] = path;
                        Texture2D banner = string.IsNullOrEmpty(path) ? null : Resources.Load<Texture2D>(path);
                        if (banner == null) banner = UiCinematicSkin.LoadKeyArt();
                        cardBanners[i].texture = banner;
                        cardBanners[i].enabled = banner != null;
                        cardBanners[i].uvRect = new Rect(0f, i / 3f, 1f, 1f / 3f);
                        cardBanners[i].color = i == 0 ? new Color(0.72f, 0.78f, 0.86f, 1f)
                            : i == 1 ? new Color(0.82f, 0.76f, 0.62f, 1f)
                            : new Color(0.67f, 0.77f, 0.72f, 1f);
                    }
                }
            }

            Select(Mathf.Clamp(selected, 0, chapters.Count - 1));
        }
        private void Select(int index) { if(index<0||index>=chapters.Count)return; selected=index; if(cardButtons!=null)for(int i=0;i<cardButtons.Length;i++)if(cardButtons[i]!=null){cardButtons[i].interactable=i<chapters.Count;Graphic graphic=cardButtons[i].targetGraphic;if(graphic!=null)graphic.color=i==selected?new Color(.17f,.14f,.08f,.99f):new Color(.025f,.035f,.05f,.97f);} if(launch!=null)launch.interactable=!chapters[index].isLocked; }
        private void Launch() { if(selected<chapters.Count&&!chapters[selected].isLocked&&ServiceRegistry.TryGet(out ICampaignFlowController c))c.StartChapter(chapters[selected].chapterId); }
        private static void Back() { if(ServiceRegistry.TryGet(out ICampaignFlowController c))c.OpenMainMenu(); }
    }
}
