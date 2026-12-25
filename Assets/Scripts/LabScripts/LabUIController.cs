using System.Collections;
using UnityEngine;
using TMPro;
using Data;
using Core;
using Presentation.Lab;
using Presentation.Common;
using Domain;
using UnityEngine.UI;
using Core.Audio;

namespace LabScripts
{
    /// <summary>
    /// View do laboratório no padrão MVP.
    /// Apenas exibe o estado e encaminha entradas do usuário para o
    /// <see cref="LabPresenter"/>. Mantém todas as referências serializadas
    /// e métodos públicos historicamente usados pelos OnClick das scenes/prefabs.
    /// </summary>
    public class LabUIController : MonoBehaviour, ILabView
    {
        private LabPresenter _presenter;
        private LabHudView _hud;
        private LabAudioToggleView _audioToggle;
        private LabPanelsView _panels;

        [Header("Background Escuro (Raycasts Blocker)")]
        public GameObject darkBackground;
        [Header("Painéis principais")]
        public GameObject solutionAnimationPanel;
        public GameObject questionPanel;
        public GameObject historyPanel;
        public GameObject treePanel;
        public GameObject pauseMenuPanel;
        public GameObject questionErrorPanel;
        public GameObject questionVictoryPanel;
        public GameObject defeatPanel;

        [Header("Animação do Painel de Solução")]
        [Tooltip("Controlador de animação de escala do painel de solução (opcional)")]
        [SerializeField] private SolutionPanelAnimator solutionPanelAnimator;

        [Header("Textos de UI")]
        public TextMeshProUGUI solutionAnimationText;
        public TextMeshProUGUI[] questionAlternativeTexts;
        public TextMeshProUGUI victoryCompoundText;
        public TextMeshProUGUI questionPanelTitle;

        [HideInInspector]
        public string currentItemName;

        [Header("HUD")]
        public TextMeshProUGUI difficultyText;
        public TextMeshProUGUI livesText;
        public TextMeshProUGUI modeText;
        public TextMeshProUGUI percentageText;

        [Header("Botões HUD")]
        [SerializeField] private Button treeButton;
        [SerializeField] private Graphic[] treeButtonGraphicsToTint;
        [SerializeField] private Color treeEnabledColor = Color.white;
        [SerializeField] private Color treeDisabledColor = Color.black;

        [Header("Vidas (corações)")]
        [SerializeField] private GameObject[] heartIcons;
        [Tooltip("Imagem que fica no lugar de cada vida perdida.")]
        [SerializeField] private Sprite emptyHeartSprite;

        [Header("Integração com lógica da fase")]
        [SerializeField] private MixingRoundController mixingRoundController;

        [Header("Integração histórico")]
        [SerializeField] private HistoryPanelController historyPanelController;

        [Header("Integração fluxo de perguntas")]
        [SerializeField] private QuestionFlowPresenter questionFlowPresenter;

        [Header("Animator Controller")]
        [SerializeField] private Animator animator;

        [Header("Painel de Informações")]
        public GameObject infoPanel;

        [Header("Tutorial guiado")]
        [SerializeField] private Presentation.Tutorial.TutorialController tutorialController;

        /// <summary>Verdadeiro enquanto o painel de resultado do teste (frasco) está aberto.</summary>
        public bool IsSolutionPanelOpen => solutionPanelAnimator != null && solutionPanelAnimator.IsOpen;

        [Header("Toggle de Música")]
        [SerializeField] private GameObject musicOnObject;
        [SerializeField] private GameObject musicOffObject;

        [Header("Toggle de SFX")]
        [SerializeField] private GameObject sfxOnObject;
        [SerializeField] private GameObject sfxOffObject;

        [Header("Zoom da Árvore")]
        [SerializeField] private Slider treeSlider;
        [SerializeField] private Image treeImage;


        // ─────────────────────────────────────────────
        // Ciclo de vida
        // ─────────────────────────────────────────────

