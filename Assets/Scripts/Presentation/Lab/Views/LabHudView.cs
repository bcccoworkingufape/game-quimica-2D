using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Data;
using Domain;
using Presentation.Common;

namespace Presentation.Lab
{
    /// <summary>
    /// Sub-view POCO para a HUD do laboratorio. Recebe referencias \u00e0s
    /// fields serializados de LabUIController e cuida das operações de render.
    /// Não e MonoBehaviour: nada e wired no scene/prefab.
    /// </summary>
    public class LabHudView
    {
        private readonly TextMeshProUGUI _difficultyText;
        private readonly TextMeshProUGUI _livesText;
        private readonly TextMeshProUGUI _modeText;
        private readonly TextMeshProUGUI _percentageText;

        private readonly GameObject[] _heartIcons;
        private readonly Sprite _fullHeart;
        private readonly Sprite _emptyHeart;

        private readonly Button _treeButton;
        private readonly Graphic[] _treeGraphicsToTint;
        private readonly Color _treeEnabled;
        private readonly Color _treeDisabled;
        private readonly GameObject _treePanel;

        public LabHudView(
            TextMeshProUGUI difficultyText,
            TextMeshProUGUI livesText,
            TextMeshProUGUI modeText,
            TextMeshProUGUI percentageText,
            GameObject[] heartIcons,
            Button treeButton,
            Graphic[] treeGraphicsToTint,
            Color treeEnabled,
            Color treeDisabled,
            GameObject treePanel,
            Sprite emptyHeart)
        {
            _difficultyText = difficultyText;
            _livesText = livesText;
            _modeText = modeText;
            _percentageText = percentageText;
            _heartIcons = heartIcons;
            _treeButton = treeButton;
            _treeGraphicsToTint = treeGraphicsToTint;
            _treeEnabled = treeEnabled;
            _treeDisabled = treeDisabled;
            _treePanel = treePanel;
            _emptyHeart = emptyHeart;
            _fullHeart = HeartImage(0) != null ? HeartImage(0).sprite : null;
        }

        public void RenderDifficulty(DifficultyLevelData data, string modeLabel)
        {
            if (data == null) return;

            if (_difficultyText != null)
                _difficultyText.text = data.difficultyName;
            if (_modeText != null)
                _modeText.text = modeLabel;
        }

        public void RenderLives(int lives, GameMode mode)
        {
            var rules = GameModeRulesFactory.For(mode);

            if (_livesText != null)
                _livesText.text = rules.LivesOverrideText ?? $"Vidas: {lives}";

            int slots = mode == GameMode.Experimentos ? 4 : 3;
            if (_heartIcons != null && _heartIcons.Length > 0 && _heartIcons[0] != null)
            {
                var parent = _heartIcons[0].transform.parent as RectTransform;
                const float iconWidth = 99f;
                const float iconHeight = 91f;
                const float spacing = 6f;
                // Amplia a fileira no modo médio sem encolher os corações.
                float width = slots * iconWidth + (slots - 1) * spacing;
                if (parent != null)
                {
                    parent.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                    parent.anchoredPosition = new Vector2(width * .5f, parent.anchoredPosition.y);
                }
                for (int i = 0; i < _heartIcons.Length; i++)
                {
                    if (_heartIcons[i] == null) continue;
                    var rect = _heartIcons[i].transform as RectTransform;
                    if (rect == null) continue;
                    rect.anchoredPosition = new Vector2(iconWidth * .5f + i * (iconWidth + spacing), -50);
                    rect.sizeDelta = new Vector2(iconWidth, iconHeight);
                }
            }
            // No modo de estudo, os corações continuam visíveis como parte da HUD,
            // mas não representam tentativas: o texto deixa claro que são ilimitadas.
            int filled = mode == GameMode.Estudo_Livre ? slots : Mathf.Min(lives, slots);
            SetIconsActive(_heartIcons, slots);

            // Vidas perdidas deixam o coração vazio no lugar.
            for (int i = 0; _heartIcons != null && i < _heartIcons.Length; i++)
            {
                var image = HeartImage(i);
                if (image != null) image.sprite = i < filled || _emptyHeart == null ? _fullHeart : _emptyHeart;
            }
        }

        private Image HeartImage(int index) =>
            _heartIcons != null && index < _heartIcons.Length && _heartIcons[index] != null
                ? _heartIcons[index].GetComponent<Image>()
                : null;

        public void RenderProgress(int percentage)
        {
            if (_percentageText != null)
                _percentageText.text = $"{percentage}%";
        }

        public void SetTreeAvailable(bool available)
        {
            if (!available && _treePanel != null)
                OverlayAnimator.HideImmediate(_treePanel);

            if (_treeButton != null)
                _treeButton.interactable = available;

            var tint = available ? _treeEnabled : _treeDisabled;

            if (_treeGraphicsToTint != null && _treeGraphicsToTint.Length > 0)
            {
                foreach (var g in _treeGraphicsToTint)
                    if (g != null) g.color = tint;
            }
            else if (_treeButton != null && _treeButton.targetGraphic != null)
            {
                _treeButton.targetGraphic.color = tint;
            }
        }

        public static void SetIconsActive(GameObject[] icons, int count)
        {
            if (icons == null) return;
            for (int i = 0; i < icons.Length; i++)
                if (icons[i] != null)
                    icons[i].SetActive(i < count);
        }
    }
}

