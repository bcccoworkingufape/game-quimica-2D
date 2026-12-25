using System;
using System.Collections;
using System.Collections.Generic;
using Core;
using Domain;
using LabScripts;
using Presentation.Common;
using Presentation.Lab;
using TMPro;
using UnityEngine;

namespace Presentation.Tutorial
{
    /// <summary>
    /// Tutorial guiado do laboratório. Executa uma sequência de passos; em cada um,
    /// a tela é escurecida e bloqueada, exceto o alvo, e o Molz explica o que fazer.
    /// Os passos avançam observando o estado real do jogo (painel aberto, teste feito...),
    /// sem alterar as regras do jogo.
    /// </summary>
    public sealed class TutorialController : MonoBehaviour
    {
        private enum StepKind
        {
            Read,   // só leitura: avança no botão do balão
            Click,  // o jogador precisa tocar no alvo: avança quando a condição for verdadeira
            Choose, // o jogador precisa acertar uma opção: errar mostra uma dica e deixa tentar de novo
            Watch   // só o alvo em foco, sem balão, por alguns segundos
        }

        private sealed class Step
        {
            public Func<string> Text;
            public Func<RectTransform[]> Targets;
            public StepKind Kind;
            public Func<bool> Done;
            public string Action = "Entendi!";
            public BubblePlacement Placement = BubblePlacement.Auto;
            public float Delay = 0.45f;
            public float Padding = -1f;
            public Func<bool> ReadyWhen;
            public Func<bool> SkipIf;
            /// <summary>Executado ao entrar no passo, antes da espera (Delay).</summary>
            public Action OnEnter;

            /// <summary>Segundos em que o alvo segue em foco, já sem o balão, depois do "Entendi!".</summary>
            public float HoldAfter;
            public Action OnHold;

            // Só para StepKind.Choose
            public Func<RectTransform[]> Choices;
            public int CorrectChoice;
            public Func<string> WrongText;
            public Func<string> RightText;
        }

        /// <summary>Tempo de observação sem balão depois do "Entendi!" (segundos).</summary>
        private const float ObserveSeconds = 2.5f;
        private const float TightPadding = 6f;

        /// <summary>
        /// Amostra fixa do tutorial. S2 é a rota mais curta (Água e Éter) e mostra os dois
        /// resultados possíveis: solúvel em Água e insolúvel em Éter.
        /// </summary>
        private const string TutorialGroup = "S2";
        private const string TutorialOnlyTag = "\n<size=80%>(exercício exclusivo do tutorial)</size>";

        [Header("Núcleo")]
        [SerializeField] private LabUIController lab;
        [SerializeField] private QuestionFlowPresenter questionFlow;
        [SerializeField] private TutorialOverlayView view;

        [Header("Alvos - estante e botões")]
        [SerializeField] private RectTransform treeButton;
        [SerializeField] private RectTransform waterButton;
        [SerializeField] private RectTransform historyButton;
        [SerializeField] private RectTransform glossaryButton;
        [SerializeField] private RectTransform molz;

        [Header("Alvos - árvore")]
        [SerializeField] private RectTransform treeViewport;
        [SerializeField] private RectTransform treeRootTarget;
        [SerializeField] private RectTransform treeCloseButton;

        [Header("Alvos - resultado do teste")]
        [SerializeField] private RectTransform flaskRect;
        [SerializeField] private TMP_Text legendText;
        [SerializeField] private RectTransform solutionCloseButton;

        [Header("Alvos - histórico")]
        [SerializeField] private RectTransform historyList;
        [SerializeField] private RectTransform historyCloseButton;

        [Header("Alvos - glossário")]
        [SerializeField] private GlossaryOverlayController glossary;
        [SerializeField] private RectTransform glossaryBook;
        [SerializeField] private RectTransform glossaryGroupsTab;
        [SerializeField] private RectTransform glossaryCloseButton;
        [Tooltip("Índice da aba 'Grupos Solúveis' no glossário.")]
        [SerializeField] private int glossaryGroupsTabIndex = 2;