        private void Awake()
        {
            _hud = new LabHudView(
                difficultyText, livesText, modeText, percentageText,
                heartIcons,
                treeButton, treeButtonGraphicsToTint, treeEnabledColor, treeDisabledColor,
                treePanel,
                emptyHeartSprite);

            var audioService = ServiceLocator.TryResolve<IAudioService>(out var a)
                ? a : (IAudioService)new UnityAudioService();
            _audioToggle = new LabAudioToggleView(musicOnObject, musicOffObject, sfxOnObject, sfxOffObject, audioService);

            _panels = new LabPanelsView(
                solutionAnimationPanel,
                 questionPanel, historyPanel, treePanel,
                pauseMenuPanel, questionErrorPanel, questionVictoryPanel, defeatPanel, infoPanel);

            _presenter = new LabPresenter(this);
        }

        void OnEnable()
        {
            // Presenter assina os eventos do Model (GameManager) e dispara a
            // sincronização inicial (dificuldade, vidas, progresso, regras de modo).
            _presenter?.Initialize(questionFlowPresenter);
        }

        void OnDisable()
        {
            _presenter?.Dispose();
        }

        private IEnumerator Start()
        {
            Time.timeScale = 1f;

            HideAllPanels();

            yield return null;
            ShowInfoPanel();

            // Sincronização de dificuldade/vidas/progresso é responsabilidade
            // do LabPresenter (executada em Initialize via OnEnable).

            RefreshMusicToggleVisual();
            RefreshSfxToggleVisual();
        }

        // ─────────────────────────────────────────────
        // Painel de Informações (overlay inicial)
        // ─────────────────────────────────────────────

        public void ShowInfoPanel()
        {
            OverlayAnimator.Show(infoPanel);
        }

        /// <summary>
        /// Chamado pelo botão "Entendi!" no painel de informações.
        /// </summary>
        public void HideInfoPanel()
        {
            SfxManager.Instance?.PlayButtonClick();
            OverlayAnimator.Hide(infoPanel);
            // Na primeira vez que o jogador chega aqui, o tutorial guiado começa.
            tutorialController?.TryAutoStart();
        }

        // ─────────────────────────────────────────────
        // ILabView — comandos disparados pelo LabPresenter
        // ─────────────────────────────────────────────

        public void RenderDifficulty(DifficultyLevelData data, string modeLabel)
        {
            _hud?.RenderDifficulty(data, modeLabel);
        }

        public void RenderLives(int lives, GameMode mode)
        {
            _hud?.RenderLives(lives, mode);
        }

        public void RenderProgress(int percentage)
        {
            _hud?.RenderProgress(percentage);
        }

        public void SetTreeAvailable(bool available)
        {
            _hud?.SetTreeAvailable(available);
        }

        // ─────────────────────────────────────────────
        // Controle de painéis
        // ─────────────────────────────────────────────

        /// <summary>
        /// Fecha todos os painéis imediatamente (sem animação), usada na inicialização.
        /// O solutionAnimationPanel permanece ativo pois possui tratamento próprio.
        /// </summary>
        public void HideAllPanels()
        {
            _panels?.HideAll();
        }

        public void OnRepeatMixButton()
        {
            SfxManager.Instance?.PlayButtonClick();
            SfxManager.Instance?.PlayMix();

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            animator.Play(stateInfo.fullPathHash, -1, 0f);
        }

        // ─────────────────────────────────────────────
        // Solution Animation Panel
        // ─────────────────────────────────────────────

        // O solutionAnimationPanel possui tratamento próprio via SolutionPanelAnimator,
        // portanto não entra no fluxo do OverlayAnimator.

        public void ShowSolutionAnimationPanel()
        {
            if (solutionPanelAnimator != null)
            {
                solutionPanelAnimator.Open();
                animator.enabled = true;
                OverlayAnimator.ShowBackdrop(darkBackground);
            }
            else
            {
                solutionAnimationPanel?.SetActive(true);
            }
        }

