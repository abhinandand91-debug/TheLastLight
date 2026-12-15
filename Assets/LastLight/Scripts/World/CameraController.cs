using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LastLight
{
    /// <summary>Marks a world object as tappable. The highest priority collider under the pointer wins.</summary>
    public class Tappable : MonoBehaviour
    {
        public Action OnTap;
        public int Priority;
    }

    /// <summary>Orthographic camera with drag-to-pan, wheel / pinch zoom and tap detection (mouse and touch).</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        public float MinSize = 3.5f, MaxSize = 8f;

        private Camera cam;
        private Rect bounds = new Rect(-5, -2, 40, 20);
        private Vector3 dragOrigin;
        private Vector2 pressScreen;
        private float pressTime;
        private bool pressing, dragging;
        private Vector3 velocity;

        public bool InputBlocked { get; set; }

        //--------- Unity Methods ------
        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
        }

        private void Update()
        {
            if (InputBlocked)
            {
                pressing = dragging = false;
                return;
            }

            HandleZoom();
            HandlePointer();
        }

        //--------- Unity Methods ------
        public void SetBounds(Rect worldBounds, Vector2 focus)
        {
            bounds = worldBounds;
            Vector3 cameraPosition = transform.position;
            cameraPosition.x = focus.x;
            cameraPosition.y = focus.y;
            transform.position = cameraPosition;
            Clamp();
        }

        private bool PointerOverUI(int fingerId = -1)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
        }

        private void HandleZoom()
        {
            float delta = 0f;
            if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f && !PointerOverUI())
            {
                delta = -Input.mouseScrollDelta.y * 0.5f;
            }

            if (Input.touchCount == 2)
            {
                Touch firstTouch = Input.GetTouch(0), secondTouch = Input.GetTouch(1);
                float prev = ((firstTouch.position - firstTouch.deltaPosition) - (secondTouch.position - secondTouch.deltaPosition)).magnitude;
                float now = (firstTouch.position - secondTouch.position).magnitude;
                if (prev > 1f)
                {
                    delta = (prev - now) * 0.01f;
                }

                dragging = true; // never treat a pinch as a tap
            }

            if (Mathf.Abs(delta) > 0f)
            {
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize + delta, MinSize, MaxSize);
                Clamp();
            }
        }

        private void HandlePointer()
        {
            if (Input.touchCount >= 2)
            {
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                bool touch = Input.touchCount > 0;
                if (PointerOverUI(touch ? Input.GetTouch(0).fingerId : -1))
                {
                    return;
                }

                pressing = true;
                dragging = false;
                pressScreen = Input.mousePosition;
                pressTime = Time.unscaledTime;
                dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition);
                velocity = Vector3.zero;
            }
            else if (pressing && Input.GetMouseButton(0))
            {
                if (!dragging && (((Vector2)Input.mousePosition) - pressScreen).magnitude > 12f)
                {
                    dragging = true;
                }

                if (dragging)
                {
                    Vector3 current = cam.ScreenToWorldPoint(Input.mousePosition);
                    Vector3 diff = dragOrigin - current;
                    transform.position += new Vector3(diff.x, diff.y, 0f);
                    Clamp();
                }
            }
            else if (pressing && Input.GetMouseButtonUp(0))
            {
                pressing = false;
                if (!dragging && Time.unscaledTime - pressTime < 0.6f)
                {
                    Tap(cam.ScreenToWorldPoint(Input.mousePosition));
                }

                dragging = false;
            }
        }

        private void Tap(Vector3 world)
        {
            Collider2D[] hits = Physics2D.OverlapPointAll(world);
            Tappable best = null;
            foreach (Collider2D hit in hits)
            {
                Tappable tappable = hit.GetComponent<Tappable>();
                if (tappable != null && tappable.isActiveAndEnabled && (best == null || tappable.Priority > best.Priority))
                {
                    best = tappable;
                }
            }
            if (best != null && best.OnTap != null)
            {
                GameAudio.Play(GameAudio.Sfx.Click);
                best.OnTap();
            }
        }

        private void Clamp()
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 cameraPosition = transform.position;
            float minX = bounds.xMin + halfW, maxX = bounds.xMax - halfW;
            float minY = bounds.yMin + halfH, maxY = bounds.yMax - halfH;
            cameraPosition.x = minX > maxX ? bounds.center.x : Mathf.Clamp(cameraPosition.x, minX, maxX);
            cameraPosition.y = minY > maxY ? bounds.center.y : Mathf.Clamp(cameraPosition.y, minY, maxY);
            transform.position = cameraPosition;
        }
    }
}
