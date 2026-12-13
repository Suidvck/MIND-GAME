using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>Shared clean, dossier-style treatment for campaign and cinematic screens.</summary>
    internal static class UiCinematicSkin
    {
        public const string KeyArtResourcePath = "Art/Menu/TitleKeyArt";
        private const string BorderResourcePath = "Art/UI/button_rectangle_border";
        private const string FlatResourcePath = "Art/UI/button_rectangle_flat";
        private const string LineResourcePath = "Art/UI/button_rectangle_line";
        private const float SpritePixelsPerUnit = 100f;

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>(3);

        public static Texture2D LoadKeyArt()
        {
            // Title key art was removed by request; menu and chapter cards render without a picture.
            return null;
        }

        public static void ApplyPanel(Image panel, bool accent = false)
        {
            ApplyFrame(panel, accent ? LineResourcePath : BorderResourcePath,
                accent ? new Color(0.24f, 0.18f, 0.09f, 0.96f) : new Color(0.13f, 0.16f, 0.20f, 0.98f));
        }

        public static void ApplyPanel(GameObject panel, bool accent = false)
        {
            if (panel != null) ApplyPanel(panel.GetComponent<Image>(), accent);
        }

        public static void ApplyButtons(Transform root, Button primary = null)
        {
            if (root == null)
            {
                return;
            }

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button button = buttons[i];
                Image image = button.targetGraphic as Image;
                if (image == null)
                {
                    continue;
                }

                bool isPrimary = button == primary;
                ApplyFrame(image, isPrimary ? FlatResourcePath : BorderResourcePath,
                    isPrimary ? new Color(0.16f, 0.39f, 0.45f, 0.98f) : new Color(0.10f, 0.15f, 0.20f, 0.96f));
            }
        }

        public static void ApplyFrame(Image image, string resourcePath, Color tint)
        {
            if (image == null)
            {
                return;
            }

            Sprite sprite = LoadSlicedSprite(resourcePath);
            if (sprite == null)
            {
                return;
            }

            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.color = tint;
        }

        private static Sprite LoadSlicedSprite(string resourcePath)
        {
            if (SpriteCache.TryGetValue(resourcePath, out Sprite cached))
            {
                return cached;
            }

            Texture2D texture = Resources.Load<Texture2D>(resourcePath);
            if (texture == null)
            {
                return null;
            }

            Vector4 border = new Vector4(10f, 10f, 10f, 10f);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), SpritePixelsPerUnit, 0u, SpriteMeshType.FullRect, border);
            SpriteCache.Add(resourcePath, sprite);
            return sprite;
        }
    }
}
