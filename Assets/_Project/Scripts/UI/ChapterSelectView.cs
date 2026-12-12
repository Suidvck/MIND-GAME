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
        private void Start() { if (ServiceRegistry.TryGet(out ITownSessionController s)) OnPhase(s.CurrentPhase); else if(root!=null) root.SetActive(false); }
        private void OnPhase(GamePhase p) { bool visible=p==GamePhase.ChapterSelect; if(root!=null)root.SetActive(visible); if(visible) Refresh(); }
        private void Refresh() { chapters.Clear(); if(!ServiceRegistry.TryGet(out ICampaignFlowController c))return; IReadOnlyList<ChapterDefinitionData> data=c.Chapters; for(int i=0;i<data.Count && i<3;i++){chapters.Add(data[i]); if(cardTexts!=null && i<cardTexts.Length){ChapterDefinitionData d=data[i];cardTexts[i].text=d.title+"\n"+d.locationHeader+"\n"+d.difficultyLabel+"\n"+d.briefingSummary+(d.isLocked?"\n<color=#D85A58>จัดเป็นความลับ</color>":string.Empty);}if(cardBanners!=null&&i<cardBanners.Length&&cardBanners[i]!=null){string path=data[i].bannerArtResourcePath;if(loadedBannerPaths[i]!=path){loadedBannerPaths[i]=path;cardBanners[i].texture=string.IsNullOrEmpty(path)?null:Resources.Load<Texture2D>(path);cardBanners[i].enabled=cardBanners[i].texture!=null;}}} Select(Mathf.Clamp(selected,0,chapters.Count-1)); }
        private void Select(int index) { if(index<0||index>=chapters.Count)return; selected=index; if(cardButtons!=null)for(int i=0;i<cardButtons.Length;i++)if(cardButtons[i]!=null){cardButtons[i].interactable=i<chapters.Count;Graphic graphic=cardButtons[i].targetGraphic;if(graphic!=null)graphic.color=i==selected?new Color(.17f,.14f,.08f,.99f):new Color(.025f,.035f,.05f,.97f);} if(launch!=null)launch.interactable=!chapters[index].isLocked; }
        private void Launch() { if(selected<chapters.Count&&!chapters[selected].isLocked&&ServiceRegistry.TryGet(out ICampaignFlowController c))c.StartChapter(chapters[selected].chapterId); }
        private static void Back() { if(ServiceRegistry.TryGet(out ICampaignFlowController c))c.OpenMainMenu(); }
    }
}
