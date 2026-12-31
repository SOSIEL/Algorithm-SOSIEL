// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2026 SOSIEL Inc. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

using SOSIEL.Entities;
using SOSIEL.Randoms;

namespace SOSIEL.Processes
{
    /// <summary>
    /// Makes the willingness to take part in collective actions depend on experience with neighbors.
    /// </summary>
    internal static class Cooperation
    {
        /// <summary>
        /// Gets how reliably the neighbor took part in collective actions, from 0 to 1.
        /// </summary>
        public static double GetReliability(AgentState state, IAgent neighbor)
        {
            double reliability;
            return state.NeighborReliability.TryGetValue(neighbor, out reliability) ? reliability : 1;
        }

        /// <summary>
        /// Decides once per iteration which collective actions the agent considers. Blocks the others.
        /// </summary>
        public static void DecideWillingness(
            IAgent agent, AgentState state, DecisionOptionHistory history, DecisionOption[] decisionOptions)
        {
            foreach (var option in decisionOptions.Where(o => o.IsCollectiveAction && o.IsMatch(agent)))
            {
                if (history.Considered.Contains(option)) continue;
                history.Considered.Add(option);

                var reliabilities = agent.ConnectedAgents.Distinct()
                    .Where(n => Satisficing.IsInScope(agent, n, option.Scope))
                    .Select(n => GetReliability(state, n));
                var willingness = Math.Max(agent.Archetype.CognitiveSettings.MinimumWillingness,
                    GetProbabilityOfEnough(reliabilities, option.RequiredParticipants - 1));
                if (LinearUniformRandom.Instance.NextDouble() >= willingness)
                    history.Blocked.Add(option);
            }
        }

        /// <summary>
        /// Updates the reliability of neighbors after all agents made their final choice.
        /// </summary>
        public static void UpdateReliability(IAgent agent, Dictionary<IAgent, AgentState> iteration)
        {
            var settings = agent.Archetype.CognitiveSettings;
            var state = iteration[agent];
            foreach (var neighbor in agent.ConnectedAgents.Distinct())
            {
                AgentState neighborState;
                if (!iteration.TryGetValue(neighbor, out neighborState)) continue;

                int joined = 0, observed = 0;
                foreach (var site in state.DecisionOptionHistories)
                {
                    DecisionOptionHistory neighborHistory;
                    var final = neighborState.DecisionOptionHistories.TryGetValue(site.Key, out neighborHistory)
                        ? neighborHistory.Activated.Where(o => o.IsCollectiveAction
                            && Satisficing.IsInScope(agent, neighbor, o.Scope)).Distinct().ToArray()
                        : new DecisionOption[0];
                    joined += final.Length;
                    // the agent also learns that a neighbor did not join an action that the agent tried itself
                    observed += final.Length + site.Value.Attempted.Distinct()
                        .Count(o => Satisficing.IsInScope(agent, neighbor, o.Scope) && !final.Contains(o));
                }

                var reliability = GetReliability(state, neighbor);
                var target = observed > 0 ? (double)joined / observed : 1;
                var rate = observed > 0 ? settings.ReliabilityRate : settings.ForgivenessRate;
                var updated = (1 - rate) * reliability + rate * target;
                if (updated != 1 || reliability != 1) state.NeighborReliability[neighbor] = updated;
            }
        }

        /// <summary>
        /// Calculates the probability that at least the needed number of neighbors take part.
        /// </summary>
        private static double GetProbabilityOfEnough(IEnumerable<double> reliabilities, int needed)
        {
            // probabilities that exactly 0, 1, 2... neighbors take part; the last one is "needed or more"
            var probabilities = new double[needed + 1];
            probabilities[0] = 1;
            foreach (var reliability in reliabilities)
            {
                probabilities[needed] += probabilities[needed - 1] * reliability;
                for (int i = needed - 1; i >= 0; i--)
                {
                    probabilities[i] = probabilities[i] * (1 - reliability)
                        + (i > 0 ? probabilities[i - 1] * reliability : 0);
                }
            }
            return probabilities[needed];
        }
    }
}
