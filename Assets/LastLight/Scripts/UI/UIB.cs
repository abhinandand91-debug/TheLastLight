using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>Tiny code-driven uGUI builder used by every screen (no prefabs required).</summary>
    public static class UIB
    {
        public static readonly Color Panel = new Color(0.98f, 0.95f, 0.88f, 1f);
        public static readonly Color PanelDark = new Color(0.20f, 0.24f, 0.33f, 1f);
        public static readonly Color Ink = new Color(0.16f, 0.18f, 0.24f, 1f);
        public static readonly Color Green = new Color(0.30f, 0.72f, 0.42f, 1f);
        public static readonly Color Red = new Color(0.86f, 0.34f, 0.32f, 1f);
        public static readonly Color Blue = new Color(0.30f, 0.56f, 0.86f, 1f);
        public static readonly Color Gold = new Color(0.98f, 0.76f, 0.22f, 1f);
        public static readonly Color Grey = new Color(0.62f, 0.62f, 0.66f, 1f);
        public static readonly Color Card = new Color(1f, 1f, 1f, 0.75f);

        public static RectTransform NewRect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Anchors by normalised corners plus pixel offsets.</summary>
        public static void Anchor(RectTransform rt, float minX, float minY, float maxX, float maxY, float offL = 0, float offB = 0, float offR = 0, float offT = 0)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(offL, offB);
            rt.offsetMax = new Vector2(-offR, -offT);
        }

        public static void Fixed(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static Image Box(Transform parent, Color color, string name = "Box")
        {
            RectTransform rt = NewRect(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = Art.Rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string content, int size = 22, Color? color = null, TextAnchor anchor = TextAnchor.MiddleCenter,
            FontStyle style = FontStyle.Normal)
        {
            RectTransform rt = NewRect(parent, "Label");
            Text label = rt.gameObject.AddComponent<Text>();
            label.font = Art.Font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color ?? Ink;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = content;
            return label;
        }

        public static Button Button(Transform parent, string label, Color color, UnityAction onClick, int fontSize = 22)
        {
            Image img = Box(parent, color, "Button");
            Button button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            ColorBlock cb = button.colors;
            cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.7f);
            button.colors = cb;
            Text buttonLabel = Label(img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(buttonLabel.rectTransform, 4, 2, 4, 2);
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            return button;
        }

        public static void SetButtonLabel(Button button, string text)
        {
            Text label = button.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = text;
            }
        }

        public static LayoutElement Size(GameObject go, float width = -1, float height = -1, float flexW = -1, float flexH = -1)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null)
            {
                le = go.AddComponent<LayoutElement>();
            }

            if (width >= 0)
            {
                le.preferredWidth = width;
            }

            if (height >= 0)
            {
                le.preferredHeight = height;
            }

            if (flexW >= 0)
            {
                le.flexibleWidth = flexW;
            }

            if (flexH >= 0)
            {
                le.flexibleHeight = flexH;
            }

            return le;
        }

        public static VerticalLayoutGroup VGroup(GameObject go, float spacing = 8, int padding = 0, bool expandWidth = true, bool expandHeight = false)
        {
            VerticalLayoutGroup verticalLayoutGroup = go.AddComponent<VerticalLayoutGroup>();
            verticalLayoutGroup.spacing = spacing;
            verticalLayoutGroup.padding = new RectOffset(padding, padding, padding, padding);
            verticalLayoutGroup.childControlWidth = true;
            verticalLayoutGroup.childControlHeight = true;
            verticalLayoutGroup.childForceExpandWidth = expandWidth;
            verticalLayoutGroup.childForceExpandHeight = expandHeight;
            return verticalLayoutGroup;
        }

        public static HorizontalLayoutGroup HGroup(GameObject go, float spacing = 8, int padding = 0, bool expandWidth = false, bool expandHeight = true)
        {
            HorizontalLayoutGroup horizontalLayoutGroup = go.AddComponent<HorizontalLayoutGroup>();
            horizontalLayoutGroup.spacing = spacing;
            horizontalLayoutGroup.padding = new RectOffset(padding, padding, padding, padding);
            horizontalLayoutGroup.childControlWidth = true;
            horizontalLayoutGroup.childControlHeight = true;
            horizontalLayoutGroup.childForceExpandWidth = expandWidth;
            horizontalLayoutGroup.childForceExpandHeight = expandHeight;
            horizontalLayoutGroup.childAlignment = TextAnchor.MiddleLeft;
            return horizontalLayoutGroup;
        }

        /// <summary>Vertical scroll view; returns the content rect (a vertical layout group with a size fitter).</summary>
        public static RectTransform ScrollView(Transform parent, out ScrollRect scroll)
        {
            RectTransform root = NewRect(parent, "Scroll");
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.06f);
            root.gameObject.AddComponent<RectMask2D>();
            scroll = root.gameObject.AddComponent<ScrollRect>();

            RectTransform content = NewRect(root, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup verticalLayoutGroup = VGroup(content.gameObject, 8, 10);
            verticalLayoutGroup.childAlignment = TextAnchor.UpperCenter;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = content;
            scroll.viewport = root;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            return content;
        }

        public static void Clear(Transform parent)
        {
            for (int index = parent.childCount - 1; index >= 0; index--)
            {
                Transform child = parent.GetChild(index);
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        public static Image ProgressBar(Transform parent, Color fill, out Image fillImage)
        {
            Image back = Box(parent, new Color(0, 0, 0, 0.25f), "Bar");
            fillImage = Box(back.transform, fill, "Fill");
            fillImage.type = Image.Type.Filled;
            fillImage.sprite = Art.Square;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillAmount = 0;
            Stretch(fillImage.rectTransform, 2, 2, 2, 2);
            return back;
        }

        public static string Duration(long seconds)
        {
            if (seconds < 0)
            {
                seconds = 0;
            }

            if (seconds >= 3600)
            {
                return (seconds / 3600) + "h " + ((seconds % 3600) / 60) + "m";
            }

            if (seconds >= 60)
            {
                return (seconds / 60) + "m " + (seconds % 60) + "s";
            }

            return seconds + "s";
        }
    }
}
