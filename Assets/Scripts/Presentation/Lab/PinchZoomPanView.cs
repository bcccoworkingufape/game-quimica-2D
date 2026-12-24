using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Presentation.Lab
{
    /// <summary>
    /// Visualizador com pan (arrastar) e zoom (pinça no mobile, roda do mouse no Editor/PC).
    /// Fica no viewport; o conteúdo (imagem) é um filho que é escalado e movido.
    /// O conteúdo nunca sai dos limites do viewport e o zoom é limitado entre
    /// "caber inteiro no viewport" (mínimo) e <see cref="maxZoom"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class PinchZoomPanView : MonoBehaviour, IDragHandler, IScrollHandler
    {
        [Header("Referências")]
        [Tooltip("Imagem que será ampliada. Pivot e âncoras devem ser o centro (0.5, 0.5).")]
        [SerializeField] private RectTransform content;
        [Tooltip("Proporção (largura/altura) da imagem. Se 0, é lida do sprite da Image do conteúdo.")]
        [SerializeField] private float contentAspect;

        [Header("Zoom")]
        [Tooltip("Zoom máximo relativo ao tamanho que cabe no viewport (1 = tudo visível).")]
        [SerializeField] private float maxZoom = 3.5f;
        [SerializeField] private float scrollZoomSpeed = 0.15f;

        [Header("Fade do cabeçalho")]
        [Tooltip("Cabeçalho (ícone + título) que some conforme a imagem se aproxima dele.")]
        [SerializeField] private RectTransform fadeRect;
        [SerializeField] private CanvasGroup fadeGroup;
        [Tooltip("Distância (em unidades do Canvas) entre a imagem e o cabeçalho em que o fade começa. O cabeçalho fica totalmente invisível quando a imagem o toca.")]
        [SerializeField] private float fadeDistance = 220f;

        private RectTransform _viewport;
        private Canvas _canvas;
        private Vector2 _baseSize;
        private Vector2 _lastViewportSize;
        private float _zoom = 1f;

        private bool _pinching;
        private float _lastPinchDistance;
        private Vector2 _lastPinchMid;

        private void Awake()
        {
            _viewport = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            if (_canvas != null) _canvas = _canvas.rootCanvas;

            if (contentAspect <= 0f && content != null)
            {
                var img = content.GetComponent<Image>();
                if (img != null && img.sprite != null)
                    contentAspect = img.sprite.rect.width / img.sprite.rect.height;
            }
            if (contentAspect <= 0f) contentAspect = 1f;
        }

        private void OnEnable()
        {
            _pinching = false;
            Canvas.ForceUpdateCanvases();
            RecalculateBaseSize();
            ResetView();
        }

        private void LateUpdate()
        {
            // Mantém o enquadramento correto se o tamanho do viewport mudar (rotação, safe area...).
            if (_viewport.rect.size != _lastViewportSize)
            {
                RecalculateBaseSize();
                ApplyZoom(_zoom, content.anchoredPosition);
            }

            HandlePinch();
        }

        // ───────────── Entrada ─────────────

        public void OnDrag(PointerEventData eventData)
        {
            // Durante a pinça o movimento é tratado em HandlePinch (evita pan duplicado).
            if (_pinching || ActiveTouchCount() >= 2) return;

            var cam = _canvas != null ? _canvas.worldCamera : null;
            if (!ToLocal(eventData.position, cam, out var now) ||
                !ToLocal(eventData.position - eventData.delta, cam, out var before))
                return;

            ApplyZoom(_zoom, content.anchoredPosition + (now - before));
        }

        public void OnScroll(PointerEventData eventData)
        {
            float factor = 1f + Mathf.Sign(eventData.scrollDelta.y) * scrollZoomSpeed;
            if (eventData.scrollDelta.y == 0f) return;
            var cam = _canvas != null ? _canvas.worldCamera : null;
            if (ToLocal(eventData.position, cam, out var focus))
                ZoomAt(focus, factor);
        }

        private void HandlePinch()
        {
            var touchscreen = Touchscreen.current;
            if (touchscreen == null) { _pinching = false; return; }

            int count = 0;
            Vector2 p0 = default, p1 = default;
            foreach (var touch in touchscreen.touches)
            {
                if (!touch.isInProgress) continue;
                if (count == 0) p0 = touch.position.ReadValue();
                else if (count == 1) p1 = touch.position.ReadValue();
                count++;
            }

            if (count < 2) { _pinching = false; return; }

            float distance = Vector2.Distance(p0, p1);
            Vector2 mid = (p0 + p1) * 0.5f;

            if (_pinching && _lastPinchDistance > 1f)
            {
                var cam = _canvas != null ? _canvas.worldCamera : null;
                if (ToLocal(mid, cam, out var midLocal) && ToLocal(_lastPinchMid, cam, out var lastMidLocal))
                {
                    // acompanha o movimento do ponto médio dos dedos e amplia em torno dele
                    float newZoom = Mathf.Clamp(_zoom * (distance / _lastPinchDistance), 1f, maxZoom);
                    Vector2 pos = content.anchoredPosition + (midLocal - lastMidLocal);
                    pos = midLocal - (midLocal - pos) * (newZoom / _zoom);
                    ApplyZoom(newZoom, pos);
                }
            }

            _pinching = true;
            _lastPinchDistance = distance;
            _lastPinchMid = mid;
        }

        private static int ActiveTouchCount()
        {
            var touchscreen = Touchscreen.current;
            if (touchscreen == null) return 0;
            int count = 0;
            foreach (var touch in touchscreen.touches)
                if (touch.isInProgress) count++;
            return count;
        }

        // ───────────── Zoom / limites ─────────────

        public void ResetView()
        {
            if (content == null) return;

            // Ao abrir, mostra a imagem inteira e centralizada (zoom mínimo).
            ApplyZoom(1f, Vector2.zero);
        }

        /// <summary>
        /// Aproxima suavemente uma área da imagem (coordenadas de 0 a 1, origem embaixo à esquerda).
        /// </summary>
        /// <param name="fill">Fração da largura do viewport que a área deve ocupar.</param>
        /// <param name="zoomLimit">Zoom máximo a usar neste enquadramento.</param>
        public void FocusOn(Rect area, float fill, float zoomLimit)
        {
            if (content == null || !isActiveAndEnabled || area.width <= 0f) return;
            float zoom = _viewport.rect.width * fill / Mathf.Max(1f, _baseSize.x * area.width);
            zoom = Mathf.Clamp(zoom, 1f, Mathf.Min(zoomLimit, maxZoom));
            StopAllCoroutines();
            StartCoroutine(AnimateFocus(area.center - new Vector2(0.5f, 0.5f), zoom));
        }

        private IEnumerator AnimateFocus(Vector2 offset, float targetZoom)
        {
            const float duration = 0.45f;
            float startZoom = _zoom;
            Vector2 startPosition = content.anchoredPosition;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                Apply(k);
                yield return null;
            }
            Apply(1f);

            void Apply(float k)
            {
                Vector2 target = -Vector2.Scale(offset, _baseSize) * targetZoom;
                ApplyZoom(Mathf.Lerp(startZoom, targetZoom, k), Vector2.Lerp(startPosition, target, k));
            }
        }

        private void ZoomAt(Vector2 focusLocal, float factor)
        {
            float newZoom = Mathf.Clamp(_zoom * factor, 1f, maxZoom);
            Vector2 pos = content.anchoredPosition;
            pos = focusLocal - (focusLocal - pos) * (newZoom / _zoom);
            ApplyZoom(newZoom, pos);
        }

        private void RecalculateBaseSize()
        {
            Vector2 view = _viewport.rect.size;
            _lastViewportSize = view;
            if (view.x <= 0f || view.y <= 0f || content == null) return;

            // maior tamanho que ainda cabe inteiro no viewport, mantendo a proporção original
            float width = Mathf.Min(view.x, view.y * contentAspect);
            _baseSize = new Vector2(width, width / contentAspect);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            content.sizeDelta = _baseSize;
        }

        private void ApplyZoom(float zoom, Vector2 position)
        {
            if (content == null) return;

            _zoom = Mathf.Clamp(zoom, 1f, maxZoom);
            content.localScale = new Vector3(_zoom, _zoom, 1f);

            // limites: o conteúdo nunca deixa área vazia dentro do viewport;
            // se for menor que o viewport em algum eixo, fica centralizado nele.
            Vector2 view = _viewport.rect.size;
            Vector2 scaled = _baseSize * _zoom;
            float maxX = Mathf.Max(0f, (scaled.x - view.x) * 0.5f);
            float maxY = Mathf.Max(0f, (scaled.y - view.y) * 0.5f);
            position.x = Mathf.Clamp(position.x, -maxX, maxX);
            position.y = Mathf.Clamp(position.y, -maxY, maxY);
            content.anchoredPosition = position;
            UpdateHeaderFade();
        }

        private readonly Vector3[] _corners = new Vector3[4];

        /// <summary>
        /// Calcula a distância entre o topo da imagem e a base do cabeçalho e converte em alpha:
        /// longe = 1 (visível); encostando = 0 (invisível).
        /// </summary>
        private void UpdateHeaderFade()
        {
            if (fadeGroup == null || fadeRect == null) return;

            float contentTop = content.anchoredPosition.y + _baseSize.y * _zoom * 0.5f;
            fadeRect.GetWorldCorners(_corners);
            float headerBottom = _viewport.InverseTransformPoint(_corners[0]).y;

            float gap = headerBottom - contentTop;
            fadeGroup.alpha = Mathf.Clamp01(gap / Mathf.Max(1f, fadeDistance));
        }

        private bool ToLocal(Vector2 screenPoint, Camera cam, out Vector2 local)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, screenPoint, cam, out local);
        }
    }
}
