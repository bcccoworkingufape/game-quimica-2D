using System;
using Domain;

internal static class TestFlowTests
{
    private static int checks;

    // Independent expectations transcribed from the decision tree in the lab.
    private static readonly string[] Groups =
        { "S1", "S2", "SA", "SB", "A1", "A2", "B", "N1", "N2", "I" };
    private static readonly int[][] Paths =
    {
        new[] { 1, 2, 3 }, new[] { 1, 2 }, new[] { 1, 2, 3 }, new[] { 1, 2, 3 },
        new[] { 1, 4, 5 }, new[] { 1, 4, 5 }, new[] { 1, 4, 6 },
        new[] { 1, 4, 6, 7, 8 }, new[] { 1, 4, 6, 7, 8 }, new[] { 1, 4, 6, 7 }
    };

    private static void Equal<T>(T expected, T actual, string message)
    {
        checks++;
        if (!Equals(expected, actual))
            throw new Exception("Test flow: " + message + ": expected " + expected + ", got " + actual);
    }

    private static SolubilityTestFlow New(string group)
    {
        SolubilityTestFlow flow;
        Equal(true, SolubilityTestFlow.TryCreate(group, out flow), "known group has a route");
        if (flow == null) throw new Exception("Test flow: known group produced null");
        return flow;
    }

    public static int Run()
    {
        checks = 0;
        CheckUnknownGroups();
        CheckNormalization();
        CheckIndependentInstances();

        for (int group = 0; group < Groups.Length; group++)
        {
            CheckPerfectRoute(Groups[group], Paths[group]);
            CheckEveryChoiceAtEveryStep(Groups[group], Paths[group]);
            CheckInvalidTests(Groups[group], Paths[group]);
            CheckRecoveryAndRepeats(Groups[group], Paths[group]);
        }

        // All 40,320 permutations of the eight different tests, for all groups.
        // The valid prefix must remain ordered even if later tests occurred early.
        CheckPermutations(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, 0);
        return checks;
    }

    private static void CheckUnknownGroups()
    {
        foreach (string group in new[] { null, "", "   ", "S3", "N3", "X", "A", "S 1", "<sub>N1</sub>" })
        {
            SolubilityTestFlow flow;
            Equal(false, SolubilityTestFlow.TryCreate(group, out flow), "unknown group is not assessable");
            Equal<SolubilityTestFlow>(null, flow, "unknown group returns null");
        }
    }

    private static void CheckNormalization()
    {
        string[] aliases = { " s1 ", "s\u2082", "sa", "s\u2090", "s\u1D66", "a\u2081", " A\u2082 ", " b ", "n\u2081", "N\u2082", " i " };
        int[] expectedGroup = { 0, 1, 2, 2, 3, 4, 5, 6, 7, 8, 9 };
        for (int i = 0; i < aliases.Length; i++) CheckPerfectRoute(aliases[i], Paths[expectedGroup[i]]);
    }

    private static void CheckIndependentInstances()
    {
        var first = New("N1");
        var second = New("N1");
        first.RecordTest(1);
        first.RecordTest(8);
        Equal(0, second.CorrectSteps, "instances do not share progress");
        Equal(0, second.Deviations, "instances do not share deviations");
        Equal(5, second.TotalSteps, "instances retain the original route");
    }

    private static void CheckPerfectRoute(string group, int[] path)
    {
        var flow = New(group);
        Equal(path.Length, flow.TotalSteps, "expected route length");
        Equal(0, flow.CorrectSteps, "new route has no progress");
        Equal(false, flow.IsComplete, "new route is incomplete");
        Equal(false, flow.IsIdeal, "untested route is not ideal");
        for (int i = 0; i < path.Length; i++)
        {
            Equal(i == path.Length - 1 ? TestFlowStepResult.Completed : TestFlowStepResult.CorrectStep,
                flow.RecordTest(path[i]), "ordered test accepted");
            Equal(i + 1, flow.CorrectSteps, "one step per test");
        }
        Equal(0, flow.Deviations, "perfect route has no deviations");
        Equal(true, flow.IsComplete, "perfect route complete");
        Equal(true, flow.IsIdeal, "perfect route ideal");
    }

