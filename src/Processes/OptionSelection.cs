// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2026 SOSIEL Inc. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

using SOSIEL.Entities;
using SOSIEL.Enums;
using SOSIEL.Helpers;
using SOSIEL.Randoms;

namespace SOSIEL.Processes
{
    /// <summary>
    /// Selects decision options when credit sharing, accepting good enough options or exploration is on.
    /// Satisficing and counterfactual thinking use it, so that both follow the same rule.
    /// </summary>
    internal static class OptionSelection
    {
        /// <summary>
        /// Selects one of the matching decision options, or null if the goal requires no decision.
        /// </summary>
        /// <param name="lastOption">Decision option used in the prior iteration, if any.</param>
        /// <param name="expectedFromOthers">What the agent's other decisions are expected to add.</param>
        public static DecisionOption Select(IAgent agent, GoalState goalState, DecisionOption[] matched,
            DecisionOption lastOption, double expectedFromOthers)
        {
            var settings = agent.Archetype.CognitiveSettings;
            var influences = agent.AnticipationInfluence;
            if (!IsDecisionRequired(goalState.Goal, goalState.Value, goalState.FocalValue)) return null;

            DecisionOption selected = null;
            if (settings.AcceptGoodEnough)
            {
                selected = matched.Where(o => o == lastOption)
                    .Concat(matched.Where(o => o != lastOption).Randomize())
                    .FirstOrDefault(o => IsGoodEnough(goalState, influences[o][goalState.Goal] + expectedFromOthers,
                        goalState.Value, goalState.FocalValue));
            }

            if (selected == null)
            {
                selected = FindBest(goalState.Goal, matched, influences, expectedFromOthers,
                    goalState.Value, goalState.FocalValue).ChooseRandomElement();
            }

            if (settings.ExplorationProbability > 0
                && LinearUniformRandom.Instance.NextDouble() < settings.ExplorationProbability)
            {
                var others = matched.Where(o => o != selected && !o.IsCollectiveAction).ToList();
                if (others.Count > 0) selected = others.ChooseRandomElement();
            }

            return selected;
        }

        /// <summary>
        /// Checks if the agent would have selected another option in the prior iteration, knowing what it knows now.
        /// </summary>
        public static bool IsAnotherPreferred(IAgent agent, GoalState goalState, DecisionOption[] matched,
            Dictionary<DecisionOption, Dictionary<Goal, double>> influences,
            DecisionOption activated, double expectedFromOthers)
        {
            var goal = goalState.Goal;
            if (!IsDecisionRequired(goal, goalState.PriorValue, goalState.PriorFocalValue)) return false;

            if (agent.Archetype.CognitiveSettings.AcceptGoodEnough
                && matched.Any(o => o != activated && IsGoodEnough(goalState, influences[o][goal] + expectedFromOthers,
                    goalState.PriorValue, goalState.PriorFocalValue)))
            {
                return true;
            }

            return FindBest(goal, matched, influences, expectedFromOthers,
                goalState.PriorValue, goalState.PriorFocalValue).Any(o => o != activated);
        }

        /// <summary>
        /// Checks if the option activated in the prior iteration is still good enough.
        /// </summary>
        public static bool IsContent(IAgent agent, GoalState goalState,
            Dictionary<DecisionOption, Dictionary<Goal, double>> influences,
            DecisionOption activated, double expectedFromOthers)
        {
            Dictionary<Goal, double> influence;
            return agent.Archetype.CognitiveSettings.AcceptGoodEnough
                && activated != null
                && influences.TryGetValue(activated, out influence)
                && IsGoodEnough(goalState, influence[goalState.Goal] + expectedFromOthers,
                    goalState.PriorValue, goalState.PriorFocalValue);
        }

        /// <summary>
        /// Moves the running average of results that defines "good enough" toward the latest result.
        /// </summary>
        public static void UpdateAspiration(GoalState goalState, double rate)
        {
            var result = goalState.Goal.Tendency == GoalTendency.MaintainAtValue
                ? Math.Abs(goalState.Value - goalState.FocalValue)
                : goalState.AnticipatedInfluenceValue;
            goalState.Aspiration = goalState.Aspiration.HasValue
                ? (1 - rate) * goalState.Aspiration.Value + rate * result
                : result;
        }

        private static bool IsGoodEnough(GoalState goalState, double expectedResult, double value, double focalValue)
        {
            var goal = goalState.Goal;
            var tolerance = 1e-9 * Math.Max(1, Math.Abs(focalValue));
            var expectedValue = goal.IsCumulative ? value + expectedResult : expectedResult;
            switch (goal.Tendency)
            {
                case GoalTendency.EqualToOrAboveFocalValue:
                    return expectedValue >= focalValue - tolerance;
                case GoalTendency.Maximize:
                    return goalState.Aspiration.HasValue && expectedResult >= goalState.Aspiration - tolerance;
                case GoalTendency.Minimize:
                    return goalState.Aspiration.HasValue && expectedResult <= goalState.Aspiration + tolerance;
                case GoalTendency.MaintainAtValue:
                    return Math.Abs(expectedValue - focalValue) <= (goalState.Aspiration ?? 0) + tolerance;
                default:
                    throw new Exception("Unsupported goal tendency");
            }
        }

        private static bool IsDecisionRequired(Goal goal, double value, double focalValue)
        {
            return !HasFocalValue(goal) || VolatileProcess.IsDecisionRequired(goal, value, focalValue);
        }

        private static bool HasFocalValue(Goal goal)
        {
            return goal.Tendency == GoalTendency.EqualToOrAboveFocalValue
                || goal.Tendency == GoalTendency.MaintainAtValue;
        }

        private static DecisionOption[] FindBest(Goal goal, DecisionOption[] matched,
            Dictionary<DecisionOption, Dictionary<Goal, double>> influences, double expectedFromOthers,
            double value, double focalValue)
        {
            if (HasFocalValue(goal))
            {
                return goal.IsCumulative
                    ? VolatileProcess.SelectBestForFocalValue(
                        matched, influences, goal, value + expectedFromOthers, focalValue)
                    : VolatileProcess.SelectBestForFocalValue(
                        matched, influences, goal, value, focalValue - expectedFromOthers);
            }

            // other decisions add the same to all options, so they don't affect the order
            var groups = matched.GroupBy(o => influences[o][goal]);
            return (goal.Tendency == GoalTendency.Maximize
                ? groups.OrderByDescending(g => g.Key) : groups.OrderBy(g => g.Key)).First().ToArray();
        }
    }
}