        [Header("Alvos - quiz")]
        [SerializeField] private RectTransform victoryNextButton;

        private Coroutine _routine;
        private bool _actionPressed;
        private int _choicePressed = -1;
        private int _pageAtStep;
        private MixingRoundController _mixing;
        private PinchZoomPanView _treeZoom;
        private SolubilityOutcome _lastOutcome;
        private int _allowedSolventId;

        // Rota correta da amostra atual (calculada ao iniciar)
        private IReadOnlyList<int> _path;
        private string _group;
        private readonly Dictionary<int, RectTransform> _solventButtons = new Dictionary<int, RectTransform>();
        private readonly Dictionary<int, string> _solventNames = new Dictionary<int, string>();
        private readonly Dictionary<string, RectTransform> _treeNodes = new Dictionary<string, RectTransform>();
        private GameManager _gm;

        public bool IsRunning => _routine != null;

        // ───────────── Ciclo de vida ─────────────

        private void Awake()
        {
            if (lab == null) lab = FindAnyObjectByType<LabUIController>();
            if (questionFlow == null) questionFlow = FindAnyObjectByType<QuestionFlowPresenter>();
            _mixing = FindAnyObjectByType<MixingRoundController>();
            if (treeViewport != null) _treeZoom = treeViewport.GetComponent<PinchZoomPanView>();
            if (view != null)
            {
                view.ActionClicked += OnActionClicked;
                view.ChoiceClicked += OnChoiceClicked;
                view.SkipClicked += OnSkipClicked;
                view.HideAll();
            }
        }

        private void Start()
        {
            _gm = GameManager.Instance;
            if (_gm != null) _gm.OnSolubilityTestPerformed += OnTestPerformed;
        }

        private void OnDestroy()
        {
            SetGuided(false);
            if (_gm != null) _gm.OnSolubilityTestPerformed -= OnTestPerformed;
            if (view != null)
            {
                view.ActionClicked -= OnActionClicked;
                view.ChoiceClicked -= OnChoiceClicked;
                view.SkipClicked -= OnSkipClicked;
            }
        }

        // ───────────── API pública ─────────────

        /// <summary>Chamado quando o painel de informações inicial fecha: só abre na primeira vez.</summary>
        public void TryAutoStart()
        {
            if (TutorialProgress.IsCompleted || IsRunning) return;
            Begin();
        }

        /// <summary>Botão "Como jogar" do menu de pausa: fecha a pausa e refaz o tutorial.</summary>
        public void StartReplay()
        {
            if (IsRunning) return;
            lab?.ResumeGame();
            // O painel inicial pode ainda estar aberto atrás da pausa e cobriria os alvos.
            if (lab != null) OverlayAnimator.Hide(lab.infoPanel);
            Begin();
        }

        private void Begin()
        {
            questionFlow?.TryUseQuestionOfGroup(TutorialGroup);
            if (view == null || lab == null || !TryLoadRoute())
            {
                Debug.LogWarning("[Tutorial] Amostra atual sem rota de testes conhecida; tutorial não iniciado.");
                return;
            }

            MapSolventButtons();
            MapTreeNodes();
            _lastOutcome = null;
            _actionPressed = false;
            SetGuided(true);
            _routine = StartCoroutine(Run(BuildSteps()));
        }

        /// <summary>
        /// Enquanto o tutorial roda, só o solvente do passo atual reage, e repetir um teste
        /// que já contava ponto (ao refazer o tutorial) não é punido como desvio.
        /// </summary>
        private void SetGuided(bool guided)
        {
            _allowedSolventId = 0;
            if (_mixing != null)
                _mixing.SolventFilter = guided ? id => id == _allowedSolventId : (Func<int, bool>)null;
            if (_gm != null) _gm.IgnoreRepeatedTests = guided;
        }

