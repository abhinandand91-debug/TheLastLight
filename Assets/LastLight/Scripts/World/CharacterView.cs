using System.Collections;
using DG.Tweening;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Sprite-built character (replaces the original Spine skeletons). Animated procedurally: walking bob,
    /// working bob, sleepy sway. Origin is at the feet.
    /// </summary>
    public class CharacterView : MonoBehaviour
    {
        public enum Mode { Idle, Walk, Work, Sleep, Cheer }

        private static readonly Color[] Skins =
        {
            new Color(1f, 0.87f, 0.73f), new Color(0.94f, 0.76f, 0.58f), new Color(0.78f, 0.58f, 0.42f), new Color(0.55f, 0.38f, 0.27f)
        };
        private static readonly Color[] Hairs =
        {
            new Color(0.15f, 0.1f, 0.08f), new Color(0.45f, 0.28f, 0.12f), new Color(0.85f, 0.65f, 0.25f), new Color(0.7f, 0.2f, 0.15f), new Color(0.25f, 0.25f, 0.3f)
        };

        private Transform body;
        private SpriteRenderer[] parts;
        private TextMesh bubble;
        private float phase;
        private float baseScale = 1f;
        private int face = 1;

        public Mode CurrentMode { get; set; }

        //--------- Unity Methods ------
        private void Update()
        {
            if (body == null)
            {
                return;
            }

            float phasedTime = Time.time + phase;
            float yPosition = 0f, rot = 0f;
            switch (CurrentMode)
            {
                case Mode.Walk:
                    yPosition = Mathf.Abs(Mathf.Sin(phasedTime * 12f)) * 0.09f;
                    break;
                case Mode.Work:
                    yPosition = Mathf.Abs(Mathf.Sin(phasedTime * 5f)) * 0.05f;
                    rot = Mathf.Sin(phasedTime * 5f) * 3f;
                    break;
                case Mode.Sleep:
                    rot = Mathf.Sin(phasedTime * 1.5f) * 6f;
                    yPosition = -0.03f;
                    break;
                case Mode.Cheer:
                    yPosition = Mathf.Abs(Mathf.Sin(phasedTime * 8f)) * 0.2f;
                    break;
                default:
                    yPosition = Mathf.Sin(phasedTime * 2f) * 0.012f;
                    break;
            }
            body.localPosition = new Vector3(0f, yPosition, 0f);
            body.localRotation = Quaternion.Euler(0f, 0f, rot);
        }

        private void OnDestroy()
        {
            transform.DOKill();
        }

        //--------- Unity Methods ------
        public static CharacterView Create(Transform parent, int look, bool child, string label, int sortingBase)
        {
            GameObject go = new GameObject(label ?? "Character");
            go.transform.SetParent(parent, false);
            CharacterView characterView = go.AddComponent<CharacterView>();
            characterView.Build(look, child, label, sortingBase);
            return characterView;
        }

        private void Build(int look, bool child, string label, int sortingBase)
        {
            baseScale = child ? 0.72f : 0.95f;
            transform.localScale = Vector3.one * baseScale;
            phase = Random.value * 6f;

            body = new GameObject("Body").transform;
            body.SetParent(transform, false);

            Color shirt = Color.HSVToRGB((look % 8) / 8f, 0.55f, 0.85f);
            Color skin = Skins[look % Skins.Length];
            Color hair = Hairs[(look / 2) % Hairs.Length];
            Color pants = new Color(0.25f, 0.28f, 0.42f);

            var list = new System.Collections.Generic.List<SpriteRenderer>();
            list.Add(Art.Box(body, "LegL", new Vector2(-0.11f, 0.17f), new Vector2(0.17f, 0.34f), pants, sortingBase));
            list.Add(Art.Box(body, "LegR", new Vector2(0.11f, 0.17f), new Vector2(0.17f, 0.34f), pants, sortingBase));
            list.Add(Art.Box(body, "Torso", new Vector2(0f, 0.6f), new Vector2(0.5f, 0.5f), shirt, sortingBase + 1, true));
            list.Add(Art.Box(body, "Hair", new Vector2(0f, 1.08f), new Vector2(0.5f, 0.5f), hair, sortingBase + 2, true));
            list.Add(Art.Box(body, "Head", new Vector2(0f, 1.03f), new Vector2(0.44f, 0.44f), skin, sortingBase + 3, true));
            list.Add(Art.Box(body, "EyeL", new Vector2(-0.09f, 1.03f), new Vector2(0.06f, 0.08f), Color.black, sortingBase + 4, true));
            list.Add(Art.Box(body, "EyeR", new Vector2(0.09f, 1.03f), new Vector2(0.06f, 0.08f), Color.black, sortingBase + 4, true));
            parts = list.ToArray();

            bubble = Art.Text(transform, "", new Vector2(0f, 1.55f), 0.45f, Color.white, sortingBase + 6);
            if (!string.IsNullOrEmpty(label) && !child)
            {
                TextMesh name = Art.Text(transform, label, new Vector2(0f, -0.16f), 0.3f, new Color(1, 1, 1, 0.95f), sortingBase + 6);
                name.characterSize *= 1f / baseScale;
            }
        }

        public void SetBubble(string text)
        {
            if (bubble != null)
            {
                bubble.text = text ?? "";
            }
        }

        public void Face(float dx)
        {
            if (Mathf.Abs(dx) < 0.01f)
            {
                return;
            }

            face = dx > 0 ? 1 : -1;
            Vector3 vector = transform.localScale;
            transform.localScale = new Vector3(Mathf.Abs(vector.x) * face, vector.y, vector.z);
            if (bubble != null)
            {
                Vector3 bs = bubble.transform.localScale;
                bubble.transform.localScale = new Vector3(Mathf.Abs(bs.x) * face, bs.y, bs.z);
            }
        }

        public void SetSorting(int sortingBase)
        {
            for (int partIndex = 0; partIndex < parts.Length; partIndex++)
            {
                parts[partIndex].sortingOrder = sortingBase + (partIndex < 2 ? 0 : partIndex - 1);
            }
        }

        /// <summary>Walks to a world position at the given speed (units/second).</summary>
        public IEnumerator WalkTo(Vector3 target, float speed = 1.9f)
        {
            Vector3 start = transform.position;
            float distance = Mathf.Abs(target.x - start.x) + Mathf.Abs(target.y - start.y);
            if (distance < 0.02f)
            {
                yield break;
            }

            Face(target.x - start.x);
            CurrentMode = Mode.Walk;
            Tween tween = transform.DOMove(target, distance / speed).SetEase(Ease.Linear);
            yield return tween.WaitForKill();
            if (this != null)
            {
                CurrentMode = Mode.Idle;
            }
        }
    }
}