        public void HideSolutionAnimationPanel()
        {
            if (solutionPanelAnimator != null)
            {
                var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                animator.Play(stateInfo.fullPathHash, -1, 0f);
                animator.enabled = false;
                OverlayAnimator.HideBackdrop(darkBackground);

                solutionPanelAnimator.Close();
            }
            else
            {
                solutionAnimationPanel?.SetActive(true); // true para não desativar o painel
            }
        }

        // ─────────────────────────────────────────────
        // Question Panel
        // ─────────────────────────────────────────────

        /// <param name="eliminated">Índices das alternativas já erradas: ficam desabilitadas e riscadas.</param>
        public void SetupQuestionPanel(Question question, System.Collections.Generic.ICollection<int> eliminated = null)
        {
            if (questionAlternativeTexts == null || questionAlternativeTexts.Length == 0)
                return;

            for (int i = 0; i < questionAlternativeTexts.Length; i++)
            {
                var label = questionAlternativeTexts[i];
                if (label == null) continue;

                bool hasOption = i < question.Alternatives.Count;
                var parentObj = label.transform.parent != null
                    ? label.transform.parent.gameObject
                    : null;

                if (parentObj != null)
                    parentObj.SetActive(hasOption);

                if (!hasOption) continue;

                // Alternativa já errada: texto esmaecido com o risco em cor cheia por cima.
                bool isEliminated = eliminated != null && eliminated.Contains(i);
                string option = question.Alternatives[i];
                string color = ColorUtility.ToHtmlStringRGB(label.color);
                label.text = isEliminated
                    ? $"<s color=#{color}FF><color=#{color}80>{option}</color></s>"
                    : option;

                var button = parentObj != null ? parentObj.GetComponent<Button>() : null;
                if (button != null) button.interactable = !isEliminated;
            }
        }

        public void ShowQuestionPanel()
        {
            OverlayAnimator.Show(questionPanel);
            OverlayAnimator.ShowBackdrop(darkBackground);
        }

        public void HideQuestionPanel()
        {
            OverlayAnimator.Hide(questionPanel);
            OverlayAnimator.HideBackdrop(darkBackground);
        }

        /// <summary>
        /// Chamado pelos botões de alternativa. O índice vem direto do OnClick do botão.
        /// </summary>
        public void OnQuestionSelect(int optionIndex)
        {
            SfxManager.Instance?.PlayButtonClick();

            Debug.Log($"[LabUI] Alternativa escolhida index={optionIndex}");

            // O quiz só fecha no acerto (ou na derrota); no erro ele continua aberto.
            if (questionFlowPresenter != null)
            {
                questionFlowPresenter.OnAnswerSelected(optionIndex);
            }
            else
            {
                Debug.LogWarning("[LabUIController] QuestionFlowPresenter não atribuído.");
            }
        }

        private const float ShakeDuration = 0.45f;
        private const float ShakeDistance = 22f;
        private const float ShakeCycles = 5f;

        /// <summary>
        /// Feedback de erro dentro do quiz: risca e desabilita a alternativa e treme só o botão dela.
        /// </summary>
        public void ShowWrongAnswer(Question question, int optionIndex, System.Collections.Generic.ICollection<int> eliminated)
        {
            SetupQuestionPanel(question, eliminated);

            if (questionAlternativeTexts == null || optionIndex < 0 || optionIndex >= questionAlternativeTexts.Length) return;
            var label = questionAlternativeTexts[optionIndex];
            if (label != null && label.transform.parent is RectTransform button)
                StartCoroutine(Shake(button));
        }

        private static IEnumerator Shake(RectTransform target)
        {
            float restX = target.anchoredPosition.x;
            for (float t = 0f; t < ShakeDuration; t += Time.unscaledDeltaTime)
            {
                float progress = t / ShakeDuration;
                float offset = Mathf.Sin(progress * ShakeCycles * 2f * Mathf.PI) * ShakeDistance * (1f - progress);
                SetX(restX + offset);
                yield return null;
            }
            SetX(restX);

            // Só o eixo X: a altura continua sendo do layout da lista.
            void SetX(float x) => target.anchoredPosition = new Vector2(x, target.anchoredPosition.y);
        }

