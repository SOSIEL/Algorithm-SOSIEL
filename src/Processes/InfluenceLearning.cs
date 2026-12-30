// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2026 SOSIEL Inc. All rights reserved.

using System.Collections.Generic;
using System.Linq;

using SOSIEL.Entities;

namespace SOSIEL.Processes
{
    /// <summary>
    /// Updates anticipated influences when gradual learning or credit sharing is on. Part of anticipatory learning.
    /// </summary>
    internal static class InfluenceLearning
    {
        /// <summary>
        /// Updates influences on the goal of the decision options activated in the prior iteration.
        /// </summary>
        /// <param name="result">Change of the goal value for cumulative goals, and the goal value for all others.</param>
        public static void Update(IAgent agent, Goal goal, double result, AgentState priorState)
        {
            var settings = agent.Archetype.CognitiveSettings;
            // an option activated in several data sets counts once for each of them
            var used = priorState.DecisionOptionHistories.SelectMany(h => h.Value.Activated)
                .Where(o => !settings.ShareCredit || IsAssociated(o.ParentLayer, goal))
                .GroupBy(o => o)
                .Select(g => new
                {
                    Option = g.Key,
                    Count = (double)g.Count(),
                    // the agent could have lost this decision option after it was activated
                    Influence = FindInfluence(agent.AnticipationInfluence, g.Key, goal)
                        ?? FindInfluence(priorState.AnticipatedInfluences, g.Key, goal) ?? 0
                })
                .ToArray();

            var surprise = result - used.Sum(u => u.Count * u.Influence);
            var squares = used.Sum(u => u.Count * u.Count);

            foreach (var item in used)
            {
                Dictionary<Goal, double> influence;
                if (!agent.AnticipationInfluence.TryGetValue(item.Option, out influence)) continue;

                var target = settings.ShareCredit
                    ? item.Influence + surprise * item.Count / squares
                    : result;
                // influences of new options are guesses, so the first own result replaces them
                var rate = priorState.TestedDecisionOptions.Contains(item.Option) ? settings.InfluenceLearningRate : 1;
                influence[goal] = (1 - rate) * item.Influence + rate * target;
            }
        }

        /// <summary>
        /// Remembers which decision options the agent has own results for.
        /// </summary>
        public static void RememberTested(IAgent agent, AgentState currentState, AgentState priorState)
        {
            if (agent.Archetype.CognitiveSettings.InfluenceLearningRate == 1) return;
            var activated = priorState.DecisionOptionHistories.SelectMany(h => h.Value.Activated);
            currentState.TestedDecisionOptions.UnionWith(priorState.TestedDecisionOptions.Concat(activated)
                .Where(o => agent.AnticipationInfluence.ContainsKey(o)));
        }

        /// <summary>
        /// Treats the decision options that the agent starts with as tested, because their influences are model inputs.
        /// </summary>
        public static void RememberInitial(IAgent agent, AgentState state)
        {
            if (agent.Archetype.CognitiveSettings.InfluenceLearningRate == 1) return;
            state.TestedDecisionOptions.UnionWith(agent.AssignedDecisionOptions);
        }

        /// <summary>
        /// Calculates what the agent's decisions in all other layers and data sets are expected to add to the result.
        /// Uses decisions of the current iteration where they are already made, and of the prior one otherwise.
        /// </summary>
        /// <param name="currentState">State with the decisions made so far, or null to use only prior ones.</param>
        public static double GetExpectedFromOthers(
            IAgent agent, Goal goal, IDataSet dataSet, DecisionOptionLayer layer,
            AgentState currentState, AgentState priorState,
            Dictionary<DecisionOption, Dictionary<Goal, double>> influences)
        {
            if (!agent.Archetype.CognitiveSettings.ShareCredit) return 0;

            double sum = 0;
            foreach (var site in (currentState ?? priorState).DecisionOptionHistories.Keys)
            {
                var current = FindHistory(currentState, site);
                var prior = FindHistory(priorState, site);
                var decidedLayers = new HashSet<DecisionOptionLayer>(current.Matched.Select(o => o.ParentLayer));
                sum += current.Activated
                    .Concat(prior.Activated.Where(o => !decidedLayers.Contains(o.ParentLayer)))
                    .Where(o => IsAssociated(o.ParentLayer, goal) && !(o.ParentLayer == layer && site.Equals(dataSet)))
                    .Sum(o => FindInfluence(influences, o, goal) ?? 0);
            }
            return sum;
        }

        private static DecisionOptionHistory FindHistory(AgentState state, IDataSet dataSet)
        {
            DecisionOptionHistory history;
            return state != null && state.DecisionOptionHistories.TryGetValue(dataSet, out history)
                ? history : new DecisionOptionHistory();
        }

        private static bool IsAssociated(DecisionOptionLayer layer, Goal goal)
        {
            return layer.ParentMentalModel.AssociatedGoals.Contains(goal);
        }

        private static double? FindInfluence(
            Dictionary<DecisionOption, Dictionary<Goal, double>> influences, DecisionOption option, Goal goal)
        {
            Dictionary<Goal, double> influence;
            double value;
            return influences.TryGetValue(option, out influence) && influence.TryGetValue(goal, out value)
                ? value : (double?)null;
        }
    }
}
