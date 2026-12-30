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
    /// Goals with a target compare the values decision options are expected to lead to.
    /// </summary>
    public class TargetGoalTests
    {
        // Cumulative goals: influence is a change of the value. Other goals: influence is the value.
        [Theory]
        // "Reach" goals prefer the closest value at or above the target, or the highest one if none reaches it.
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, true, 50, 60, new double[] { -5, 9, 12, 30 }, 12)]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, true, 50, 60, new double[] { -5, 9, 10, 12 }, 10)]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, true, 50, 60, new double[] { -5, 3, 9 }, 9)]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, false, 50, 60, new double[] { 1, 59, 80, 90 }, 80)]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, false, 50, 60, new double[] { 1, 40, 59 }, 59)]
        // ... also if the target is already reached, because the value starts over in each period
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, false, 90, 60, new double[] { 20, 62, 90 }, 62)]
        // 0.1 + 0.7 is slightly less than 0.8 in floating point arithmetic, but reaches the target
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, true, 0.1, 0.8, new double[] { 0.2, 0.7, 5 }, 0.7)]
        // "Maintain" goals prefer the closest value on either side.
        [InlineData(GoalTendency.MaintainAtValue, true, 50, 60, new double[] { -5, 9, 12, 30 }, 9)]
        [InlineData(GoalTendency.MaintainAtValue, true, 70, 60, new double[] { -30, -9, 10 }, -9)]
        [InlineData(GoalTendency.MaintainAtValue, false, 70, 60, new double[] { 0, 58, 75 }, 58)]
        [InlineData(GoalTendency.MaintainAtValue, false, 60, 60, new double[] { 0, 58, 75 }, 58)]
        public void OptionThatBestMeetsTargetIsPreferred(GoalTendency tendency, bool isCumulative,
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

        [Theory]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, 60)]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, 70)]
        [InlineData(GoalTendency.MaintainAtValue, 60)]
        public void NothingIsChosenOnceCumulativeGoalIsReached(GoalTendency tendency, double value)
        {
            var goal = Goal("g", tendency, "x", isCumulative: true);
            var archetype = Archetype(new[] { goal }, 10, Option(1), Option(5));
            var options = archetype.DecisionOptions.ToArray();
            var agent = new TestAgent("A1", archetype, options, o => o.Consequent.Value);
            var state = State(agent, value, 60, TestAlgorithm.Default);
            var node = Iterations(new Dictionary<IAgent, AgentState> { [agent] = state });

            new Satisficing().ExecutePartI(1, agent, node, new[] { goal }, options, TestAlgorithm.Default);

            var history = state.DecisionOptionHistories[TestAlgorithm.Default];
            Assert.Empty(history.Activated);
            Assert.Equal(2, history.Matched.Count);
        }
    }
}
