using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>Short floating message at the bottom of the screen.</summary>
    public class Toast : MonoBehaviour
    {
        private static Toast instance;
        private CanvasGroup group;
        private Text label;
        private Sequence sequence;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            instance = null;
        }

        public static void Create(Transform canvas)
        {
            RectTransform rt = UIB.NewRect(canvas, "Toast");
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Art.Rounded;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.1f, 0.12f, 0.18f, 0.92f);
            bg.raycastTarget = false;
            UIB.Fixed(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(760, 70));

            Toast toast = rt.gameObject.AddComponent<Toast>();
            toast.group = rt.gameObject.AddComponent<CanvasGroup>();
            toast.group.alpha = 0f;
            toast.group.blocksRaycasts = false;
            toast.label = UIB.Label(rt, "", 24, Color.white);
            UIB.Stretch(toast.label.rectTransform, 16, 4, 16, 4);
            instance = toast;
        }

        public static void Show(string message)
        {
            if (instance == null)
            {
                Debug.Log("[Toast] " + message);
                return;
            }
            instance.Display(message);
        }

        private void Display(string message)
        {
            label.text = message;
            sequence.Kill();
            group.alpha = 1f;
            sequence = DOTween.Sequence().SetUpdate(true);
            sequence.AppendInterval(1.8f);
            sequence.Append(DOTween.To(() => group.alpha, fadeAlpha => group.alpha = fadeAlpha, 0f, 0.35f));
        }
    }
}
