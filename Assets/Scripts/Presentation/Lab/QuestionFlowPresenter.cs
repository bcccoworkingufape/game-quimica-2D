using System.Collections.Generic;
using UnityEngine;
using Domain;
using Data;
using Core;
using LabScripts;
using Core.Audio;


namespace Presentation.Lab
{
    public class QuestionFlowPresenter : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private LabUIController uiController;
        [SerializeField] private MixingRoundController mixingRoundController;

        private GameManager _gm;
        private IHistoryService _historyService;
        private IScoringService _scoringService;

        private readonly List<Question> _allQuestions = new List<Question>();
        private Question _currentQuestion;

        // Alternativas já erradas em cada questão do run (id da questão -> índices)
        private readonly Dictionary<int, HashSet<int>> _wrongAlternatives = new Dictionary<int, HashSet<int>>();

        private void Awake()
        {
            if (uiController == null) uiController = FindAnyObjectByType<LabUIController>();
            if (mixingRoundController == null) mixingRoundController = FindAnyObjectByType<MixingRoundController>();
        }

        private void Start()
        {
            _scoringService = ServiceLocator.Resolve<IScoringService>();
            if (_scoringService == null)
            {
                Debug.LogError("[QuestionFlowPresenter] IScoringService não resolvido. Verifique o Bootstrapper.");
                return;
            }

            _historyService = ServiceLocator.Resolve<IHistoryService>();
            if (_historyService == null)
                Debug.LogWarning("[QuestionFlowPresenter] IHistoryService não resolvido (histórico não será limpo).");

            _gm = GameManager.Instance;

            LoadQuestions();

            _gm?.ConfigureScoring(_allQuestions);

            // informa pro GameManager o total de questões do run
            _gm?.SetTotalQuestions(_allQuestions.Count);

            // restaura a questão ativa se existir (para Restart funcionar)
            PrepareOrRestoreActiveQuestion();
        }

        private void LoadQuestions()
        {
            _allQuestions.Clear();

            var repo = ServiceLocator.Resolve<IQuestionRepository>();
            if (repo == null)
            {
                Debug.LogError("[QuestionFlowPresenter] IQuestionRepository não resolvido. Verifique o Bootstrapper.");
                return;
            }

            foreach (var q in repo.ListAll())
                _allQuestions.Add(q);
        }

        private void PrepareOrRestoreActiveQuestion()
        {
            if (_gm != null && _gm.ActiveQuestionId > 0)
            {
                _currentQuestion = _allQuestions.Find(q => q.Id == _gm.ActiveQuestionId);
                if (_currentQuestion != null)
                {
                    mixingRoundController?.SetCurrentCompound(_currentQuestion.CompoundId);
                    return;
                }
            }

            SelectNewQuestion();
        }

        private List<Question> GetAvailableQuestions()
        {
            var list = new List<Question>();
            foreach (var q in _allQuestions)
            {
                if (_gm != null && _gm.IsQuestionCompleted(q.Id))
                    continue;
                list.Add(q);
            }
            return list;
        }

        private void SelectNewQuestion()
        {
            var available = GetAvailableQuestions();
            if (available.Count == 0)
            {
                Debug.Log("[QuestionFlowPresenter] Você respondeu todas as perguntas!");
                _currentQuestion = null;
                return;
            }

            _currentQuestion = available[Random.Range(0, available.Count)];
            _gm?.SetActiveQuestion(_currentQuestion.Id);

            mixingRoundController?.SetCurrentCompound(_currentQuestion.CompoundId);
            Debug.Log("A questão atual é a de id: " + _currentQuestion.Id);
        }

        /// <summary>
        /// Troca a questão atual pela do grupo pedido (usado pelo tutorial, para ter uma rota fixa e curta).
        /// A questão sorteada volta para a lista e aparece depois. Não troca se a questão pedida já foi
        /// concluída ou se o jogador já fez testes na amostra atual, para não perder o progresso dele.
        /// </summary>
        public bool TryUseQuestionOfGroup(string group)
        {
            if (_gm == null || _currentQuestion == null || _gm.ActiveQuestionAnsweredCorrect) return false;
            if (_historyService == null || _historyService.GetAll().Count > 0) return false;

            var compounds = ServiceLocator.Resolve<ICompoundRepository>();
            var question = GetAvailableQuestions().Find(q => compounds?.GetById(q.CompoundId)?.Group == group);
            if (question == null) return false;

            _currentQuestion = question;
            _gm.SetActiveQuestion(question.Id);
            mixingRoundController?.SetCurrentCompound(question.CompoundId);
            return true;
        }

        public void ShowQuestionForCurrentCompound()
        {
            if (_currentQuestion == null)
                PrepareOrRestoreActiveQuestion();

            if (_currentQuestion == null)
                return;

            // Numeração incremental para o jogador (1, 2, 3...), independente do id no JSON.
            int displayNumber = (_gm != null ? _gm.CompletedQuestionsCount : 0) + 1;
            if (uiController != null && uiController.questionPanelTitle != null)
                uiController.questionPanelTitle.text = $"Questão {displayNumber}";
            _wrongAlternatives.TryGetValue(_currentQuestion.Id, out var eliminated);
            uiController?.SetupQuestionPanel(_currentQuestion, eliminated);
            uiController?.ShowQuestionPanel();
        }

        /// <summary>Índice da alternativa correta da questão atual (-1 se não houver). Usado pelo tutorial.</summary>
        public int GetCorrectAlternativeIndex()
        {
            if (_currentQuestion == null) return -1;
            for (int i = 0; i < _currentQuestion.Alternatives.Count; i++)
                if (_currentQuestion.Alternatives[i] == _currentQuestion.CorrectAnswer) return i;
            return -1;
        }

        public void OnAnswerSelected(int optionIndex)
        {
            if (_currentQuestion == null) return;
            if (optionIndex < 0 || optionIndex >= _currentQuestion.Alternatives.Count) return;
            if (_wrongAlternatives.TryGetValue(_currentQuestion.Id, out var wrong) && wrong.Contains(optionIndex)) return;

            string selectedAnswer = _currentQuestion.Alternatives[optionIndex];

            if (_gm == null) return;
            var result = _gm.SubmitAnswer(_currentQuestion, selectedAnswer);
            if (!result.Accepted) return;

            if (result.IsCorrect)
            {
                SfxManager.Instance?.PlayCorrect();
                uiController?.HideQuestionPanel();
                uiController?.ShowQuestionVictoryPanel(_currentQuestion.CorrectAnswer);
            }
            else
            {
                if (wrong == null) _wrongAlternatives[_currentQuestion.Id] = wrong = new HashSet<int>();
                wrong.Add(optionIndex);

                SfxManager.Instance?.PlayWrong();
                uiController?.ShowWrongAnswer(_currentQuestion, optionIndex, wrong);
            }
        }

        /// <summary>
        /// Chamado no "Próxima fase": aqui sim remove do run e sorteia a próxima
        /// </summary>
        public void PrepareNextCompound(bool forceNew = true)
        {
            if (_gm == null || !_gm.ActiveQuestionAnsweredCorrect) return;
            _gm.CommitActiveQuestionAsCompleted();
            if (_gm.RunScore != null && _gm.RunScore.Completed) return;

            // se zerou o game, o GameManager já troca de cena
            _historyService?.Clear();
            mixingRoundController?.ResetRoundState();

            SelectNewQuestion();
        }
    }
}
