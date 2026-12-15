using System;
using DG.Tweening;
using UnityEngine;

namespace LastLight.UIKit
{
    /// <summary>
    /// Built-in entry/exit animations shared by dialogs and alerts. The numeric value is what is stored in the
    /// DialogDataHolder / AlertDataHolder databases, so do not renumber existing entries.
    /// </summary>
    public enum UIAnimationType : uint
    {
        Pop = 0,
        SlideUp = 1,
        Fade = 2,
        None = 3
    }

    /// <summary>
    /// Default DOTween based animations. Every method guarantees that <c>onStart</c> and <c>onComplete</c> are
    /// invoked exactly once (even for null/destroyed targets), so a manager waiting on them can never hang.
    /// </summary>
    public static class UIAnimations
    {
        public const float EntryDuration = 0.25f;
        public const float ExitDuration = 0.18f;

        public static UIAnimationType ToType(uint raw)
        {
            return Enum.IsDefined(typeof(UIAnimationType), raw) ? (UIAnimationType)raw : UIAnimationType.Pop;
        }

        public static void Entry(RectTransform rt, CanvasGroup group, uint rawType, Vector2 restPos, Vector3 restScale,
            Action onStart, Action onComplete)
        {
            Play(rt, group, ToType(rawType), true, restPos, restScale, onStart, onComplete);
        }

        public static void Exit(RectTransform rt, CanvasGroup group, uint rawType, Vector2 restPos, Vector3 restScale,
            Action onStart, Action onComplete)
        {
            Play(rt, group, ToType(rawType), false, restPos, restScale, onStart, onComplete);
        }

        /// <summary>Puts the rect back to its resting state (used when a pooled panel is hidden).</summary>
        public static void Reset(RectTransform rt, CanvasGroup group, Vector2 restPos, Vector3 restScale)
        {
            if (rt != null)
            {
                DOTween.Kill(rt);
                rt.anchoredPosition = restPos;
                rt.localScale = restScale;
            }
            if (group != null)
            {
                DOTween.Kill(group);
                group.alpha = 1f;
            }
        }

        private static void Play(RectTransform rt, CanvasGroup group, UIAnimationType type, bool entry,
            Vector2 restPos, Vector3 restScale, Action onStart, Action onComplete)
        {
            if (rt == null || type == UIAnimationType.None)
            {
                Reset(rt, group, restPos, restScale);
                if (onStart != null)
                {
                    onStart();
                }

                if (onComplete != null)
                {
                    onComplete();
                }

                return;
            }

            DOTween.Kill(rt);
            if (group != null)
            {
                DOTween.Kill(group);
            }

            float duration = entry ? EntryDuration : ExitDuration;
            Sequence seq = DOTween.Sequence().SetTarget(rt).SetUpdate(true);

            float fromAlpha = entry ? 0f : 1f, toAlpha = entry ? 1f : 0f;
            Vector3 fromScale = restScale, toScale = restScale;
            Vector2 fromPos = restPos, toPos = restPos;

            switch (type)
            {
                case UIAnimationType.Pop:
                    if (entry)
                    {
                        fromScale = restScale * 0.8f;
                    }
                    else
                    {
                        toScale = restScale * 0.85f;
                    }

                    break;
                case UIAnimationType.SlideUp:
                    float offset = -Mathf.Max(400f, rt.rect.height);
                    if (entry)
                    {
                        fromPos = restPos + new Vector2(0f, offset);
                    }
                    else
                    {
                        toPos = restPos + new Vector2(0f, offset);
                    }

                    break;
            }

            rt.anchoredPosition = fromPos;
            rt.localScale = fromScale;
            if (group != null)
            {
                group.alpha = fromAlpha;
            }

            seq.Join(DOTween.To(() => rt.localScale, scale => rt.localScale = scale, toScale, duration).SetEase(entry ? Ease.OutBack : Ease.InQuad));
            seq.Join(DOTween.To(() => rt.anchoredPosition, position => rt.anchoredPosition = position, toPos, duration).SetEase(Ease.OutCubic));
            if (group != null)
            {
                seq.Join(DOTween.To(() => group.alpha, fadeAlpha => group.alpha = fadeAlpha, toAlpha, duration));
            }

            seq.OnStart(() =>
            {
                if (onStart != null)
                {
                    onStart();
                }
            });
            seq.OnComplete(() =>
            {
                if (onComplete != null)
                {
                    onComplete();
                }
            });
        }
    }
}
