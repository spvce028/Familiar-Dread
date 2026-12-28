using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FamiliarDread
{
    /// <summary>Zeichnet Hinweise und Notizen als scharfe SDF-Texte über der bestehenden OnGUI-Oberfläche.</summary>
    public class VillaSharpText : MonoBehaviour
    {
        public TMP_FontAsset font;
        public TMP_FontAsset bodyFont;

        public bool IsBodyReady { get { return IsUsable(bodyFont); } }

        static bool IsUsable(TMP_FontAsset asset)
        {
            return asset && asset.material && asset.atlasTexture && asset.characterTable != null && asset.characterTable.Count > 0;
        }

        // Horror Hustle has empty digit glyphs. Use the readable face for any numeric text.
        public static bool ContainsDigits(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (char character in text)
                if (char.IsDigit(character)) return true;
            return false;
        }

        // Bei einem fehlenden oder beschädigten Asset auf lesbare OnGUI-Texte zurückfallen.
        public bool IsReady
        {
            get { return IsUsable(font); }
        }
        Canvas canvas;
        Vector2 guiOrigin;
        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();

        class Slot
        {
            public RectTransform mask;
            public TextMeshProUGUI label;
            public Image image;
            public int frame;
        }

        // Vor BeginArea/ScrollView aufrufen, damit deren Koordinaten korrekt umgerechnet werden.
        public void BeginGUI() { guiOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero); }

        public void Draw(string key, Rect rect, string text, GUIStyle style, Rect? clip = null, bool readable = false)
        {
            TMP_FontAsset selectedFont = readable || ContainsDigits(text) ? bodyFont : font;
            if (Event.current.type != EventType.Repaint || !IsUsable(selectedFont))
                return;
            EnsureCanvas();
            Slot slot;
            if (!slots.TryGetValue(key, out slot))
            {
                var mask = new GameObject(key, typeof(RectTransform), typeof(RectMask2D));
                mask.transform.SetParent(canvas.transform, false);
                var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                label.transform.SetParent(mask.transform, false);
                slot = new Slot { mask = mask.GetComponent<RectTransform>(), label = label.GetComponent<TextMeshProUGUI>() };
                slot.label.font = selectedFont;
                slot.label.raycastTarget = false;
                slot.label.richText = false;
                slot.label.overflowMode = TextOverflowModes.Overflow;
                slots.Add(key, slot);
            }
            Vector2 point = GUIUtility.GUIToScreenPoint(rect.position) - guiOrigin;
            Rect global = new Rect(point, rect.size);
            Rect bounds = clip ?? new Rect(0, 0, Screen.width, Screen.height);
            Place(slot.mask, bounds);
            Place(slot.label.rectTransform, new Rect(global.x - bounds.x, global.y - bounds.y, global.width, global.height));
            if (slot.label.font != selectedFont) slot.label.font = selectedFont;
            slot.label.text = text;
            slot.label.fontSize = style.fontSize;
            slot.label.color = style.normal.textColor;
            slot.label.textWrappingMode = style.wordWrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            slot.label.alignment = style.alignment == TextAnchor.MiddleCenter ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft;
            slot.mask.gameObject.SetActive(true);
            slot.frame = Time.frameCount;
        }

        static void Place(RectTransform transform, Rect rect)
        {
            transform.anchorMin = transform.anchorMax = transform.pivot = new Vector2(0, 1);
            transform.anchoredPosition = new Vector2(Mathf.Round(rect.x), -Mathf.Round(rect.y));
            transform.sizeDelta = new Vector2(Mathf.Ceil(rect.width), Mathf.Ceil(rect.height));
        }

        void LateUpdate()
        {
            foreach (var slot in slots.Values)
                if (slot.frame < Time.frameCount - 1)
                    slot.mask.gameObject.SetActive(false);
        }

        public void HideAll()
        {
            foreach (var slot in slots.Values)
                slot.mask.gameObject.SetActive(false);
        }

        void OnDisable() { HideAll(); }
    

        public void DrawPanel(string key, Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint || !font)
                return;
            EnsureCanvas();
            Slot slot;
            if (!slots.TryGetValue(key, out slot))
            {
                var go = new GameObject(key, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(canvas.transform, false);
                slot = new Slot { mask = go.GetComponent<RectTransform>(), image = go.GetComponent<Image>() };
                slot.image.raycastTarget = false;
                slots.Add(key, slot);
            }
            Place(slot.mask, rect);
            slot.image.color = color;
            slot.mask.gameObject.SetActive(true);
            slot.frame = Time.frameCount;
        }

        void EnsureCanvas()
        {
            if (canvas)
                return;
            var go = new GameObject("Scharfe_Spieltexte", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            canvas.pixelPerfect = true;
        }
}
}
