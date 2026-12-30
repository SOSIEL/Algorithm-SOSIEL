// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Collections.Generic;
using System.Linq;

using SOSIEL.Entities;
using SOSIEL.Enums;
using SOSIEL.Processes;

using Xunit;

using static SOSIEL.Tests.TestModel;

namespace SOSIEL.Tests
{
    /// <summary>
    /// Goals with a target must prefer the option expected to bring the goal value closest to it.
    /// </summary>
    public class TargetGoalTests
    {
        // Cumulative goals: influence is a change of the value. Other goals: influence is the value.
        [Theory]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, true, 50, 60, new double[] { 1, 5, 11 }, 11)]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, false, 50, 60, new double[] { 1, 55, 90 }, 55)]
        [InlineData(GoalTendency.MaintainAtValue, true, 50, 60, new double[] { -10, 9, 30 }, 9)]
        [InlineData(GoalTendency.MaintainAtValue, true, 70, 60, new double[] { -30, -9, 10 }, -9)]
        [InlineData(GoalTendency.MaintainAtValue, false, 70, 60, new double[] { 0, 58, 75 }, 58)]
        public void OptionClosestToTargetIsPreferred(GoalTendency tendency, bool isCumulative,
            double value, double focalValue, double[] influences, double expected)
        {
            var goal = Goal("g", tendency, "x", isCumulative);
            var archetype = Archetype(new[] { goal }, 10, influences.Select(i => Option(i)).ToArray());
            var options = archetype.DecisionOptions.ToArray();
            var agent = new TestAgent("A1", archetype, options, o => o.Consequent.Value);

            // satisficing selects the closest option
            var prior = State(agent, value, focalValue, TestAlgorithm.Default);
            var node = Iterations(new Dictionary<IAgent, AgentState> { [agent] = prior });
            new Satisficing().ExecutePartI(1, agent, node, new[] { goal }, options, TestAlgorithm.Default);
            var history = prior.DecisionOptionHistories[TestAlgorithm.Default];
            Assert.Equal(expected, (double)history.Activated.Single().Consequent.Value);

            // counterfactual thinking finds a better option only if another one was activated
            foreach (var activated in options)
            {
                history.Activated.Clear();
                history.Activated.Add(activated);
                var current = State(agent, value, focalValue, TestAlgorithm.Default);
                node = Iterations(
                    new Dictionary<IAgent, AgentState> { [agent] = prior },
                    new Dictionary<IAgent, AgentState> { [agent] = current });
                var betterOptionExists = new CounterfactualThinking().Execute(
                    agent, node, goal, activated.ParentLayer, TestAlgorithm.Default);
                Assert.Equal((double)activated.Consequent.Value != expected, betterOptionExists);
            }
        }
    }
}
