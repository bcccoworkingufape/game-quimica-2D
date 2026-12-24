using System;
using System.Collections.Generic;

namespace Domain
{
    /// <summary>The result of one successfully performed laboratory test.</summary>
    public enum TestFlowStepResult
    {
        Ignored,
        CorrectStep,
        Completed,
        Deviation
    }

    /// <summary>
    /// Tracks the ordered tests on the decision tree for one unknown compound.
    /// A deviation keeps the expected step in place, so the player can resume
    /// the route without earning the same step twice.
    /// </summary>
    public sealed class SolubilityTestFlow
    {
        private readonly int[] _solventIds;

        public int CorrectSteps { get; private set; }
        public int TotalSteps => _solventIds.Length;
        /// <summary>Solvent IDs of the ideal route, in order.</summary>
        public IReadOnlyList<int> SolventPath => _solventIds;
        public int Deviations { get; private set; }
        public bool IsComplete => CorrectSteps == TotalSteps;
        public bool IsIdeal => IsComplete && Deviations == 0;

        private SolubilityTestFlow(int[] solventIds)
        {
            _solventIds = (int[])solventIds.Clone();
        }

        /// <summary>
        /// Solvent IDs follow SolventsData.json: water 1, ether 2, litmus 3,
        /// NaOH 4, NaHCO3 5, HCl 6, H2SO4 7 and H3PO4 8.
        /// Unknown groups have no assessable route and must not be penalized.
        /// </summary>
        public static bool TryCreate(string group, out SolubilityTestFlow flow)
        {
            flow = null;
            if (string.IsNullOrWhiteSpace(group)) return false;

            string normalized = group.Trim().ToUpperInvariant()
                .Replace('\u2081', '1').Replace('\u2082', '2')
                .Replace('\u2090', 'A').Replace('\u1D66', 'B');

            int[] path;
            switch (normalized)
            {
                case "S1":
                case "SA":
                case "SB":
                    path = new[] { 1, 2, 3 };
                    break;
                case "S2":
                    path = new[] { 1, 2 };
                    break;
                case "A1":
                case "A2":
                    path = new[] { 1, 4, 5 };
                    break;
                case "B":
                    path = new[] { 1, 4, 6 };
                    break;
                case "I":
                    path = new[] { 1, 4, 6, 7 };
                    break;
                case "N1":
                case "N2":
                    path = new[] { 1, 4, 6, 7, 8 };
                    break;
                default:
                    return false;
            }

            flow = new SolubilityTestFlow(path);
            return true;
        }

        /// <summary>True when this solvent is a route step the player already performed.</summary>
        public bool IsStepDone(int solventId)
        {
            for (int i = 0; i < CorrectSteps; i++)
                if (_solventIds[i] == solventId) return true;
            return false;
        }

        public TestFlowStepResult RecordTest(int solventId)
        {
            if (solventId < 1 || solventId > 8) return TestFlowStepResult.Ignored;

            if (IsComplete || solventId != _solventIds[CorrectSteps])
            {
                Deviations++;
                return TestFlowStepResult.Deviation;
            }

            CorrectSteps++;
            return IsComplete ? TestFlowStepResult.Completed : TestFlowStepResult.CorrectStep;
        }
    }
}
