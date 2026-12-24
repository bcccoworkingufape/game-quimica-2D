using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.Tutorial
{
    public enum BubblePlacement
    {
        Auto,
        Top,
        Bottom,
        Center
    }

    /// <summary>
    /// Camada visual do tutorial guiado: escurece e bloqueia a tela inteira, deixa um
    /// "buraco" (spotlight) em volta do(s) alvo(s) e mostra o balão de fala do Molz.
    /// Não conhece as regras do tutorial: só exibe o que o <see cref="TutorialController"/> pedir.
    /// </summary>
    public sealed class TutorialOverlayView : MonoBehaviour
    {
        [Header("Escurecimento (4 faixas ao redor do buraco)")]
        [SerializeField] private RectTransform dimTop;
        [SerializeField] private RectTransform dimBottom;
        [SerializeField] private RectTransform dimLeft;
        [SerializeField] private RectTransform dimRight;
        [Tooltip("Cobre o buraco quando o passo é só de leitura (impede tocar no alvo).")]
        [SerializeField] private Image holeBlocker;
        [SerializeField] private RectTransform highlight;

        [Header("Balão")]
        [SerializeField] private RectTransform bubble;
        [SerializeField] private TMP_Text bubbleText;
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private Button skipButton;

        [Header("Ajustes")]
        [SerializeField] private float holePadding = 24f;
        [SerializeField] private float bubbleGap = 48f;
        [SerializeField] private float screenMargin = 40f;
        [SerializeField] private float bubbleMaxWidth = 900f;
        [SerializeField] private float topInset = 170f;
        [SerializeField] private float bottomInset = 130f;

        public event Action ActionClicked;
        public event Action SkipClicked;
        /// <summary>Uma das opções mostradas em <see cref="ShowChoices"/> foi tocada (índice).</summary>
        public event Action<int> ChoiceClicked;

        private static readonly Color ChoiceWrong = new Color(0.90f, 0.22f, 0.16f);
        private static readonly Color ChoiceRight = new Color(0.30f, 0.80f, 0.30f);

        private readonly List<Image> _choiceFrames = new List<Image>();
        private RectTransform[] _choices;
        private float _padding;

        private RectTransform _root;
        private RectTransform[] _targets;
        private bool _showDim;
        private bool _blockHole;
        private BubblePlacement _placement;
        private bool _showBubble;

        private void Awake()
        {
            _root = (RectTransform)transform;
            if (actionButton != null) actionButton.onClick.AddListener(() => ActionClicked?.Invoke());
            if (skipButton != null) skipButton.onClick.AddListener(() => SkipClicked?.Invoke());
        }

        /// <summary>Mostra um passo: texto + destaque (opcional) + botão de ação (opcional).</summary>
        public void Present(
            string text,
            RectTransform[] targets,
            bool blockHole,
            string actionText,
            BubblePlacement placement,
            bool showDim = true,
            float padding = -1f)
        {
            gameObject.SetActive(true);
            _targets = targets;
            _padding = padding >= 0f ? padding : holePadding;
            _blockHole = blockHole;
            _placement = placement;
            _showDim = showDim;
            _showBubble = true;

            if (bubbleText != null) bubbleText.text = text;
            bool hasAction = !string.IsNullOrEmpty(actionText);
            if (actionButton != null) actionButton.gameObject.SetActive(hasAction);
            if (actionLabel != null && hasAction) actionLabel.text = actionText;
            if (skipButton != null) skipButton.gameObject.SetActive(true);
            if (bubble != null) bubble.gameObject.SetActive(true);

            Layout();
            if (bubble != null) LayoutRebuilder.ForceRebuildLayoutImmediate(bubble);
            Layout();
        }

        /// <summary>
        /// Mantém só o alvo em foco (sem balão), para o jogador observar com calma.
        /// O alvo continua bloqueado para toques.
        /// </summary>
        public void FocusOnly(RectTransform[] targets)
        {
            gameObject.SetActive(true);
            _targets = targets;
            _padding = holePadding;
            _showDim = true;
            _blockHole = true;
            _showBubble = false;
            if (bubble != null) bubble.gameObject.SetActive(false);
            Layout();
        }

        /// <summary>Transforma os retângulos em opções tocáveis, cada uma com sua moldura.</summary>
        public void ShowChoices(RectTransform[] choices)
        {
            _choices = choices;
            for (int i = 0; choices != null && i < choices.Length; i++)
            {
                if (i >= _choiceFrames.Count) _choiceFrames.Add(CreateChoiceFrame(i));
                _choiceFrames[i].color = Color.white;
            }
            Layout();
        }

        public void MarkChoice(int index, bool correct)
        {
            for (int i = 0; i < _choiceFrames.Count; i++)
                _choiceFrames[i].color = i != index ? Color.white : correct ? ChoiceRight : ChoiceWrong;
        }

        private Image CreateChoiceFrame(int index)
        {
            var frame = Instantiate(highlight, highlight.parent);
            frame.name = $"Choice_{index}";
            // acima do bloqueio e do destaque, abaixo do balão
            if (bubble != null) frame.SetSiblingIndex(bubble.GetSiblingIndex());

            var image = frame.GetComponent<Image>();
            image.raycastTarget = true;
            var button = frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            button.onClick.AddListener(() => ChoiceClicked?.Invoke(index));
            return image;
        }

        /// <summary>Entre passos: tela toda escurecida e bloqueada, sem balão.</summary>
        public void BlockEverything()
        {
            gameObject.SetActive(true);
            _targets = null;
            _choices = null;
            _showDim = true;
            _blockHole = true;
            _showBubble = false;
            if (bubble != null) bubble.gameObject.SetActive(false);
            Layout();
        }

        public void HideAll()
        {
            _targets = null;
            _choices = null;
            _showBubble = false;
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            Layout();
        }

        // ───────────── Layout ─────────────

        private void Layout()
        {
            if (_root == null) _root = (RectTransform)transform;
            Rect view = _root.rect;

            bool hasHole = TryGetBounds(_targets, out Rect hole);
            if (hasHole)
            {
                hole.xMin = Mathf.Max(view.xMin, hole.xMin - _padding);
                hole.yMin = Mathf.Max(view.yMin, hole.yMin - _padding);
                hole.xMax = Mathf.Min(view.xMax, hole.xMax + _padding);
                hole.yMax = Mathf.Min(view.yMax, hole.yMax + _padding);
            }

            LayoutDim(view, hasHole, hole);
            LayoutChoices();

            if (_showBubble && bubble != null) LayoutBubble(view, hasHole, hole);
        }

        private readonly RectTransform[] _single = new RectTransform[1];

        private void LayoutChoices()
        {
            for (int i = 0; i < _choiceFrames.Count; i++)
            {
                Rect rect = default;
                bool visible = false;
                if (_choices != null && i < _choices.Length)
                {
                    _single[0] = _choices[i];
                    visible = TryGetBounds(_single, out rect);
                }
                _choiceFrames[i].gameObject.SetActive(visible);
                if (!visible) continue;
                rect.xMin -= 10f; rect.yMin -= 10f; rect.xMax += 10f; rect.yMax += 10f;
                PlaceRect(_choiceFrames[i].rectTransform, rect);
            }
        }

        private bool TryGetBounds(RectTransform[] targets, out Rect hole)
        {
            hole = default;
            if (targets == null || targets.Length == 0) return false;

            bool any = false;
            var corners = new Vector3[4];
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;

            foreach (var target in targets)
            {
                if (target == null || !target.gameObject.activeInHierarchy) continue;
                target.GetWorldCorners(corners);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = _root.InverseTransformPoint(corners[i]);
                    xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
                    yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
                }
                any = true;
            }

            if (!any) return false;
            hole = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

        private void LayoutDim(Rect view, bool hasHole, Rect hole)
        {
            if (!_showDim)
            {
                SetRect(dimTop, view, false);
                SetRect(dimBottom, view, false);
                SetRect(dimLeft, view, false);
                SetRect(dimRight, view, false);
                if (holeBlocker != null) holeBlocker.gameObject.SetActive(false);
                if (highlight != null) highlight.gameObject.SetActive(false);
                return;
            }

            if (!hasHole)
            {
                SetRect(dimTop, view, true);
                SetRect(dimBottom, view, false);
                SetRect(dimLeft, view, false);
                SetRect(dimRight, view, false);
                if (holeBlocker != null) holeBlocker.gameObject.SetActive(false);
                if (highlight != null) highlight.gameObject.SetActive(false);
                return;
            }

            SetRect(dimTop, Rect.MinMaxRect(view.xMin, hole.yMax, view.xMax, view.yMax), true);
            SetRect(dimBottom, Rect.MinMaxRect(view.xMin, view.yMin, view.xMax, hole.yMin), true);
            SetRect(dimLeft, Rect.MinMaxRect(view.xMin, hole.yMin, hole.xMin, hole.yMax), true);
            SetRect(dimRight, Rect.MinMaxRect(hole.xMax, hole.yMin, view.xMax, hole.yMax), true);

            if (holeBlocker != null)
            {
                holeBlocker.gameObject.SetActive(_blockHole);
                if (_blockHole) PlaceRect(holeBlocker.rectTransform, hole);
            }

            if (highlight != null)
            {
                highlight.gameObject.SetActive(true);
                float pulse = 1f + 0.015f * Mathf.Sin(Time.unscaledTime * 6f);
                var h = hole;
                Vector2 c = h.center; Vector2 s = h.size * pulse;
                PlaceRect(highlight, new Rect(c - s * 0.5f, s));
            }
        }

        private void LayoutBubble(Rect view, bool hasHole, Rect hole)
        {
            float width = Mathf.Min(bubbleMaxWidth, view.width - screenMargin * 2f);
            bubble.sizeDelta = new Vector2(width, bubble.sizeDelta.y);
            float height = bubble.rect.height;

            float y = ChooseBubbleY(view, hasHole, hole, height);

            bubble.anchorMin = bubble.anchorMax = bubble.pivot = new Vector2(0.5f, 0.5f);
            bubble.anchoredPosition = new Vector2(view.center.x, y);
        }

        /// <summary>
        /// Escolhe a altura do balão. A posição pedida é só uma preferência: a regra é nunca
        /// cobrir o que está em destaque enquanto houver espaço livre na tela.
        /// </summary>
        private float ChooseBubbleY(Rect view, bool hasHole, Rect hole, float height)
        {
            float half = height * 0.5f;
            if (!hasHole && (_placement == BubblePlacement.Auto || _placement == BubblePlacement.Center))
                return view.center.y;

            float top = view.yMax - topInset - half;
            float bottom = view.yMin + bottomInset + half;
            if (!hasHole) return _placement == BubblePlacement.Top ? top : bottom;

            float above = hole.yMax + bubbleGap + half;
            float below = hole.yMin - bubbleGap - half;
            bool targetIsLow = hole.center.y < view.center.y;

            float topEdge = view.yMax - screenMargin - half;
            float bottomEdge = view.yMin + screenMargin + half;
            if (_placement == BubblePlacement.Top || _placement == BubblePlacement.Bottom)
            {
                // borda pedida (com folga, depois rente) e, se não couber, a borda oposta
                bool wantsTop = _placement == BubblePlacement.Top;
                if (Fits(wantsTop ? top : bottom)) return wantsTop ? top : bottom;
                if (Fits(wantsTop ? topEdge : bottomEdge)) return wantsTop ? topEdge : bottomEdge;
                if (Fits(wantsTop ? bottom : top)) return wantsTop ? bottom : top;
            }

            float first = targetIsLow ? above : below;
            float second = targetIsLow ? below : above;
            if (Fits(first)) return first;
            if (Fits(second)) return second;

            // Não cabe com folga: encosta na borda do lado que tem mais espaço.
            bool moreRoomAbove = view.yMax - hole.yMax > hole.yMin - view.yMin;
            return moreRoomAbove ? topEdge : bottomEdge;

            bool Fits(float y) =>
                y + half <= view.yMax - screenMargin && y - half >= view.yMin + screenMargin &&
                (y - half >= hole.yMax + 16f || y + half <= hole.yMin - 16f);
        }

        private static void SetRect(RectTransform rt, Rect r, bool visible)
        {
            if (rt == null) return;
            rt.gameObject.SetActive(visible);
            if (visible) PlaceRect(rt, r);
        }

        private static void PlaceRect(RectTransform rt, Rect r)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = r.min;
            rt.sizeDelta = r.size;
        }
    }
}