        private bool TryLoadRoute()
        {
            _path = null;
            if (_mixing == null || !ServiceLocator.TryResolve<ICompoundRepository>(out var compounds)) return false;
            var compound = compounds.GetById(_mixing.CurrentCompoundId);
            if (compound == null || !SolubilityTestFlow.TryCreate(compound.Group, out var flow)) return false;
            _group = compound.Group.Trim().ToUpperInvariant();
            _path = flow.SolventPath;
            return true;
        }

        private void OnActionClicked() => _actionPressed = true;
        private void OnChoiceClicked(int index) => _choicePressed = index;

        private void OnSkipClicked()
        {
            if (_routine != null) StopCoroutine(_routine);
            Finish();
        }

        private void OnTestPerformed(SolubilityOutcome outcome) => _lastOutcome = outcome;

        private void Finish()
        {
            _routine = null;
            SetGuided(false);
            TutorialProgress.MarkCompleted();
            view?.HideAll();
        }

        // ───────────── Execução ─────────────

        private IEnumerator Run(List<Step> steps)
        {
            // dá tempo para a animação de fechar o painel de informações
            view.BlockEverything();
            yield return new WaitForSecondsRealtime(0.5f);

            foreach (var step in steps)
            {
                if (step.SkipIf != null && step.SkipIf()) continue;

                view.BlockEverything();
                step.OnEnter?.Invoke();
                if (step.Delay > 0f) yield return new WaitForSecondsRealtime(step.Delay);

                // Ao observar, o alvo já fica visível enquanto a mistura acontece.
                if (step.Kind == StepKind.Watch) view.FocusOnly(step.Targets());

                if (step.ReadyWhen != null)
                {
                    float timeout = 8f;
                    while (!step.ReadyWhen() && timeout > 0f)
                    {
                        timeout -= Time.unscaledDeltaTime;
                        yield return null;
                    }
                }

                if (step.Kind == StepKind.Watch)
                {
                    yield return new WaitForSecondsRealtime(ObserveSeconds);
                    continue;
                }

                _actionPressed = false;
                ShowStep(step, step.Text());

                if (step.Kind == StepKind.Read)
                {
                    yield return new WaitUntil(() => _actionPressed);
                    if (step.HoldAfter > 0f)
                    {
                        view.FocusOnly(step.Targets());
                        step.OnHold?.Invoke();
                        yield return new WaitForSecondsRealtime(step.HoldAfter);
                    }
                }
                else if (step.Kind == StepKind.Choose)
                {
                    view.ShowChoices(step.Choices());
                    while (true)
                    {
                        _choicePressed = -1;
                        yield return new WaitUntil(() => _choicePressed >= 0);
                        bool correct = _choicePressed == step.CorrectChoice;
                        view.MarkChoice(_choicePressed, correct);
                        ShowStep(step, correct ? step.RightText() : step.WrongText());
                        if (correct) break;
                    }
                    yield return new WaitForSecondsRealtime(1.8f);
                }
                else
                {
                    yield return new WaitUntil(step.Done);
                }
            }

            Finish();
        }

        private void ShowStep(Step step, string text)
        {
            view.Present(
                text,
                step.Targets?.Invoke(),
                blockHole: step.Kind != StepKind.Click,
                actionText: step.Kind == StepKind.Read ? step.Action : null,
                placement: step.Placement,
                padding: step.Padding);
        }

        // ───────────── Estado do jogo (somente leitura) ─────────────

        private bool TreeAvailable
        {
            get
            {
                var gm = GameManager.Instance;
                var mode = gm != null && gm.CurrentDifficulty != null ? gm.CurrentDifficulty.mode : GameMode.Estudo_Livre;
                return GameModeRulesFactory.For(mode).AllowsDecisionTree;
            }
        }

