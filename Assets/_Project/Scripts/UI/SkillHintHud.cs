using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Four skill labels (hair pluck, steal, talk, mind-read dossier) pinned to the bottom-right corner.
    /// Text only: no background, no frame. Display only, input is still handled by TownInteractionController.
    /// Anchored to the bottom-right of the canvas, so it follows any aspect ratio.
    /// </summary>
    public sealed class SkillHintHud : MonoBehaviour
    {
        private const string RootName = "SkillHintRoot";
        private const float RowHeight = 38f;
        private const float RowWidth = 300f;
        private const float MarginRight = 28f;
        private const float MarginBottom = 24f;
        private const int FontSize = 22;

        private static readonly string[] Labels =
        {
            "[F]  ดึงเส้นผม",
            "[R]  ขโมยของ",
            "[E]  คุย",
            "[Tab]  ดูการอ่านใจ",
        };

        private RectTransform root;

        public static void Attach(GameObject hudObject, Font font)
        {
            if (hudObject == null || hudObject.GetComponentInChildren<SkillHintHud>(true) != null)
            {
                return;
            }

            GameObject go = new GameObject(RootName, typeof(RectTransform));
            go.transform.SetParent(hudObject.transform, false);
            SkillHintHud hud = go.AddComponent<SkillHintHud>();
            hud.Build(font);
        }

        private void Build(Font font)
        {
            root = (RectTransform)transform;
            root.anchorMin = new Vector2(1f, 0f);
            root.anchorMax = new Vector2(1f, 0f);
            root.pivot = new Vector2(1f, 0f);
            root.anchoredPosition = new Vector2(-MarginRight, MarginBottom);
            root.sizeDelta = new Vector2(RowWidth, RowHeight * Labels.Length);

            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            // Top-to-bottom order matches the label list.
            for (int i = 0; i < Labels.Length; i++)
            {
                GameObject row = new GameObject("Skill_" + i, typeof(RectTransform));
                row.transform.SetParent(root, false);
                RectTransform rt = (RectTransform)row.transform;
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.sizeDelta = new Vector2(RowWidth, RowHeight);
                rt.anchoredPosition = new Vector2(0f, RowHeight * (Labels.Length - 1 - i));

                Text text = row.AddComponent<Text>();
                text.font = font;
                text.fontSize = FontSize;
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleRight;
                text.color = new Color(1f, 1f, 1f, 0.95f);
                text.text = Labels[i];
                text.raycastTarget = false;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;

                Outline outline = row.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
            }
        }

        private void OnDisable()
        {
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            bool show = phase == GamePhase.TownExploration || phase == GamePhase.LureLeadingToAlley;
            if (root != null && root.childCount > 0 && root.GetChild(0).gameObject.activeSelf != show)
            {
                for (int i = 0; i < root.childCount; i++)
                {
                    root.GetChild(i).gameObject.SetActive(show);
                }
            }
        }
    }
}
