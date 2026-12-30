// SPDX-License-Identifier: LGPL-3.0-or-later

using System;
using System.Globalization;
using System.Linq;

using SOSIEL.Configuration;
using SOSIEL.Enums;
using SOSIEL.Randoms;

using Xunit;

using static SOSIEL.Tests.TestModel;

// The random number generator is shared, so tests that set its seed can't run next to other tests.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace SOSIEL.Tests
{
    public class RepeatableRunTests
    {
        [Theory]
        [InlineData(CognitiveLevel.CL1)]
        [InlineData(CognitiveLevel.CL2)]
        [InlineData(CognitiveLevel.CL3)]
        [InlineData(CognitiveLevel.CL4)]
        public void SameSeedGivesSameResults(CognitiveLevel level)
        {
            Assert.Equal(Run(level, 1), Run(level, 1));
        }

        [Fact]
        public void DifferentSeedsGiveDifferentResults()
        {
            Assert.NotEqual(Run(CognitiveLevel.CL4, 1), Run(CognitiveLevel.CL4, 2));
        }

        /// <summary>
        /// Runs a small social network and describes each agent's last choice and all its decision options.
        /// </summary>
        private static string Run(CognitiveLevel level, int seed)
        {
            LinearUniformRandom.SetSeed(seed);
            var archetype = Archetype(
                new[] { Goal("g1", GoalTendency.Maximize, "v"), Goal("g2", GoalTendency.Minimize, "w") },
                10, Enumerable.Range(1, 6).Select(i => Option(i * 10)).ToArray());
            archetype.UseImportanceAdjusting = true;
            var initial = archetype.DecisionOptions.ToArray();
            var agents = Enumerable.Range(0, 6)
                .Select(i => new TestAgent("A" + i, archetype, initial.Skip(i % 4).Take(3))).ToArray();
            for (int i = 0; i < agents.Length; i++)
                agents[i].ConnectTo(agents[(i + 1) % agents.Length]);

            var modelRandom = new Random(0);
            var algorithm = new TestAlgorithm(20, ProcessesConfiguration.GetProcessesConfiguration(level),
                archetype, agents, a => State(a, 50, 100, TestAlgorithm.Default));
            algorithm.BeforeIteration = _ =>
            {
                foreach (var agent in agents)
                {
                    agent["v"] = 50 + modelRandom.NextDouble() * 20;
                    agent["w"] = 50 + modelRandom.NextDouble() * 20;
                }
            };
            algorithm.Run();

            return string.Join("\n", agents.Select(a => FormattableString.Invariant($"{a.Id} x={a["x"]}: ") +
                string.Join(" ", a.AssignedDecisionOptions.Select(o => o.Name + "=" +
                    Convert.ToString((object)o.Consequent.Value, CultureInfo.InvariantCulture) + "<" +
                    string.Join(";", a.AnticipationInfluence[o].Values
                        .Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + ">"))));
        }
    }
}