        private bool TreeOpen => lab.treePanel != null && lab.treePanel.activeInHierarchy;
        private bool HistoryOpen => lab.historyPanel != null && lab.historyPanel.activeInHierarchy;
        private bool QuestionOpen => lab.questionPanel != null && lab.questionPanel.activeInHierarchy;
        private bool VictoryOpen => lab.questionVictoryPanel != null && lab.questionVictoryPanel.activeInHierarchy;

        private RectTransform CorrectAlternative()
        {
            int index = questionFlow != null ? questionFlow.GetCorrectAlternativeIndex() : -1;
            var labels = lab.questionAlternativeTexts;
            if (labels == null || index < 0 || index >= labels.Length || labels[index] == null) return null;
            return labels[index].transform.parent as RectTransform;
        }

        private static RectTransform[] T(params RectTransform[] targets) => targets;

        // ───────────── Estante e árvore ─────────────

        private void MapSolventButtons()
        {
            _solventButtons.Clear();
            _solventNames.Clear();
            foreach (var handler in FindObjectsByType<SolventClickHandler>(FindObjectsInactive.Include))
            {
                if (!(handler.transform is RectTransform rect)) continue;
                _solventButtons[handler.SolventId] = rect;
                _solventNames[handler.SolventId] = handler.SolventName.Replace("  ", " ");
            }
        }

        // Posição de cada quadro/círculo em new_decision_tree.png (medida em 1600 x 1366, a partir do topo).
        // Se a imagem da árvore mudar, atualize esta tabela.
        private static readonly Vector2 TreeImageSize = new Vector2(1600f, 1366f);
        private static readonly Dictionary<string, Rect> TreeLayout = new Dictionary<string, Rect>
        {
            { "1", Rect.MinMaxRect(490, 1281, 889, 1366) },
            { "2", Rect.MinMaxRect(721, 1034, 971, 1118) },
            { "3", Rect.MinMaxRect(910, 793, 1160, 877) },
            { "4", Rect.MinMaxRect(408, 1034, 658, 1118) },
            { "5", Rect.MinMaxRect(428, 794, 679, 878) },
            { "6", Rect.MinMaxRect(151, 794, 401, 878) },
            { "7", Rect.MinMaxRect(77, 554, 327, 638) },
            { "8", Rect.MinMaxRect(286, 304, 537, 388) },
            { "N2", Circle(279, 69) }, { "N1", Circle(556, 69) },
            { "I", Circle(69, 319) }, { "B", Circle(414, 569) },
            { "A2", Circle(571, 516) }, { "A1", Circle(848, 516) },
            { "S2", Circle(760, 809) }, { "SB", Circle(1283, 285) },
            { "SA", Circle(1530, 569) }, { "S1", Circle(1358, 853) }
        };

        /// <summary>Para onde cada teste leva: [insolúvel, solúvel], ou as três cores do tornassol.</summary>
        private static readonly Dictionary<int, string[]> TreeBranches = new Dictionary<int, string[]>
        {
            { 1, new[] { "4", "2" } },
            { 2, new[] { "S2", "3" } },
            { 3, new[] { "SB", "SA", "S1" } },
            { 4, new[] { "6", "5" } },
            { 5, new[] { "A2", "A1" } },
            { 6, new[] { "7", "B" } },
            { 7, new[] { "I", "8" } },
            { 8, new[] { "N2", "N1" } }
        };

        private static Rect Circle(float x, float y) => new Rect(x - 69f, y - 69f, 138f, 138f);

        /// <summary>Cria (uma vez) marcadores invisíveis sobre os quadros da imagem da árvore.</summary>
        private void MapTreeNodes()
        {
            if (_treeNodes.Count > 0 || treeRootTarget == null) return;
            foreach (var pair in TreeLayout)
            {
                var node = (RectTransform)new GameObject($"TutorialNode_{pair.Key}", typeof(RectTransform)).transform;
                node.SetParent(treeRootTarget.parent, false);
                Rect r = Normalized(pair.Value);
                node.anchorMin = r.min;
                node.anchorMax = r.max;
                node.offsetMin = node.offsetMax = Vector2.zero;
                _treeNodes[pair.Key] = node;
            }
        }

