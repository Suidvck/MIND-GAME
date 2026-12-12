using MindGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>Phase-driven cinematic overlay. Resource art loads only when its path changes.</summary>
    public sealed class IntroCutsceneView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text stamp, narration, progress;
        [SerializeField] private RawImage art;
        [SerializeField] private Button continueButton, skipButton;
        private string loadedPath;
        public GameObject Root => root;
        public void ConfigureReferences(GameObject panel, Text location, Text line, Text pips, RawImage image, Button next, Button skip)
        { root=panel; stamp=location; narration=line; progress=pips; art=image; continueButton=next; skipButton=skip; }
        private void Awake(){if(continueButton!=null)continueButton.onClick.AddListener(Next);if(skipButton!=null)skipButton.onClick.AddListener(Skip);}
        private void OnEnable(){GameEvents.OnPhaseChanged+=OnPhase;GameEvents.OnCutsceneUpdated+=OnSnapshot;}
        private void OnDisable(){GameEvents.OnPhaseChanged-=OnPhase;GameEvents.OnCutsceneUpdated-=OnSnapshot;}
        private void Start(){if(ServiceRegistry.TryGet(out ITownSessionController s))OnPhase(s.CurrentPhase);else if(root!=null)root.SetActive(false);}
        private void Update(){if(root==null||!root.activeSelf)return;Keyboard k=Keyboard.current;if(k!=null){if(k.escapeKey.wasPressedThisFrame){Skip();return;}if(k.spaceKey.wasPressedThisFrame){Next();return;}}Mouse m=Mouse.current;if(m!=null&&m.leftButton.wasPressedThisFrame)Next();}
        private void OnPhase(GamePhase p){if(root!=null)root.SetActive(p==GamePhase.IntroCutscene);}
        private void OnSnapshot(CutsceneOverlaySnapshot s){if(stamp!=null)stamp.text=s.locationStamp;if(narration!=null)narration.text=s.narrationText;if(progress!=null)progress.text=BuildPips(s.beatIndex,s.totalBeats);if(art!=null&&loadedPath!=s.artResourcePath){loadedPath=s.artResourcePath;Texture2D texture=string.IsNullOrEmpty(loadedPath)?null:Resources.Load<Texture2D>(loadedPath);art.texture=texture;art.enabled=texture!=null;}}
        private static string BuildPips(int beat,int total){return string.Concat(beat>0?"◆ ":"◇ ",total>1?(beat>1?"◆ ":"◇ "):"· ",total>2?(beat>2?"◆ ":"◇ "):"· ",total>3?(beat>3?"◆":"◇"):"·");}
        private static void Next(){if(ServiceRegistry.TryGet(out ICampaignFlowController c))c.AdvanceCutsceneBeat();}
        private static void Skip(){if(ServiceRegistry.TryGet(out ICampaignFlowController c))c.SkipCutscene();}
    }
}
