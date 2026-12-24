using System.Collections.Generic;
using System.Linq;
namespace Domain
{
    /// <summary>A phase is the complete question set. Owned by GameManager across scene reloads.</summary>
    public sealed class ScoringRun
    {
        private readonly HashSet<int> _questions = new HashSet<int>();
        private readonly HashSet<int> _attempted = new HashSet<int>();
        private readonly HashSet<int> _solved = new HashSet<int>();
        private readonly Dictionary<int, SolubilityTestFlow> _testFlows = new Dictionary<int, SolubilityTestFlow>();
        private readonly Dictionary<int, int> _flowCompoundIds = new Dictionary<int, int>();
        private int _questionMaximum;
        public GameMode Mode { get; }
        public bool UsesScoring => GameModeRulesFactory.For(Mode).UsesScoring;
        private int _balance;
        public int RawScore => System.Math.Max(0, System.Math.Min(Maximum, _balance));
        // Normalize only for display/classification. Keep negative balances so an
        // early deviation has the same cost as a late one, with no rounding per test.
        public int Score => Maximum > 0 ? (int)((long)RawScore * ScoringService.MaximumScore / Maximum) : 0;
        public int CorrectAnswers => _solved.Count;
        public bool Failed { get; private set; }
        public int Errors { get; private set; }
        public int ConsecutiveErrors { get; private set; }
        public int ConsecutiveCorrectAnswers { get; private set; }
        public int LivesLost { get; private set; }
        public int FirstAttemptCorrect { get; private set; }
        public int StreakBonus { get; private set; }
        public int ErrorPenaltyTotal { get; private set; }
        public int QuestionPointsEarned { get; private set; }
        public int Bonus { get; private set; }
        public int FlowBonus { get; private set; }
        public int FlowPenaltyTotal { get; private set; }
        public int FlowDeviationCount => _testFlows.Values.Sum(flow => flow.Deviations);
        public int CompletedFlowCount => _testFlows.Values.Count(flow => flow.IsComplete);
        public int IdealFlowCount => _testFlows.Values.Count(flow => flow.IsIdeal);
        public int FlowQuestionCount => _testFlows.Count;
        public int TotalBonus => StreakBonus + Bonus + FlowBonus;
        public float Stars { get; private set; }
        public int Maximum => _questionMaximum + _testFlows.Count * ScoringService.PointsPerCompletedTestFlow;
        public bool Completed { get; private set; }
        public string PhaseId => string.Join("-", _questions.OrderBy(id => id));

        public ScoringRun(GameMode mode) { Mode = mode; }
        public void SetQuestions(IEnumerable<int> ids, IScoringService scoring)
        {
            if (_questions.Count > 0) return;
            foreach (int id in ids) if (id > 0) _questions.Add(id);
            _questionMaximum = scoring.MaximumPoints(_questions);
        }

        public bool ConfigureQuestionFlow(int questionId, int compoundId, string group)
        {
            if (Completed || Failed || compoundId <= 0 || !_questions.Contains(questionId) ||
                _attempted.Contains(questionId) || _testFlows.ContainsKey(questionId)) return false;
            if (!SolubilityTestFlow.TryCreate(group, out var flow)) return false;
            _testFlows.Add(questionId, flow);
            _flowCompoundIds.Add(questionId, compoundId);
            return true;
        }

        /// <summary>
        /// Only successful experiments before the first quiz answer are assessed.
        /// The state belongs to the run, so reopening the scene cannot erase a
        /// deviation or grant the completion bonus again.
        /// </summary>
        public TestFlowStepResult RecordSolubilityTest(int questionId, int compoundId, int solventId)
        {
            if (Completed || Failed || _attempted.Contains(questionId) ||
                !_testFlows.TryGetValue(questionId, out var flow) ||
                _flowCompoundIds[questionId] != compoundId) return TestFlowStepResult.Ignored;

            var result = flow.RecordTest(solventId);
            if (!UsesScoring) return result;

            if (result == TestFlowStepResult.Completed)
            {
                FlowBonus += ScoringService.PointsPerCompletedTestFlow;
                _balance += ScoringService.PointsPerCompletedTestFlow;
            }
            else if (result == TestFlowStepResult.Deviation)
            {
                FlowPenaltyTotal += ScoringService.PointsLostPerTestDeviation;
                _balance -= ScoringService.PointsLostPerTestDeviation;
            }
            return result;
        }
        /// <summary>True when the solvent is a route step already performed for this question.</summary>
        public bool IsTestStepDone(int questionId, int solventId) =>
            _testFlows.TryGetValue(questionId, out var flow) && flow.IsStepDone(solventId);

        public bool RecordAnswer(int questionId, bool correct, IScoringService scoring)
        {
            if (Completed || Failed || !_questions.Contains(questionId) || _solved.Contains(questionId)) return false;
            bool first = _attempted.Add(questionId);
            if (correct)
            {
                _solved.Add(questionId);
                ConsecutiveErrors = 0;
                if (first)
                {
                    FirstAttemptCorrect++;
                    ConsecutiveCorrectAnswers++;
                    if (UsesScoring)
                    {
                        QuestionPointsEarned += scoring.QuestionValue(questionId);
                        StreakBonus += scoring.CorrectStreakBonus(ConsecutiveCorrectAnswers);
                    }
                }
                else
                {
                    // Uma questão corrigida permite avançar, mas não reativa a
                    // sequência: só acertos de primeira tentativa a constroem.
                    ConsecutiveCorrectAnswers = 0;
                }
            }
            else
            {
                Errors++;
                ConsecutiveErrors++;
                ConsecutiveCorrectAnswers = 0;
                if (UsesScoring)
                    ErrorPenaltyTotal += scoring.ErrorPenalty() * ConsecutiveErrors;
            }
            if (UsesScoring)
                _balance += correct
                    ? scoring.ComputePoints(questionId, true, first, first ? ConsecutiveCorrectAnswers : 0)
                    : -scoring.ErrorPenalty() * ConsecutiveErrors;
            return true;
        }
        public void RecordLifeLost(int remainingLives)
        {
            if (Completed || Failed) return;
            LivesLost++;
            if (remainingLives <= 0) Failed = true;
        }
        public bool Complete(IScoringService scoring)
        {
            if (Completed || Failed || _questions.Count == 0 || _solved.Count != _questions.Count) return false;
            Bonus = 0;
            Completed = true;
            Stars = UsesScoring ? scoring.CalculateStars(Score, true) : 0;
            return true;
        }
    }
}