        /// <summary>Converte da imagem (origem no topo) para âncoras (origem embaixo, 0 a 1).</summary>
        private static Rect Normalized(Rect r) => Rect.MinMaxRect(
            r.xMin / TreeImageSize.x, 1f - r.yMax / TreeImageSize.y,
            r.xMax / TreeImageSize.x, 1f - r.yMin / TreeImageSize.y);

        private RectTransform[] BranchNodes(int solventId) =>
            Array.ConvertAll(TreeBranches[solventId], key => _treeNodes[key]);

        private RectTransform[] BranchWithParent(int solventId)
        {
            var list = new List<RectTransform>(BranchNodes(solventId)) { _treeNodes[solventId.ToString()] };
            return list.ToArray();
        }

        /// <summary>Aproxima a árvore no trecho que interessa, para os rótulos ficarem legíveis.</summary>
        private void ZoomToBranch(int solventId)
        {
            Rect area = TreeLayout[solventId.ToString()];
            foreach (var key in TreeBranches[solventId])
            {
                Rect n = TreeLayout[key];
                area = Rect.MinMaxRect(Mathf.Min(area.xMin, n.xMin), Mathf.Min(area.yMin, n.yMin),
                                       Mathf.Max(area.xMax, n.xMax), Mathf.Max(area.yMax, n.yMax));
            }
            _treeZoom?.FocusOn(Normalized(area), 0.88f, 2.2f);
        }

        // ───────────── Textos ─────────────

        private string SolventName(int id) => _solventNames.TryGetValue(id, out var name) ? name : "solvente";

        private static string GroupLabel(string group) =>
            group.Length > 1 ? $"{group[0]}<sub>{group.Substring(1)}</sub>" : group;

        /// <summary>Resultado do último teste em palavras: "foi solúvel em Água".</summary>
        private string LastResult()
        {
            if (_lastOutcome == null) return "já foi testada";
            if (_lastOutcome.Solvent.Id == 3)
            {
                switch (_lastOutcome.LitmusResult)
                {
                    case LitmusResultKind.Acidic: return "deixou o tornassol <b>vermelho</b>";
                    case LitmusResultKind.Basic: return "deixou o tornassol <b>azul</b>";
                    default: return "<b>não alterou</b> a cor do tornassol";
                }
            }
            string result = _lastOutcome.SolubilityResult == SolubilityResultKind.Soluble ? "solúvel" : "insolúvel";
            return $"foi <b>{result}</b> em {SolventName(_lastOutcome.Solvent.Id)}";
        }

        // ───────────── Roteiro ─────────────

        private List<Step> BuildSteps()
        {
            var steps = new List<Step>();

            // 0. Boas-vindas
            steps.Add(new Step
            {
                Kind = StepKind.Read,
                Text = () => "Olá, Alquimista! Eu sou o <b>Molz</b>. Vou te mostrar, passo a passo, como descobrir a <b>amostra desconhecida</b>. Vamos começar?",
                Action = "Vamos lá!",
                Placement = BubblePlacement.Center,
                Delay = 0.2f
            });

            // 1. Olhar a árvore
            if (TreeAvailable)
            {
                steps.Add(OpenTree("Toque na <b>Árvore de Decisão</b>. Ela é o seu guia para escolher cada teste."));
                steps.Add(new Step
                {
                    Kind = StepKind.Read,
                    Text = () => "O primeiro teste é sempre feito com <b>Água destilada</b>. É aqui que a árvore começa!",
                    Targets = () => T(treeRootTarget),
                    Placement = BubblePlacement.Bottom, // deixa a árvore inteira à vista
                    Delay = 0.7f,
                    HoldAfter = ObserveSeconds
                });
                steps.Add(CloseTree("Toque no <b>X</b> para sair da árvore."));
            }

            // 2 a 6. Testes, na ordem da árvore, até chegar ao grupo
            for (int i = 0; i < _path.Count; i++)
            {
                AddTest(steps, i);
                if (i == 1) AddHistory(steps);
                AddNextDecision(steps, i);
            }

            AddGlossary(steps);
            AddQuiz(steps);

            // 9. Fim
            steps.Add(new Step
            {
                Kind = StepKind.Read,
                Text = () => "<b>Tutorial concluído!</b> Se precisar relembrar, o <b>Glossário</b> tem um resumo deste tutorial, além de guias sobre solubilidade e grupos. Para refazer o tutorial, use o <b>Como jogar</b> no menu de pausa.",
                Targets = () => T(glossaryButton),
                Action = "Concluir",
                Delay = 1.0f
            });

            return steps;
        }