        /// <summary>
        /// Botão na HUD para abrir a pergunta da rodada atual.
        /// </summary>
        public void OpenQuestionForCurrentCompound()
        {
            SfxManager.Instance?.PlayButtonClick();

            if (questionFlowPresenter != null)
            {
                questionFlowPresenter.ShowQuestionForCurrentCompound();
            }
            else
            {
                Debug.LogWarning("[LabUIController] QuestionFlowPresenter não atribuído.");
            }
        }

        // ─────────────────────────────────────────────
        // History Panel
        // ─────────────────────────────────────────────

        public void ShowHistoryPanel()
        {
            SfxManager.Instance?.PlayHistoryClick();

            OverlayAnimator.Show(historyPanel);
            OverlayAnimator.ShowBackdrop(darkBackground);

            if (historyPanelController != null)
                historyPanelController.RefreshHistory();
        }

        public void HideHistoryPanel()
        {
            SfxManager.Instance?.PlayButtonClick();
            OverlayAnimator.Hide(historyPanel);
            OverlayAnimator.HideBackdrop(darkBackground);
        }

        // ─────────────────────────────────────────────
        // Tree Panel
        // ─────────────────────────────────────────────

        public void ShowTreePanel()
        {
            var gm = GameManager.Instance;
            var mode = (gm != null && gm.CurrentDifficulty != null)
                ? gm.CurrentDifficulty.mode
                : GameMode.Estudo_Livre;

            if (!GameModeRulesFactory.For(mode).AllowsDecisionTree)
                return;

            SfxManager.Instance?.PlayTreeClick();
            OverlayAnimator.Show(treePanel);
            OverlayAnimator.ShowBackdrop(darkBackground);
        }

        public void HideTreePanel()
        {
            SfxManager.Instance?.PlayButtonClick();
            OverlayAnimator.Hide(treePanel);
            OverlayAnimator.HideBackdrop(darkBackground);
        }

        // ─────────────────────────────────────────────
        // Question Error Panel
        // ─────────────────────────────────────────────

        // O painel "Tentar Novamente" saiu da cena: o erro é mostrado no próprio quiz (ShowWrongAnswer).
        // Ele está guardado em Prefabs - UI/QuestionError_Overlay; este método é o do botão dele.
        public void HideQuestionErrorPanel()
        {
            SfxManager.Instance?.PlayButtonClick();
            OverlayAnimator.Hide(questionErrorPanel);
            OverlayAnimator.HideBackdrop(darkBackground);
        }

        // ─────────────────────────────────────────────
        // Question Victory Panel
        // ─────────────────────────────────────────────

        /// <summary>
        /// Exibe o painel de vitória preenchendo o texto "Composto X".
        /// </summary>
        public void ShowQuestionVictoryPanel(string compoundName)
        {
            if (victoryCompoundText != null)
                victoryCompoundText.text = string.IsNullOrEmpty(compoundName)
                    ? "Composto X:"
                    : $"Composto X:\n{compoundName}";

            OverlayAnimator.Show(questionVictoryPanel);
            OverlayAnimator.ShowBackdrop(darkBackground);
        }

        // Fallback caso alguém chame sem nome.
        public void ShowQuestionVictoryPanel()
        {
            ShowQuestionVictoryPanel(string.Empty);
        }

        public void HideQuestionVictoryPanel()
        {
            OverlayAnimator.Hide(questionVictoryPanel);
            OverlayAnimator.HideBackdrop(darkBackground);
        }