    private static void CheckEveryChoiceAtEveryStep(string group, int[] path)
    {
        for (int step = 0; step <= path.Length; step++)
        {
            for (int solvent = 1; solvent <= 8; solvent++)
            {
                var flow = New(group);
                for (int previous = 0; previous < step; previous++) flow.RecordTest(path[previous]);

                bool expected = step < path.Length && solvent == path[step];
                var expectedResult = !expected ? TestFlowStepResult.Deviation
                    : step + 1 == path.Length ? TestFlowStepResult.Completed : TestFlowStepResult.CorrectStep;
                Equal(expectedResult, flow.RecordTest(solvent), "each solvent at each step");
                Equal(expected ? step + 1 : step, flow.CorrectSteps, "deviations never skip a step");
                Equal(expected ? 0 : 1, flow.Deviations, "exactly one deviation per performed wrong test");
                Equal(flow.CorrectSteps == path.Length && expected, flow.IsIdeal, "additional tests remove ideal status");
            }
        }
    }

    private static void CheckInvalidTests(string group, int[] path)
    {
        var flow = New(group);
        foreach (int id in new[] { int.MinValue, -1, 0, 9, int.MaxValue })
        {
            Equal(TestFlowStepResult.Ignored, flow.RecordTest(id), "invalid ID ignored");
            Equal(0, flow.CorrectSteps, "invalid ID cannot advance");
            Equal(0, flow.Deviations, "invalid ID cannot penalize");
        }
        foreach (int id in path) flow.RecordTest(id);
        Equal(TestFlowStepResult.Ignored, flow.RecordTest(0), "invalid ID after completion ignored");
        Equal(true, flow.IsIdeal, "invalid callback does not spoil an ideal route");
    }

    private static void CheckRecoveryAndRepeats(string group, int[] path)
    {
        var flow = New(group);
        Equal(TestFlowStepResult.Deviation, flow.RecordTest(path[1]), "future test cannot be done before water");
        Equal(TestFlowStepResult.CorrectStep, flow.RecordTest(1), "resume with water");
        Equal(TestFlowStepResult.Deviation, flow.RecordTest(1), "repeated water is a deviation");
        for (int step = 1; step < path.Length; step++) flow.RecordTest(path[step]);
        Equal(true, flow.IsComplete, "correct route can finish after deviations");
        Equal(false, flow.IsIdeal, "recovery does not erase deviations");
        Equal(2, flow.Deviations, "both deviations retained");
        Equal(TestFlowStepResult.Deviation, flow.RecordTest(path[path.Length - 1]), "repeat after endpoint is a deviation");
        Equal(path.Length, flow.CorrectSteps, "endpoint cannot award progress twice");
        Equal(3, flow.Deviations, "post-endpoint deviation counted");
    }

    private static void CheckPermutations(int[] permutation, int position)
    {
        if (position == permutation.Length)
        {
            for (int group = 0; group < Groups.Length; group++)
            {
                var flow = New(Groups[group]);
                var path = Paths[group];
                int prefix = 0;
                // With distinct tests, the attainable prefix ends at the first
                // route step whose position does not follow the previous step.
                int previousPosition = -1;
                foreach (int expected in path)
                {
                    int actualPosition = Array.IndexOf(permutation, expected);
                    if (actualPosition <= previousPosition) break;
                    prefix++;
                    previousPosition = actualPosition;
                }

                int completedEvents = 0;
                foreach (int id in permutation)
                    if (flow.RecordTest(id) == TestFlowStepResult.Completed) completedEvents++;
                Equal(prefix, flow.CorrectSteps, "permutation preserves the ordered route prefix");
                Equal(permutation.Length - prefix, flow.Deviations, "all other permutation tests are deviations");
                Equal(prefix == path.Length, flow.IsComplete, "permutation reaches only its legitimate endpoint");
                Equal(prefix == path.Length ? 1 : 0, completedEvents, "completion reported at most once");
                Equal(false, flow.IsIdeal, "all eight tests include deviations for every current group");
            }
            return;
        }

        for (int next = position; next < permutation.Length; next++)
        {
            int saved = permutation[position];
            permutation[position] = permutation[next];
            permutation[next] = saved;
            CheckPermutations(permutation, position + 1);
            saved = permutation[position];
            permutation[position] = permutation[next];
            permutation[next] = saved;
        }
    }
}