        private Step OpenTree(string text) => new Step
        {
            Kind = StepKind.Click,
            Text = () => text,
            Targets = () => T(treeButton),
            Done = () => TreeOpen
        };

        private Step CloseTree(string text) => new Step
        {
            Kind = StepKind.Click,
            Text = () => text,
            Targets = () => T(treeCloseButton),
            Done = () => !TreeOpen,
            Placement = BubblePlacement.Bottom,
            Delay = 0.2f
        };

        /// <summary>Um teste na estante: só o solvente certo fica livre, depois o resultado é observado.</summary>
        private void AddTest(List<Step> steps, int index)
        {
            int solventId = _path[index];
            bool first = index == 0;

            steps.Add(new Step
            {
                Kind = StepKind.Click,
                OnEnter = () => _allowedSolventId = solventId,
                Text = () =>
                {
                    if (first)
                        return TreeAvailable
                            ? "Agora, na estante, toque na <b>Água</b> para fazer o primeiro teste."
                            : "Neste modo não há árvore. Comece sempre pela <b>Água</b>: toque nela na estante.";
                    return TreeAvailable
                        ? $"Na estante, toque em <b>{SolventName(solventId)}</b>, o teste que a árvore indicou."
                        : $"A amostra {LastResult()}. Nesse caso, o próximo teste é com <b>{SolventName(solventId)}</b>: toque nele na estante.";
                },
                Targets = () => T(_solventButtons.TryGetValue(solventId, out var button) ? button : null),
                Padding = TightPadding,
                Placement = BubblePlacement.Bottom, // não cobre os rótulos da estante
                Done = () => lab.IsSolutionPanelOpen
            });

            if (first)
            {
                steps.Add(new Step
                {
                    Kind = StepKind.Read,
                    OnEnter = () => _allowedSolventId = 0,
                    Text = () => "Observe o frasco: se tudo se misturar numa fase só, é <b>solúvel</b>; se separar em duas fases, é <b>insolúvel</b>. Toque em Entendi para rever a mistura.",
                    Targets = () => T(flaskRect),
                    Delay = 0.8f,
                    HoldAfter = ObserveSeconds,
                    OnHold = () => lab.OnRepeatMixButton()
                });
                steps.Add(new Step
                {
                    Kind = StepKind.Read,
                    Text = () => "O resultado também aparece escrito aqui: o estado do composto, se é solúvel e, se não for, se é mais ou menos denso.",
                    Targets = () => T(LegendRect),
                    ReadyWhen = LegendReady,
                    Delay = 0.1f,
                    HoldAfter = ObserveSeconds
                });
            }
            else
            {
                steps.Add(new Step
                {
                    Kind = StepKind.Watch,
                    OnEnter = () => _allowedSolventId = 0,
                    Targets = () => T(flaskRect, LegendRect),
                    ReadyWhen = LegendReady,
                    Delay = 0f
                });
            }

            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => first
                    ? "Quando terminar de observar, toque no <b>X</b> para fechar o resultado."
                    : $"A amostra {LastResult()}. Toque no <b>X</b> para fechar.",
                Targets = () => T(solutionCloseButton),
                Done = () => !lab.IsSolutionPanelOpen,
                Placement = BubblePlacement.Bottom,
                Delay = 0.1f
            });
        }

        private RectTransform LegendRect => legendText != null ? legendText.rectTransform : null;
        private bool LegendReady() => legendText == null || legendText.color.a > 0.9f;

        /// <summary>O jogador precisa apontar, na árvore, para onde o resultado leva (próximo teste ou grupo).</summary>
        private void AddNextDecision(List<Step> steps, int index)
        {
            int solventId = _path[index];
            bool last = index == _path.Count - 1;
            string answer = last ? _group : _path[index + 1].ToString();
            string answerLabel = last ? $"grupo {GroupLabel(_group)}" : SolventName(_path[index + 1]);

            if (!TreeAvailable)
            {
                if (last)
                    steps.Add(new Step
                    {
                        Kind = StepKind.Read,
                        Text = () => $"A amostra {LastResult()}. Com esses resultados, ela pertence ao <b>{answerLabel}</b>!"
                    });
                return;
            }

            steps.Add(OpenTree(index == 0
                ? "Abra a <b>árvore</b> de novo para descobrir qual é o próximo teste."
                : "Volte à <b>árvore</b> para ver aonde esse resultado leva."));
            if (index == 0)
            {
                // Tocar nos testes da árvore não faz parte do jogo: avisa antes do primeiro exercício.
                steps.Add(new Step
                {
                    Kind = StepKind.Read,
                    OnEnter = () => ZoomToBranch(solventId),
                    Text = () => "Vamos praticar! <b>Só aqui no tutorial</b> você vai responder tocando na árvore. No jogo, ela serve para <b>consulta</b>: você lê o caminho e faz o teste na <b>estante</b>.",
                    Targets = () => BranchWithParent(solventId),
                    Placement = BubblePlacement.Bottom,
                    Delay = 0.9f
                });
            }
            steps.Add(new Step
            {
                Kind = StepKind.Choose,
                OnEnter = () => ZoomToBranch(solventId),
                Text = () => last
                    ? $"A amostra {LastResult()}. Siga esse caminho e toque no <b>grupo</b> dela.{TutorialOnlyTag}"
                    : $"A amostra {LastResult()}. Siga esse ramo e toque no <b>próximo teste</b>.{TutorialOnlyTag}",
                WrongText = () => $"Ainda não! A amostra {LastResult()}. Procure essa palavra no caminho e tente de novo.",
                RightText = () => last
                    ? $"Isso mesmo! A amostra é do <b>{answerLabel}</b>."
                    : $"Isso mesmo! O próximo teste é com <b>{answerLabel}</b>.",
                Targets = () => BranchWithParent(solventId),
                Choices = () => BranchNodes(solventId),
                Placement = BubblePlacement.Bottom,
                CorrectChoice = Array.IndexOf(TreeBranches[solventId], answer),
                Delay = 0.9f
            });
            steps.Add(CloseTree(last ? "Grupo encontrado! No jogo, tocar num <b>grupo</b> mostra a descrição dele. Agora feche a árvore." : $"Feche a árvore e vamos testar com <b>{answerLabel}</b>."));
        }

        private void AddHistory(List<Step> steps)
        {
            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => "Toque no <b>Histórico</b> para rever os testes que você já fez.",
                Targets = () => T(historyButton),
                Done = () => HistoryOpen
            });
            steps.Add(new Step
            {
                Kind = StepKind.Read,
                Text = () => "Os resultados ficam gravados aqui, então você não precisa decorar nada.",
                Targets = () => T(historyList),
                Delay = 0.7f,
                HoldAfter = ObserveSeconds
            });
            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => "Pode fechar o histórico.",
                Targets = () => T(historyCloseButton),
                Done = () => !HistoryOpen,
                Placement = BubblePlacement.Bottom,
                Delay = 0.2f
            });
        }

        // 7. Glossário
        private void AddGlossary(List<Step> steps)
        {
            var card = FindGroupCard();
            var pager = card != null ? card.GetComponentInParent<GlossaryPager>(true) : null;
            int page = pager != null ? pager.PageOf(card) : -1;

            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => $"Agora abra o <b>Glossário</b> para ver quais compostos são do <b>grupo {GroupLabel(_group)}</b>.",
                Targets = () => T(glossaryButton),
                Done = () => glossary != null && glossary.IsOpen
            });
            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => "Toque na aba <b>Grupos Solúveis</b>.",
                Targets = () => T(glossaryGroupsTab),
                Done = () => glossary != null && glossary.CurrentTab == glossaryGroupsTabIndex,
                Placement = BubblePlacement.Bottom,
                Delay = 0.7f
            });

            // folheia, uma página por vez, até a página do grupo
            for (int i = 0; page >= 0 && i < pager.PageCount - 1; i++)
            {
                steps.Add(new Step
                {
                    SkipIf = () => pager.CurrentPage == page,
                    Kind = StepKind.Click,
                    OnEnter = () => _pageAtStep = pager.CurrentPage,
                    Text = () => $"O grupo {GroupLabel(_group)} está em outra página. Toque na <b>seta</b> para virar.",
                    Targets = () => T(pager.CurrentPage < page ? pager.NextButtonRect : pager.PreviousButtonRect),
                    Done = () => pager.CurrentPage != _pageAtStep,
                    Padding = TightPadding,
                    Delay = 0.3f
                });
            }

            steps.Add(new Step
            {
                Kind = StepKind.Read,
                Text = () => $"Este é o <b>grupo {GroupLabel(_group)}</b>! Confira os tipos de composto e o <b>exemplo</b>: é assim que você descobre a alternativa certa no quiz.",
                Targets = () => T(card != null ? card : glossaryBook),
                Delay = 0.4f,
                HoldAfter = ObserveSeconds + 1f
            });
            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => "Pronto! Toque no <b>X</b> para fechar o glossário.",
                Targets = () => T(glossaryCloseButton),
                Done = () => glossary == null || !glossary.IsOpen,
                Placement = BubblePlacement.Bottom,
                Delay = 0.2f
            });
        }

        /// <summary>Cartão do grupo no glossário (Card_S1, Card_A2...), mesmo com a página inativa.</summary>
        private RectTransform FindGroupCard()
        {
            if (glossaryBook == null) return null;
            foreach (var rect in glossaryBook.root.GetComponentsInChildren<RectTransform>(true))
                if (rect.name == $"Card_{_group}") return rect;
            return null;
        }

        // 8. Quiz
        private void AddQuiz(List<Step> steps)
        {
            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => "Agora toque em mim, o <b>Molz</b>, para responder ao quiz!",
                Targets = () => T(molz),
                Done = () => QuestionOpen
            });
            steps.Add(new Step
            {
                Kind = StepKind.Click,
                Text = () => $"Qual destes compostos é do grupo {GroupLabel(_group)}? Desta vez eu destaquei a <b>alternativa correta</b>: toque nela!",
                Targets = () => T(CorrectAlternative()),
                Placement = BubblePlacement.Bottom,
                Padding = TightPadding,
                Done = () => VictoryOpen,
                Delay = 0.7f
            });
            steps.Add(new Step
            {
                Kind = StepKind.Click,
                // Na última questão, avançar troca de cena: o progresso já precisa estar salvo.
                OnEnter = TutorialProgress.MarkCompleted,
                Text = () => "Acertou! Toque em <b>Próxima fase</b> para continuar.",
                Targets = () => T(victoryNextButton),
                Placement = BubblePlacement.Bottom,
                Padding = TightPadding,
                Done = () => !VictoryOpen,
                Delay = 0.7f
            });
        }
    }
}