        /// <summary>
        /// Botão "Próxima fase" no painel de vitória.
        /// </summary>
        public void OnVictoryNextPhase()
        {
            SfxManager.Instance?.PlayButtonClick();
            
            OverlayAnimator.HideBackdrop(darkBackground);
            OverlayAnimator.Hide(questionVictoryPanel, onComplete: () =>
            {
                _presenter?.OnNextPhaseRequested();
            });
        }

        /// <summary>
        /// Botão "Reiniciar" no painel de vitória.
        /// </summary>
        public void OnVictoryRestart()
        {
            SfxManager.Instance?.PlayButtonClick();
            _presenter?.OnRestartRequested();
        }

        /// <summary>
        /// Botão "Voltar ao menu" no painel de vitória.
        /// </summary>
        public void OnVictoryReturnToMenu()
        {
            SfxManager.Instance?.PlayButtonClick();
            _presenter?.OnReturnToMenuAfterFlowRequested();
        }

        // ─────────────────────────────────────────────
        // Defeat Panel (Derrota)
        // ─────────────────────────────────────────────

        public void ShowDefeatPanel()
        {
            // Se a última vida foi perdida no quiz, deixa o botão terminar de tremer antes.
            if (questionPanel != null && questionPanel.activeInHierarchy)
                StartCoroutine(ShowDefeatAfterWrongAnswer());
            else
                OpenDefeatPanel();
        }

        private IEnumerator ShowDefeatAfterWrongAnswer()
        {
            // bloqueia os toques no quiz durante a espera, sem esmaecer os outros botões
            if (questionPanel.TryGetComponent<CanvasGroup>(out var group)) group.blocksRaycasts = false;
            yield return new WaitForSecondsRealtime(ShakeDuration + 0.25f);
            OverlayAnimator.HideImmediate(questionPanel);
            OpenDefeatPanel();
        }

        private void OpenDefeatPanel()
        {
            SfxManager.Instance?.PlayLose();

            OverlayAnimator.Show(defeatPanel, ignoreTimeScale: true);
            OverlayAnimator.ShowBackdrop(darkBackground);
            Time.timeScale = 0f;
        }

        public void HideDefeatPanel()
        {
            SfxManager.Instance?.PlayButtonClick();

            OverlayAnimator.Hide(defeatPanel, onComplete: () =>
            {
                Time.timeScale = 1f;
            }, ignoreTimeScale: true);
            OverlayAnimator.HideBackdrop(darkBackground);
        }

        /// <summary>
        /// Botão "Reiniciar" no painel de derrota.
        /// </summary>
        public void OnDefeatRestart()
        {
            SfxManager.Instance?.PlayButtonClick();
            _presenter?.OnDefeatRestartRequested();
        }

        /// <summary>
        /// Botão "Voltar ao menu" no painel de derrota.
        /// </summary>
        public void OnDefeatReturnToMenu()
        {
            SfxManager.Instance?.PlayButtonClick();
            _presenter?.OnReturnToMenuAfterFlowRequested();
        }

        // ─────────────────────────────────────────────
        // Menu de pausa
        // ─────────────────────────────────────────────

        /// <summary>
        /// Botão de pausa (||) na tela do laboratório.
        /// </summary>
        public void PauseGame()
        {
            SfxManager.Instance?.PlayButtonClick();

            // timeScale é zerado DEPOIS de iniciar a animação para que o LeanTween
            // ainda consiga processar o primeiro frame. ignoreTimeScale:true garante
            // que a animação rode mesmo com timeScale == 0.
            OverlayAnimator.Show(pauseMenuPanel, ignoreTimeScale: true);
            OverlayAnimator.ShowBackdrop(darkBackground);
            Time.timeScale = 0f;
        }

        /// <summary>
        /// Botão "Retomar" dentro do painel de pausa.
        /// </summary>
        public void ResumeGame()
        {
            SfxManager.Instance?.PlayButtonClick();

            // Restaura o timeScale antes de animar para que o jogo retome
            // imediatamente; ignoreTimeScale:true mantém a animação de saída fluida.
            Time.timeScale = 1f;
            OverlayAnimator.Hide(pauseMenuPanel, ignoreTimeScale: true);
            OverlayAnimator.HideBackdrop(darkBackground);
        }

