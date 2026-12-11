using System;
using System.Collections.Generic;
using System.Text;
using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Right-side scrollable Mind-Read & Investigation Log panel displaying stolen Tier 1/2/3 intel
    /// and system feedback (craving matches, caught alerts, locked warnings, wrong bait alerts).
    /// Driven purely by GameEvents with pooled row objects (zero Update/LateUpdate).
    /// </summary>
    public sealed class MindReadLogPanel : MonoBehaviour
    {
        private static readonly Color SubjectHeaderColor = new Color(0.15f, 0.21f, 0.28f, 0.94f);
        private static readonly Color StealTier12Color = new Color(0.10f, 0.30f, 0.36f, 0.96f);
        private static readonly Color StealTier3Color = new Color(0.36f, 0.28f, 0.08f, 0.98f);
        private static readonly Color CravingMatchColor = new Color(0.12f, 0.34f, 0.18f, 0.96f);
        private static readonly Color AlertRedColor = new Color(0.42f, 0.12f, 0.12f, 0.96f);
        private static readonly Color WarningAmberColor = new Color(0.38f, 0.26f, 0.08f, 0.96f);
        private static readonly Color InfoNeutralColor = new Color(0.18f, 0.20f, 0.24f, 0.92f);

        [Header("Log Panel Hierarchy")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform contentRect;
        [SerializeField] private GameObject emptyHintObject;

        [Header("Pre-Built Entry Row Pool")]
        [SerializeField] private GameObject[] entryRowObjects;
        [SerializeField] private Image[] entryRowBackgrounds;
        [SerializeField] private Text[] entryRowTexts;

        private readonly List<string> recordedEntries = new List<string>(24);
        private readonly StringBuilder fullLogBuilder = new StringBuilder(1024);

        private int activeSlotCursor;
        private string trackedNpcId = string.Empty;
        private int lastTrust;
        private int lastSuspicion;
        private bool suppressNextSuspicionDeltaLog;

        public GameObject PanelRoot => panelRoot;
        public int EntryCount => recordedEntries.Count;
        public IReadOnlyList<string> Entries => recordedEntries;

        /// <summary>
        /// Wires panel hierarchy and pooled row references from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            GameObject root,
            ScrollRect scroll,
            RectTransform content,
            GameObject emptyHint,
            GameObject[] rowObjects,
            Image[] rowBackgrounds,
            Text[] rowTexts)
        {
            panelRoot = root;
            scrollRect = scroll;
            contentRect = content;
            emptyHintObject = emptyHint;
            entryRowObjects = rowObjects;
            entryRowBackgrounds = rowBackgrounds;
            entryRowTexts = rowTexts;
        }

        /// <summary>
        /// Concatenates all currently recorded log lines into a single string for verification.
        /// </summary>
        public string GetFullLogText()
        {
            fullLogBuilder.Length = 0;
            for (int i = 0; i < recordedEntries.Count; i++)
            {
                if (i > 0)
                {
                    fullLogBuilder.Append('\n');
                }

                fullLogBuilder.Append(recordedEntries[i]);
            }

            return fullLogBuilder.ToString();
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnNpcSpawned += HandleNpcSpawned;
            GameEvents.OnMindReadLogAdded += HandleMindReadLogAdded;
            GameEvents.OnStealAttemptResolved += HandleStealAttemptResolved;
            GameEvents.OnLureResolved += HandleLureResolved;
            GameEvents.OnNpcStatsChanged += HandleNpcStatsChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnNpcSpawned -= HandleNpcSpawned;
            GameEvents.OnMindReadLogAdded -= HandleMindReadLogAdded;
            GameEvents.OnStealAttemptResolved -= HandleStealAttemptResolved;
            GameEvents.OnLureResolved -= HandleLureResolved;
            GameEvents.OnNpcStatsChanged -= HandleNpcStatsChanged;
        }

        private void Start()
        {
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
                if (recordedEntries.Count == 0 && session.ActiveNpc != null && session.ActiveNpc.Profile != null)
                {
                    HandleNpcSpawned(session.ActiveNpc.BuildSnapshot(0, 2));
                }
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(phase != GamePhase.Boot);
            }
        }

        private void HandleNpcSpawned(NpcRuntimeSnapshot snapshot)
        {
            if (snapshot.queueIndex <= 0)
            {
                ClearLog();
            }

            trackedNpcId = snapshot.npcId ?? string.Empty;
            lastTrust = snapshot.trust;
            lastSuspicion = snapshot.suspicion;
            suppressNextSuspicionDeltaLog = false;

            int index = Mathf.Max(1, snapshot.queueIndex + 1);
            int total = Mathf.Max(index, snapshot.queueTotal);
            string header = $"[SUBJECT {index}/{total}] {snapshot.displayName} — {snapshot.coverStory}";
            AppendEntry(header, SubjectHeaderColor);
        }

        private void HandleMindReadLogAdded(MindReadLogEntry entry)
        {
            string formatted = $"[TIER {(int)entry.tier} | {entry.statusTag}] {entry.itemName}\n\"{entry.mindReadText}\"";
            Color bg = entry.tier == MindReadTier.Tier3Core ? StealTier3Color : StealTier12Color;
            AppendEntry(formatted, bg);
        }

        private void HandleStealAttemptResolved(MindReadTier tier, StealAttemptOutcome outcome, string message)
        {
            switch (outcome)
            {
                case StealAttemptOutcome.FailedCaughtLooking:
                    suppressNextSuspicionDeltaLog = true;
                    AppendEntry($"[CAUGHT] {message}", AlertRedColor);
                    break;

                case StealAttemptOutcome.LockedNeedTrustOrDistraction:
                    AppendEntry($"[LOCKED] {message}", WarningAmberColor);
                    break;

                case StealAttemptOutcome.AlreadyStolen:
                case StealAttemptOutcome.InvalidState:
                    AppendEntry($"[INFO] {message}", InfoNeutralColor);
                    break;
            }
        }

        private void HandleLureResolved(bool success, string message)
        {
            if (success)
            {
                AppendEntry($"[LURE SUCCESS] {message}", CravingMatchColor);
            }
            else
            {
                suppressNextSuspicionDeltaLog = true;
                AppendEntry($"[WRONG BAIT] {message} (+Suspicion)", AlertRedColor);
            }
        }

        private void HandleNpcStatsChanged(NpcRuntimeSnapshot snapshot)
        {
            if (!string.Equals(snapshot.npcId ?? string.Empty, trackedNpcId, StringComparison.Ordinal))
            {
                return;
            }

            if (snapshot.trust > lastTrust)
            {
                int trustDelta = snapshot.trust - lastTrust;
                int suspDelta = snapshot.suspicion - lastSuspicion;
                AppendEntry(
                    $"[CRAVING MATCH] {snapshot.displayName} satisfied! Trust +{trustDelta}, Suspicion {suspDelta} (Distracted)",
                    CravingMatchColor);
            }
            else if (snapshot.suspicion > lastSuspicion)
            {
                if (suppressNextSuspicionDeltaLog)
                {
                    suppressNextSuspicionDeltaLog = false;
                }
                else
                {
                    int suspDelta = snapshot.suspicion - lastSuspicion;
                    AppendEntry(
                        $"[WRONG ITEM] Rejected by {snapshot.displayName}! +{suspDelta} Suspicion",
                        WarningAmberColor);
                }
            }

            lastTrust = snapshot.trust;
            lastSuspicion = snapshot.suspicion;
        }

        private void ClearLog()
        {
            recordedEntries.Clear();
            activeSlotCursor = 0;

            if (entryRowObjects != null)
            {
                for (int i = 0; i < entryRowObjects.Length; i++)
                {
                    GameObject row = entryRowObjects[i];
                    if (row != null)
                    {
                        row.SetActive(false);
                        row.transform.SetSiblingIndex(i);
                    }
                }
            }

            if (emptyHintObject != null)
            {
                emptyHintObject.SetActive(true);
            }

            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void AppendEntry(string text, Color backgroundColor)
        {
            recordedEntries.Add(text);

            if (emptyHintObject != null)
            {
                emptyHintObject.SetActive(false);
            }

            if (entryRowObjects != null && entryRowObjects.Length > 0)
            {
                int poolLen = entryRowObjects.Length;
                int slot = activeSlotCursor % poolLen;
                activeSlotCursor++;

                GameObject rowGo = entryRowObjects[slot];
                if (rowGo != null)
                {
                    rowGo.SetActive(true);
                    rowGo.transform.SetAsLastSibling();
                }

                if (entryRowBackgrounds != null && slot < entryRowBackgrounds.Length && entryRowBackgrounds[slot] != null)
                {
                    entryRowBackgrounds[slot].color = backgroundColor;
                }

                if (entryRowTexts != null && slot < entryRowTexts.Length && entryRowTexts[slot] != null)
                {
                    entryRowTexts[slot].text = text;
                }
            }

            if (contentRect != null && gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
            }

            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 0f;
            }
        }
    }
}
