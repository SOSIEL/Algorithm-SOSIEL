// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2021 SOSIEL Inc. All rights reserved.

/// Description: Social learning follows: (a) goal prioritizing, when an agent
///   after anticipatory learning is confident; (b) counterfactual thinking, if an
///   agent’s confidence is regained during counterfactual thinking; and
///   (c) innovating, when an agent remained unconfident after counterfactual
///   thinking. The aim of social learning is to learn from social network neighbors,
///   be they successful or unsuccessful. The process is activated regardless
///   of whether the agent is confident or not. This is because both passive and
///   active social learning are captured in the process. The process consists of
///   the following two subprocesses: (a) review the decision options chosen
///   by social network neighbors in the prior period and (b) incorporate into the
///   corresponding mental (sub)model those options that had been unknown. The
///   result of social learning is one or more new decision options.

using System.Collections.Generic;
using System.Linq;

using NLog;

using SOSIEL.Entities;
using SOSIEL.Helpers;

namespace SOSIEL.Processes
{
    /// <summary>
    /// Social learning process implementation.
    /// </summary>
    public class SocialLearning
    {
        private static Logger _logger = LogHelper.GetLogger();

        /// <summary>
        /// Executes social learning process of current agent for specific decision option set layer
        /// </summary>
        /// <param name="agent"></param>
        /// <param name="currentIterationNode"></param>
        /// <param name="layer"></param>
        public void Execute(
            IAgent agent,
            LinkedListNode<Dictionary<IAgent, AgentState>> currentIterationNode,
            DecisionOptionLayer layer
        )
        {
            if (_logger.IsDebugEnabled) 
                _logger.Debug($"SocialLearning.ExecuteLearning: agent={agent.Id}");
            var priorIterationState = currentIterationNode.Previous.Value;
            var isSelective = agent.Archetype.CognitiveSettings.NeighborsConsulted > 0;
            var neighbours = isSelective
                ? NeighborSelection.Select(agent, currentIterationNode.Value)
                : agent.ConnectedAgents.Randomize();
            neighbours.ForEach(neighbour =>
            {
                AgentState priorIteration;
                if (!priorIterationState.TryGetValue(neighbour, out priorIteration)) return;
                var activatedDecisionOptions = priorIteration.DecisionOptionHistories
                    .SelectMany(rh => rh.Value.Activated).Where(r => r.ParentLayer == layer);
                activatedDecisionOptions.ForEach(decisionOption =>
                {
                    if (agent.AssignedDecisionOptions.Contains(decisionOption)) return;
                    // the agent can have the same decision option under another number
                    if (isSelective && agent.AssignedDecisionOptions.Any(o => o.HasSameContent(decisionOption))) return;

                    // the neighbour could have lost this decision option after it was activated,
                    // in this case use the influence from the prior iteration
                    Dictionary<Goal, double> influence;
                    if (neighbour.AnticipationInfluence.TryGetValue(decisionOption, out influence)
                        || priorIteration.AnticipatedInfluences.TryGetValue(decisionOption, out influence))
                    {
                        agent.AssignNewDecisionOption(decisionOption, influence);
                    }
                });
            });
        }
    }
}