        /// <summary>
        /// Botão "Voltar ao Menu Principal" no painel de pausa.
        /// </summary>
        public void ReturnToMainMenu()
        {
            SfxManager.Instance?.PlayButtonClick();
            _presenter?.OnReturnToMenuFromPauseRequested();
        }

        /// <summary>
        /// Botão "Fechar o jogo" (encerra a aplicação).
        /// </summary>
        public void QuitGame()
        {
            SfxManager.Instance?.PlayButtonClick();

            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ─────────────────────────────────────────────
        // Utilidades internas
        // ─────────────────────────────────────────────

        /// <summary>
        /// Implementação de <see cref="ILabView.ResetFlowState"/>: limpa overlays
        /// e sincroniza estado de gameplay via GameManager. Pública para o
        /// Presenter chamar, mas também usada internamente.
        /// </summary>
        public void ResetFlowState(bool resetScore, bool resetLives)
        {
            Time.timeScale = 1f;

            // solutionAnimationPanel tem tratamento próprio — permanece ativo.
            if (solutionAnimationPanel) solutionAnimationPanel.SetActive(true);

            // Todos os outros overlays fecham imediatamente (reset de estado, sem animação).
            OverlayAnimator.HideImmediate(questionPanel);
            OverlayAnimator.HideImmediate(pauseMenuPanel);
            OverlayAnimator.HideImmediate(questionErrorPanel);
            OverlayAnimator.HideImmediate(questionVictoryPanel);
            OverlayAnimator.HideImmediate(defeatPanel);
            OverlayAnimator.HideImmediate(historyPanel);
            OverlayAnimator.HideImmediate(treePanel);
            OverlayAnimator.HideImmediate(infoPanel);

            OverlayAnimator.HideBackdropImmediate(darkBackground);

            if (victoryCompoundText) victoryCompoundText.text = "Composto X:";

            GameManager.Instance?.ResetRunState(resetScore, resetLives);

            mixingRoundController?.ResetRoundState(clearCompound: false);
        }

        // ─────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────

        private GameMode GetCurrentMode()
        {
            var gm = GameManager.Instance;
            return gm != null && gm.CurrentDifficulty != null
                ? gm.CurrentDifficulty.mode
                : GameMode.Estudo_Livre;
        }

        /// <summary>
        /// Ativa os primeiros 'count' ícones do array e desativa o restante.
        /// </summary>
        private static void SetIconsActive(GameObject[] icons, int count)
        {
            LabHudView.SetIconsActive(icons, count);
        }

        // ─────────────────────────────────────────────
        // Música
        // ─────────────────────────────────────────────

        public void OnClickEnableMusic()
        {
            _audioToggle?.EnableMusic();
        }

        public void OnClickDisableMusic()
        {
            _audioToggle?.DisableMusic();
        }

        public void RefreshMusicToggleVisual()
        {
            _audioToggle?.RefreshMusicVisual();
        }

        // ─────────────────────────────────────────────
        // SFX
        // ─────────────────────────────────────────────

        public void OnClickEnableSfx()
        {
            Debug.Log("=== LAB: CLICOU EM LIGAR SFX ===");
            _audioToggle?.EnableSfx();
        }

        public void OnClickDisableSfx()
        {
            Debug.Log("=== LAB: CLICOU EM DESLIGAR SFX ===");
            _audioToggle?.DisableSfx();
        }

        public void RefreshSfxToggleVisual()
        {
            _audioToggle?.RefreshSfxVisual();
        }

        public void OnTreeSliderChange()
        {
            if (treeImage != null && treeSlider != null)
            {
                float zoomValue = treeSlider.value;
                treeImage.transform.localScale = Vector3.one * zoomValue;
            }
        }
    }
}

