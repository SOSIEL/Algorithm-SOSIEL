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
    public class GoalPrioritizingTests
    {
        // The shortfall of the first goal grows from 20 to 30, which raises its importance 1.5 times before rescaling.
        [Theory]
        [InlineData(GoalTendency.Maximize, 80, 70)]
        [InlineData(GoalTendency.EqualToOrAboveFocalValue, 80, 70)]
        [InlineData(GoalTendency.MaintainAtValue, 120, 130)]
        [InlineData(GoalTendency.Minimize, 120, 130)]
        public void ImportanceLevelsAddUpToOne(GoalTendency tendency, double priorValue, double value)
        {
            var goals = Prioritize(tendency, priorValue, value, true, 0.5, 0.3, 0.2);
            Assert.Equal(new[] { 0.6, 0.24, 0.16 }, goals.Select(g => g.AdjustedImportance), new Tolerance());
        }

        [Fact]
        public void ImportanceLevelsAddUpToOneWhenAllGoalsAreMissed()
        {
            var goals = Prioritize(GoalTendency.Maximize, 80, 70, false, 0.5, 0.5);
            Assert.Equal(new[] { 0.6, 0.4 }, goals.Select(g => g.AdjustedImportance), new Tolerance());
        }

        [Fact]
        public void GoalWithoutImportanceStaysUnimportant()
        {
            var goals = Prioritize(GoalTendency.Maximize, 80, 70, false, 1, 0);
            Assert.Equal(new[] { 1.0, 0.0 }, goals.Select(g => g.AdjustedImportance), new Tolerance());
        }

        [Fact]
        public void ImportanceStartsFromInitialLevelInEveryIteration()
        {
            var goals = States(GoalTendency.Maximize, 0.5, 0.5);
            var shortfall = 10.0;
            for (int i = 0; i < 8; i++)
            {
                var next = goals.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.CreateForNextIteration());
                next.Values.First().PriorValue = 100 - shortfall;
                shortfall *= 1.5;
                next.Values.First().Value = 100 - shortfall;
                next.Values.First().Confidence = false;
                goals = next;
                new DefaultGoalPrioritizing().Prioritize(goals.Values.First().Agent, goals);
                Assert.Equal(new[] { 0.6, 0.4 }, goals.Values.Select(g => g.AdjustedImportance), new Tolerance());
            }

            // the agent is confident about both goals again
            goals = goals.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.CreateForNextIteration());
            new DefaultGoalPrioritizing().Prioritize(goals.Values.First().Agent, goals);
            Assert.Equal(new[] { 0.5, 0.5 }, goals.Values.Select(g => g.AdjustedImportance), new Tolerance());
        }

        private static GoalState[] Prioritize(GoalTendency tendency, double priorValue, double value,
            bool othersAreConfident, params double[] importances)
        {
            var goals = States(tendency, importances);
            foreach (var state in goals.Values)
                state.Confidence = othersAreConfident;
            var first = goals.Values.First();
            first.PriorValue = priorValue;
            first.Value = value;
            first.Confidence = false;
            new DefaultGoalPrioritizing().Prioritize(first.Agent, goals);
            return goals.Values.ToArray();
        }

        private static Dictionary<Goal, GoalState> States(GoalTendency tendency, params double[] importances)
        {
            var goals = importances.Select((_, i) => Goal("g" + i, tendency, "v" + i)).ToArray();
            var archetype = Archetype(goals, 10, Option(1));
            archetype.UseImportanceAdjusting = true;
            var agent = new TestAgent("A1", archetype, archetype.DecisionOptions);
            return goals.Select((g, i) => new GoalState(g, agent, 50, 100, importances[i], 0, 200, null, null))
                .ToDictionary(s => s.Goal);
        }

        private class Tolerance : IEqualityComparer<double>
        {
            public bool Equals(double x, double y) => System.Math.Abs(x - y) < 1e-9;

            public int GetHashCode(double value) => 0;
        }
    }
}
