// SPDX-License-Identifier: LGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;

using NLog;
using NLog.Config;
using NLog.Targets;

using SOSIEL.Configuration;
using SOSIEL.Entities;
using SOSIEL.Enums;
using SOSIEL.Processes;

using Xunit;

using static SOSIEL.Tests.TestModel;

namespace SOSIEL.Tests
{
    public class CrashTests
    {
        // The library has no way to set a random seed, so the network runs are repeated.
        [Theory]
        [InlineData(CognitiveLevel.CL3, 1)]
        [InlineData(CognitiveLevel.CL3, 3)]
        [InlineData(CognitiveLevel.CL3, 10)]
        [InlineData(CognitiveLevel.CL4, 1)]
        [InlineData(CognitiveLevel.CL4, 3)]
        [InlineData(CognitiveLevel.CL4, 10)]
        public void AgentsWithSocialNetworkCompleteAllIterations(CognitiveLevel level, int maxOptions)
        {
            for (int run = 0; run < 10; run++)
            {
                var random = new Random(run);
                var archetype = Archetype(
                    new[] { Goal("g1", GoalTendency.Maximize, "v"), Goal("g2", GoalTendency.Minimize, "w") },
                    maxOptions, Enumerable.Range(1, 20).Select(i => Option(i * 3)).ToArray());
                var initial = archetype.DecisionOptions.ToArray();
                var agents = Enumerable.Range(0, 6).Select(i => new TestAgent("A" + i, archetype,
                    initial.OrderBy(_ => random.Next()).Take(Math.Min(3, maxOptions)))).ToArray();
                for (int i = 0; i < agents.Length; i++)
                {
                    agents[i].ConnectTo(agents[(i + 1) % agents.Length]);
                    agents[i].ConnectTo(agents[(i + 2) % agents.Length]);
                }

                var algorithm = new TestAlgorithm(30, ProcessesConfiguration.GetProcessesConfiguration(level),
                    archetype, agents, a => State(a, 50, 100, TestAlgorithm.Default));
                algorithm.BeforeIteration = _ =>
                {
                    foreach (var agent in agents)
                    {
                        agent["v"] = 50 + random.NextDouble() * 20;
                        agent["w"] = 50 + random.NextDouble() * 20;
                    }
                };
                algorithm.Run();

                Assert.Equal(30, algorithm.CompletedIterations);
                Assert.All(agents, a => Assert.InRange(a.AssignedDecisionOptions.Count, 1, maxOptions));
            }
        }

        [Fact]
        public void CollectiveActionWithoutScopeIsSignaledToAllNeighbours()
        {
            var goal = Goal("g", GoalTendency.Maximize, "zero");
            var archetype = Archetype(new[] { goal }, 10, Option(1, requiredParticipants: 2), Option(2));
            var options = archetype.DecisionOptions;
            var sender = new TestAgent("A1", archetype, new[] { options[0] });
            var neighbour = new TestAgent("A2", archetype, new[] { options[1] });
            sender.ConnectTo(neighbour);
            var node = Iterations(new Dictionary<IAgent, AgentState>
            {
                [sender] = State(sender, 0, 1, TestAlgorithm.Default),
                [neighbour] = State(neighbour, 0, 1) // has no history for this data set
            });

            var satisficing = new Satisficing();
            satisficing.ExecutePartI(1, sender, node, new[] { goal }, new[] { options[0] }, TestAlgorithm.Default);
            Assert.Contains(options[0], neighbour.AssignedDecisionOptions);

            // the neighbour does not take part, so the collective action is blocked
            satisficing.ExecutePartII(1, sender, node, new[] { goal }, new[] { options[0] }, TestAlgorithm.Default);
            Assert.Empty(node.Value[sender].DecisionOptionHistories[TestAlgorithm.Default].Activated);
        }

        [Fact]
        public void DebugLoggingWorksWhenInnovationProducesNothing()
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "zero") }, 10, Option(100));
            var agent = new TestAgent("A1", archetype, archetype.DecisionOptions.ToArray());
            var algorithm = new TestAlgorithm(3, ProcessesConfiguration.GetProcessesConfiguration(CognitiveLevel.CL4),
                archetype, new[] { agent }, a => State(a, 0, 1, TestAlgorithm.Default));

            var configuration = new LoggingConfiguration();
            configuration.AddRuleForAllLevels(new NullTarget("null"));
            LogManager.Configuration = configuration;
            try
            {
                algorithm.Run();
            }
            finally
            {
                LogManager.Configuration = null;
            }

            Assert.Equal(3, algorithm.CompletedIterations);
        }

        [Fact]
        public void DataSetCanBeAddedAfterFirstIteration()
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "zero") }, 10, Option(5));
            archetype.IsDataSetOriented = true;
            var agent = new TestAgent("A1", archetype, archetype.DecisionOptions.ToArray());
            var dataSets = new List<IDataSet> { new TestDataSet { Name = "1" } };
            var algorithm = new TestAlgorithm(4, ProcessesConfiguration.GetProcessesConfiguration(CognitiveLevel.CL4),
                archetype, new[] { agent }, a => State(a, 0, 1)) { DataSets = dataSets };
            algorithm.BeforeIteration = i =>
            {
                if (i == 2) dataSets.Add(new TestDataSet { Name = "2" });
            };
            algorithm.Run();

            Assert.Equal(4, algorithm.CompletedIterations);
        }

        [Theory]
        [InlineData(CognitiveLevel.CL2)]
        [InlineData(CognitiveLevel.CL4)]
        public void SignaledActionCanReplaceOptionInUseOnAnotherDataSet(CognitiveLevel level)
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "zero") }, 1,
                Option(5), Option(9, requiredParticipants: 2, scope: "one"));
            archetype.IsDataSetOriented = true;
            var options = archetype.DecisionOptions.ToArray();
            var neighbour = new TestAgent("A1", archetype, new[] { options[0] });
            var sender = new TestAgent("A2", archetype, new[] { options[1] });
            sender.ConnectTo(neighbour);
            var dataSets = new IDataSet[] { new TestDataSet { Name = "1" }, new TestDataSet { Name = "2" } };
            var configuration = ProcessesConfiguration.GetProcessesConfiguration(level);
            configuration.AgentRandomizationEnabled = false;
            var algorithm = new TestAlgorithm(4, configuration, archetype, new[] { neighbour, sender },
                a => State(a, 0, 1, dataSets)) { DataSets = dataSets };
            algorithm.Run();

            Assert.Equal(4, algorithm.CompletedIterations);
        }
    }
}
