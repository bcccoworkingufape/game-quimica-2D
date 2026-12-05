using System;
using System.Linq;
using Domain;

internal static class FlowScoringTests
{
    private static readonly ScoringService Rules = new ScoringService();
    private static readonly string[] Groups = { "S1", "S2", "SA", "SB", "A1", "A2", "B", "N1", "N2", "I" };
    private static readonly int[][] Paths = {
        new[] {1,2,3}, new[] {1,2}, new[] {1,2,3}, new[] {1,2,3},
        new[] {1,4,5}, new[] {1,4,5}, new[] {1,4,6}, new[] {1,4,6,7,8},
        new[] {1,4,6,7,8}, new[] {1,4,6,7}
    };
    private static int checks;
    private static void Equal<T>(T expected, T actual, string message)
    {
        checks++;
        if (!Equals(expected, actual)) throw new Exception(message + ": expected " + expected + ", got " + actual);
    }
    private static ScoringRun New(GameMode mode = GameMode.Experimentos)
    {
        var run = new ScoringRun(mode);
        run.SetQuestions(Enumerable.Range(1, 10), Rules);
        for (int id = 1; id <= 10; id++)
            Equal(true, run.ConfigureQuestionFlow(id, id + 100, Groups[id - 1]), "configure independently identified compound");
        return run;
    }
    private static void Route(ScoringRun run, int id)
    {
        foreach (int solvent in Paths[id - 1]) run.RecordSolubilityTest(id, id + 100, solvent);
    }
    private static void Finish(ScoringRun run)
    {
        for (int id = 1; id <= 10; id++) run.RecordAnswer(id, true, Rules);
        Equal(true, run.Complete(Rules), "finish all questions");
    }
    public static int Run()
    {
        checks = 0;
        foreach (var mode in new[] {GameMode.Experimentos, GameMode.Desafio})
        {
            var perfect = New(mode);
            for (int id = 1; id <= 10; id++) Route(perfect, id);
            Finish(perfect);
            Equal(150, perfect.Maximum, "100 quiz plus 50 procedure maximum");
            Equal(150, perfect.RawScore, "perfect raw score");
            Equal(100, perfect.Score, "perfect normalized score");
            Equal(5f, perfect.Stars, "perfect rating");
            Equal(50, perfect.FlowBonus, "equal bonus for paths of different lengths");
            Equal(10, perfect.IdealFlowCount, "all routes ideal");
            Equal(TestFlowStepResult.Ignored, perfect.RecordSolubilityTest(1,101,1), "finished run frozen");

            var guessed = New(mode);
            Finish(guessed);
            Equal(100, guessed.RawScore, "answers still earn ten each");
            Equal(66, guessed.Score, "quiz alone does not earn a perfect score");
            Equal(3f, guessed.Stars, "quiz alone rating");
            Equal(0, guessed.CompletedFlowCount, "skipped routes remain incomplete");

            // Compare every combination of ideal and skipped routes across the phase.
            for (int mask = 0; mask < 1024; mask++)
            {
                var run = New(mode);
                int completed = 0;
                for (int id = 1; id <= 10; id++)
                {
                    if ((mask & (1 << (id - 1))) != 0) { Route(run, id); completed++; }
                    run.RecordAnswer(id, true, Rules);
                }
                run.Complete(Rules);
                Equal(completed * 5, run.FlowBonus, "only completed paths earn the fixed bonus");
                Equal((100 + 5 * completed) * 100 / 150, run.Score, "path length never changes phase weighting");
                Equal(completed, run.IdealFlowCount, "exact ideal route count");
            }
        }

        var recovery = New();
        Equal(TestFlowStepResult.Deviation, recovery.RecordSolubilityTest(1,101,3), "out of order test penalized");
        Equal(0, recovery.Score, "display lower bound");
        Route(recovery,1);
        Equal(5, recovery.FlowBonus, "can recover and finish procedure");
        Equal(2, recovery.FlowPenaltyTotal, "early penalty retained");
        Equal(0, recovery.IdealFlowCount, "recovered route is not ideal");
        Equal(1, recovery.CompletedFlowCount, "recovered route is complete");
        Equal(TestFlowStepResult.Deviation, recovery.RecordSolubilityTest(1,101,3), "repeat endpoint penalized");
        Equal(5, recovery.FlowBonus, "repeat endpoint cannot farm points");
        Equal(4, recovery.FlowPenaltyTotal, "each performed deviation costs two");
        Equal(0, recovery.LivesLost, "test deviations do not remove lives");
        Equal(0, recovery.Errors, "test deviations do not change quiz error streak");

        var frozen = New();
        frozen.RecordSolubilityTest(1,101,1);
        Equal(false, frozen.ConfigureQuestionFlow(1,101,"S1"), "reload cannot reset route");
        frozen.RecordSolubilityTest(1,101,2);
        frozen.RecordSolubilityTest(1,101,3);
        Equal(5, frozen.FlowBonus, "restored question retains progress");
        frozen.RecordAnswer(1,false,Rules);
        Equal(TestFlowStepResult.Ignored, frozen.RecordSolubilityTest(1,101,8), "first quiz attempt freezes procedure");
        frozen.RecordAnswer(1,true,Rules);
        Equal(0, frozen.QuestionPointsEarned, "retry still has no answer points");
        Equal(5, frozen.FlowBonus, "independent procedure work preserved");
        Equal(5, frozen.ErrorPenaltyTotal, "quiz penalty preserved");
        frozen.RecordAnswer(2,false,Rules);
        Equal(TestFlowStepResult.Ignored, frozen.RecordSolubilityTest(2,102,1), "cannot earn procedure points after guessing");
        Equal(5, frozen.FlowBonus, "closed question cannot earn a new bonus");

        var invalid = New();
        Equal(TestFlowStepResult.Ignored, invalid.RecordSolubilityTest(1,1,1), "question id is not compound id");
        Equal(TestFlowStepResult.Ignored, invalid.RecordSolubilityTest(99,101,1), "unknown question ignored");
        Equal(TestFlowStepResult.Ignored, invalid.RecordSolubilityTest(1,101,999), "invalid solvent ignored");
        Equal(0, invalid.FlowDeviationCount, "invalid input cannot penalize");
        Equal(false, invalid.ConfigureQuestionFlow(99,199,"S1"), "unknown question cannot inflate maximum");
        var unknown = new ScoringRun(GameMode.Experimentos);
        unknown.SetQuestions(new[] {1},Rules);
        Equal(false, unknown.ConfigureQuestionFlow(1,101,"UNKNOWN"), "unassessable path not configured");
        Equal(10, unknown.Maximum, "unknown path has no unattainable bonus");
        Equal(TestFlowStepResult.Ignored,unknown.RecordSolubilityTest(1,101,1),"unknown path not penalized");

        var failed = New();
        failed.RecordLifeLost(0);
        Equal(TestFlowStepResult.Ignored,failed.RecordSolubilityTest(1,101,1),"failed run rejects tests");
        Equal(false, failed.Complete(Rules), "failed run never ranked");

        var study = New(GameMode.Estudo_Livre);
        study.RecordSolubilityTest(1,101,8);
        for (int id=1;id<=10;id++) Route(study,id);
        Finish(study);
        Equal(0,study.Score,"study has no points");
        Equal(0,study.FlowBonus,"study has no monetary bonus");
        Equal(0,study.FlowPenaltyTotal,"study has no monetary penalty");
        Equal(0f,study.Stars,"study has no classification");
        Equal(9,study.IdealFlowCount,"study still receives procedural feedback");

        var early = New();
        var late = New();
        early.RecordSolubilityTest(1,101,8);
        for(int id=1;id<=10;id++) { Route(early,id); Route(late,id); }
        late.RecordSolubilityTest(10,110,8);
        Finish(early); Finish(late);
        Equal(early.RawScore,late.RawScore,"deviation cost independent of phase order");
        Equal(148,early.RawScore,"one deviation costs exactly two raw points");
        Equal(98,early.Score,"one deviation remains visible after normalization");
        Equal(4.5f,early.Stars,"one deviation leaves room for improvement");

        var many = New();
        for(int i=0;i<200;i++) many.RecordSolubilityTest(1,101,8);
        for(int id=1;id<=10;id++) Route(many,id);
        Finish(many);
        Equal(0,many.Score,"no negative displayed score");
        Equal(1f,many.Stars,"completed phase retains minimum one star");
        return checks;
    }
}
