using System;
using System.Collections.Generic;
using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Runtime world-space billboard manager displaying what each mind-read NPC craves above their head.
    /// Hidden before mind-read and hidden during menu/cutscene/combat/end phases.
    /// Zero GC per frame in LateUpdate. Does not modify MindGame.unity.
    /// </summary>
    public sealed class NpcMindReadBillboard : MonoBehaviour
    {
        private const string ManagerName = "NpcMindReadBillboardManager";
        private const string LabelCoffee = "ต้องการ: กาแฟ";
        private const string LabelCigarette = "ต้องการ: บุหรี่";
        private const string LabelNewspaper = "ต้องการ: หนังสือพิมพ์";

        private const float HeightOffsetMeters = 2.35f;
        private const float WorldCanvasScale = 0.0055f;
        private const float CanvasWidth = 340f;
        private const float CanvasHeight = 56f;
        private const int FontSize = 30;

        private static readonly Color TextColor = new Color(1f, 0.94f, 0.72f, 0.98f);
        private static readonly Color OutlineColor = new Color(0f, 0f, 0f, 0.95f);
        private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.90f);

        private struct Entry
        {
            public ITownNpcController npc;
            public string npcId;
            public GameObject canvasGo;
            public Transform canvasTransform;
            public Text labelText;
            public bool isVisible;
        }

        private readonly List<Entry> entries = new List<Entry>(16);
        private readonly HashSet<string> mindReadNpcIds = new HashSet<string>(StringComparer.Ordinal);
        private Font uiFont;
        private Camera cachedCamera;
        private Transform cachedCameraTransform;
        private GamePhase currentPhase = GamePhase.MainMenu;
        private bool phaseAllowed;
        private bool npcsBound;

        public static void Attach(GameObject hudObject, Font font)
        {
            if (hudObject == null || hudObject.GetComponentInChildren<NpcMindReadBillboard>(true) != null)
            {
                return;
            }

            GameObject go = new GameObject(ManagerName);
            go.transform.SetParent(hudObject.transform, false);
            NpcMindReadBillboard manager = go.AddComponent<NpcMindReadBillboard>();
            manager.Initialize(font);
        }

        private void Initialize(Font font)
        {
            uiFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            TryBindNpcs();
            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
            }
            else
            {
                phaseAllowed = false;
                RefreshAllVisibility();
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnMindReadLogAdded += HandleMindReadLogAdded;
            GameEvents.OnTownNpcUpdated += HandleTownNpcUpdated;
            GameEvents.OnChapterStarted += HandleChapterStarted;
            GameEvents.OnGameEnded += HandleGameEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnMindReadLogAdded -= HandleMindReadLogAdded;
            GameEvents.OnTownNpcUpdated -= HandleTownNpcUpdated;
            GameEvents.OnChapterStarted -= HandleChapterStarted;
            GameEvents.OnGameEnded -= HandleGameEnded;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].canvasGo != null)
                {
                    Destroy(entries[i].canvasGo);
                }
            }

            entries.Clear();
        }

        private void HandleChapterStarted(ChapterDefinitionData chapter)
        {
            mindReadNpcIds.Clear();
            npcsBound = false;
            TryBindNpcs();
            RefreshAllVisibility();
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            phaseAllowed = false;
            RefreshAllVisibility();
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            currentPhase = phase;
            phaseAllowed = IsBillboardPhaseAllowed(phase);
            if (!npcsBound && phaseAllowed)
            {
                TryBindNpcs();
            }

            RefreshAllVisibility();
        }

        private void HandleMindReadLogAdded(MindReadLogEntry entry)
        {
            if (string.IsNullOrEmpty(entry.npcId))
            {
                return;
            }

            mindReadNpcIds.Add(entry.npcId);
            if (!npcsBound)
            {
                TryBindNpcs();
            }

            RefreshAllVisibility();
        }

        private void HandleTownNpcUpdated(TownNpcSummarySnapshot snapshot)
        {
            if (!string.IsNullOrEmpty(snapshot.npcId) &&
                (snapshot.hairPlucked || snapshot.pocketEvidenceStolen || snapshot.weaponIntelStolen))
            {
                mindReadNpcIds.Add(snapshot.npcId);
            }

            RefreshAllVisibility();
        }

        private void LateUpdate()
        {
            if (!phaseAllowed || entries.Count == 0)
            {
                return;
            }

            Camera cam = cachedCamera;
            if (cam == null || !cam.isActiveAndEnabled)
            {
                cam = Camera.main;
                cachedCamera = cam;
                cachedCameraTransform = cam != null ? cam.transform : null;
            }

            if (cachedCameraTransform == null)
            {
                return;
            }

            Quaternion camRot = cachedCameraTransform.rotation;
            int count = entries.Count;
            for (int i = 0; i < count; i++)
            {
                Entry e = entries[i];
                if (!e.isVisible || e.canvasTransform == null)
                {
                    continue;
                }

                e.canvasTransform.rotation = camRot;
            }
        }

        private void TryBindNpcs()
        {
            if (!ServiceRegistry.TryGet(out ITownSessionController session) || session.TownNpcs == null)
            {
                return;
            }

            IReadOnlyList<ITownNpcController> npcs = session.TownNpcs;
            if (npcs.Count == 0)
            {
                return;
            }

            for (int i = 0; i < npcs.Count; i++)
            {
                ITownNpcController npc = npcs[i];
                if (npc == null || npc.ActorTransform == null || npc.Profile == null)
                {
                    continue;
                }

                string id = npc.Profile.npcId ?? string.Empty;
                if (ContainsNpc(npc, id))
                {
                    continue;
                }

                string label = GetCravingLabel(npc.Profile.cravingItem);
                if (string.IsNullOrEmpty(label))
                {
                    continue;
                }

                Entry entry = CreateBillboardForNpc(npc, id, label);
                entries.Add(entry);
            }

            npcsBound = entries.Count > 0;
            RefreshAllVisibility();
        }

        private bool ContainsNpc(ITownNpcController npc, string npcId)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (ReferenceEquals(entries[i].npc, npc) ||
                    (!string.IsNullOrEmpty(npcId) && string.Equals(entries[i].npcId, npcId, StringComparison.Ordinal)))
                {
                    return true;
                }
            }

            return false;
        }

        private Entry CreateBillboardForNpc(ITownNpcController npc, string npcId, string label)
        {
            GameObject canvasGo = new GameObject("MindReadBillboard_" + npcId, typeof(RectTransform), typeof(Canvas));
            Transform actorTransform = npc.ActorTransform;
            canvasGo.transform.SetParent(actorTransform, false);
            canvasGo.transform.localPosition = new Vector3(0f, HeightOffsetMeters, 0f);
            canvasGo.transform.localRotation = Quaternion.identity;
            canvasGo.transform.localScale = new Vector3(WorldCanvasScale, WorldCanvasScale, WorldCanvasScale);

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;

            RectTransform canvasRect = (RectTransform)canvasGo.transform;
            canvasRect.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);

            GameObject textGo = new GameObject("CravingLabel", typeof(RectTransform));
            textGo.transform.SetParent(canvasGo.transform, false);
            RectTransform textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textGo.AddComponent<Text>();
            text.font = uiFont;
            text.fontSize = FontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = TextColor;
            text.text = label;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            Outline outline = textGo.AddComponent<Outline>();
            outline.effectColor = OutlineColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            Shadow shadow = textGo.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = new Vector2(2f, -2f);

            canvasGo.SetActive(false);

            return new Entry
            {
                npc = npc,
                npcId = npcId,
                canvasGo = canvasGo,
                canvasTransform = canvasGo.transform,
                labelText = text,
                isVisible = false
            };
        }

        private void RefreshAllVisibility()
        {
            int count = entries.Count;
            for (int i = 0; i < count; i++)
            {
                Entry e = entries[i];
                if (e.canvasGo == null)
                {
                    continue;
                }

                bool show = false;
                if (phaseAllowed && e.npc != null && !e.npc.IsEliminated)
                {
                    Transform tr = e.npc.ActorTransform;
                    if (tr != null && tr.gameObject.activeInHierarchy)
                    {
                        bool mindRead = (!string.IsNullOrEmpty(e.npcId) && mindReadNpcIds.Contains(e.npcId)) ||
                                        e.npc.HairPlucked ||
                                        e.npc.PocketEvidenceStolen ||
                                        e.npc.WeaponIntelStolen;
                        show = mindRead;
                    }
                }

                if (e.isVisible != show)
                {
                    e.isVisible = show;
                    e.canvasGo.SetActive(show);
                    entries[i] = e;
                }
            }
        }

        private static bool IsBillboardPhaseAllowed(GamePhase phase)
        {
            return phase == GamePhase.TownExploration ||
                   phase == GamePhase.LureLeadingToAlley ||
                   phase == GamePhase.PlantingFakeIntel ||
                   phase == GamePhase.DialogueOverlay ||
                   phase == GamePhase.TheftQuickTimeEvent;
        }

        private static string GetCravingLabel(ShelfItemType item)
        {
            switch (item)
            {
                case ShelfItemType.Coffee:
                    return LabelCoffee;
                case ShelfItemType.Cigarette:
                    return LabelCigarette;
                case ShelfItemType.Newspaper:
                    return LabelNewspaper;
                default:
                    return string.Empty;
            }
        }
    }
}
