// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2026 SOSIEL Inc. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

using SOSIEL.Entities;
using SOSIEL.Enums;
using SOSIEL.Randoms;

namespace SOSIEL.Processes
{
    /// <summary>
    /// Selects neighbors to learn from by their success, similarity and reliability. Part of social learning.
    /// </summary>
    internal static class NeighborSelection
    {
        public static List<IAgent> Select(IAgent agent, Dictionary<IAgent, AgentState> iteration)
        {
            var settings = agent.Archetype.CognitiveSettings;
            var state = iteration[agent];

            var candidates = new List<KeyValuePair<IAgent, double>>();
            foreach (var neighbor in agent.ConnectedAgents.Distinct().Where(iteration.ContainsKey))
            {
                var weight = GetSimilarity(agent, neighbor, settings.SimilarityVariables);
                if (settings.UseReliabilityInLearning) weight *= Cooperation.GetReliability(state, neighbor);
                if (weight > 0) candidates.Add(new KeyValuePair<IAgent, double>(neighbor, weight));
            }

            if (settings.SuccessWeight > 0 && candidates.Count > 1)
            {
                var success = GetSuccess(agent, candidates.Select(c => c.Key).ToArray(), iteration);
                var highest = success.Values.Max();
                candidates = candidates.Select(c => new KeyValuePair<IAgent, double>(
                    c.Key, c.Value * Math.Exp(settings.SuccessWeight * (success[c.Key] - highest)))).ToList();
            }

            var selected = new List<IAgent>();
            while (selected.Count < settings.NeighborsConsulted && candidates.Count > 0)
            {
                var position = LinearUniformRandom.Instance.NextDouble() * candidates.Sum(c => c.Value);
                var index = 0;
                while (index < candidates.Count - 1 && position >= candidates[index].Value)
                {
                    position -= candidates[index].Value;
                    index++;
                }
                selected.Add(candidates[index].Key);
                candidates.RemoveAt(index);
            }
            return selected;
        }

        private static double GetSimilarity(IAgent agent, IAgent neighbor, IReadOnlyList<string> variables)
        {
            if (variables.Count == 0) return 1;
            return variables.Count(v => agent.ContainsVariable(v) && neighbor.ContainsVariable(v)
                && Equals((object)agent[v], (object)neighbor[v])) / (double)variables.Count;
        }

        /// <summary>
        /// Compares the last results of the neighbors for each goal of the agent, in standard deviations from their
        /// average, and weighs goals by their importance to the agent.
        /// </summary>
        private static Dictionary<IAgent, double> GetSuccess(
            IAgent agent, IAgent[] neighbors, Dictionary<IAgent, AgentState> iteration)
        {
            var success = neighbors.ToDictionary(n => n, n => 0.0);
            foreach (var goal in agent.AssignedGoals)
            {
                var goalState = iteration[agent].GoalStates[goal];
                var results = new Dictionary<IAgent, double>();
                foreach (var neighbor in neighbors)
                {
                    GoalState neighborGoalState;
                    if (iteration[neighbor].GoalStates.TryGetValue(goal, out neighborGoalState))
                        results.Add(neighbor, GetResult(goalState, neighborGoalState));
                }
                if (results.Count < 2) continue;

                var average = results.Values.Average();
                var deviation = Math.Sqrt(results.Values.Average(r => (r - average) * (r - average)));
                if (deviation == 0) continue;
                foreach (var result in results)
                    success[result.Key] += goalState.AdjustedImportance * (result.Value - average) / deviation;
            }
            return success;
        }

        /// <summary>
        /// Judges the neighbor's result by the agent's own goal. Higher is better.
        /// </summary>
        private static double GetResult(GoalState own, GoalState neighbors)
        {
            switch (own.Goal.Tendency)
            {
                case GoalTendency.Maximize: return neighbors.AnticipatedInfluenceValue;
                case GoalTendency.Minimize: return -neighbors.AnticipatedInfluenceValue;
                case GoalTendency.EqualToOrAboveFocalValue: return Math.Min(0, neighbors.Value - own.FocalValue);
                case GoalTendency.MaintainAtValue: return -Math.Abs(neighbors.Value - own.FocalValue);
                default: throw new Exception("Unsupported goal tendency");
            }
        }
    }
}
