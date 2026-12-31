// SPDX-License-Identifier: LGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using SOSIEL.Configuration;
using SOSIEL.Entities;
using SOSIEL.Enums;
using SOSIEL.Exceptions;
using SOSIEL.Helpers;
using SOSIEL.Processes;
using SOSIEL.Randoms;

using Xunit;

using static SOSIEL.Tests.TestModel;

namespace SOSIEL.Tests
{
    public class CognitiveSettingsTests
    {
        #region All settings

        // The expected value was calculated with version 3.1.0. Change it only if results are meant to change.
        [Fact]
        public void DefaultSettingsGiveResultsOfVersion310()
        {
            var results = new StringBuilder();
            foreach (CognitiveLevel level in Enum.GetValues(typeof(CognitiveLevel)))
                foreach (GoalTendency tendency in Enum.GetValues(typeof(GoalTendency)))
                    foreach (var isCumulative in new[] { false, true })
                        results.Append(RunNetwork(level, tendency, isCumulative, 1, null));

            using (var sha = SHA256.Create())
            {
                var hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(results.ToString())));
                Assert.Equal("A563D7ECAA69E5D9", hash.Replace("-", "").Substring(0, 16));
            }
        }

        [Theory]
        [InlineData(CognitiveLevel.CL1)]
        [InlineData(CognitiveLevel.CL2)]
        [InlineData(CognitiveLevel.CL3)]
        [InlineData(CognitiveLevel.CL4)]
        public void AllSettingsWorkTogether(CognitiveLevel level)
        {
            foreach (GoalTendency tendency in Enum.GetValues(typeof(GoalTendency)))
            {
                foreach (var isCumulative in new[] { false, true })
                {
                    for (int seed = 0; seed < 3; seed++)
                    {
                        var results = RunNetwork(level, tendency, isCumulative, seed, TurnOnAll);
                        Assert.Equal(results, RunNetwork(level, tendency, isCumulative, seed, TurnOnAll));
                    }
                }
            }
        }

        [Theory]
        [InlineData(CognitiveLevel.CL2)]
        [InlineData(CognitiveLevel.CL3)]
        [InlineData(CognitiveLevel.CL4)]
        public void AllSettingsWorkWithSeveralModelsAndDataSets(CognitiveLevel level)
        {
            for (int seed = 0; seed < 5; seed++)
            {
                LinearUniformRandom.SetSeed(seed);
                var random = new Random(seed);
                var goal = Goal("g", GoalTendency.EqualToOrAboveFocalValue, "v", isCumulative: true);
                var archetype = TwoModels(goal, true, 3, 3);
                archetype.IsDataSetOriented = true;
                TurnOnAll(archetype.CognitiveSettings);
                var options = archetype.DecisionOptions.ToArray();
                var agents = Enumerable.Range(0, 4).Select(i => new TestAgent("A" + i, archetype,
                    options.Where((_, index) => index % 3 != i % 3), o => o.Id)).ToArray();
                for (int i = 0; i < agents.Length; i++) agents[i].ConnectTo(agents[(i + 1) % agents.Length]);
                var dataSets = new List<IDataSet> { new TestDataSet { Name = "1" }, new TestDataSet { Name = "2" } };
                var algorithm = new TestAlgorithm(15, ProcessesConfiguration.GetProcessesConfiguration(level),
                    archetype, agents, a => State(a, 0, 100, dataSets.ToArray())) { DataSets = dataSets };
                algorithm.BeforeIteration = iteration =>
                {
                    if (iteration == 5) dataSets.Add(new TestDataSet { Name = "3" });
                    foreach (var agent in agents) agent["v"] = iteration * 5 + random.NextDouble() * 10;
                };
                algorithm.Run();
                Assert.Equal(15, algorithm.CompletedIterations);
            }
        }

        [Fact]
        public void InvalidValuesAreRejected()
        {
            var settings = new CognitiveSettings();
            Assert.Throws<InputParameterException>(() => settings.InfluenceLearningRate = 0);
            Assert.Throws<InputParameterException>(() => settings.InfluenceLearningRate = 1.1);
            Assert.Throws<InputParameterException>(() => settings.NeighborsConsulted = -1);
            Assert.Throws<InputParameterException>(() => settings.SuccessWeight = double.NaN);
            Assert.Throws<InputParameterException>(() => settings.AspirationRate = 0);
            Assert.Throws<InputParameterException>(() => settings.ExplorationProbability = -0.1);
            Assert.Throws<InputParameterException>(() => settings.ReliabilityRate = 2);
            Assert.Throws<InputParameterException>(() => settings.ForgivenessRate = double.NaN);
            Assert.Throws<InputParameterException>(() => settings.MinimumWillingness = 1.5);
        }

        private static void TurnOnAll(CognitiveSettings settings)
        {
            settings.InfluenceLearningRate = 0.3;
            settings.ShareCredit = true;
            settings.NeighborsConsulted = 1;
            settings.SuccessWeight = 2;
            settings.SimilarityVariables = new[] { "one" };
            settings.UseReliabilityInLearning = true;
            settings.AcceptGoodEnough = true;
            settings.ExplorationProbability = 0.1;
            settings.ExperienceBasedCooperation = true;
        }

        /// <summary>
        /// Runs a network of agents with individual and collective options, and describes all their choices.
        /// </summary>
        private static string RunNetwork(CognitiveLevel level, GoalTendency tendency, bool isCumulative, int seed,
            Action<CognitiveSettings> configure)
        {
            LinearUniformRandom.SetSeed(seed);
            var random = new Random(seed);
            var archetype = Archetype(
                new[] { Goal("g1", tendency, "v", isCumulative), Goal("g2", GoalTendency.Maximize, "w") },
                8, Enumerable.Range(1, 6).Select(i => Numbered(i, i * 10, i > 4 ? 3 : 0)).ToArray());
            configure?.Invoke(archetype.CognitiveSettings);
            var initial = archetype.DecisionOptions.ToArray();
            var agents = Enumerable.Range(0, 8)
                .Select(i => new TestAgent("A" + i, archetype, initial, o => o.Consequent.Value / 10)).ToArray();
            for (int i = 0; i < agents.Length; i++)
            {
                agents[i]["x"] = 0.0;
                agents[i]["v"] = 20.0;
                agents[i]["w"] = 1.0;
                agents[i].ConnectTo(agents[(i + 1) % agents.Length]);
                agents[i].ConnectTo(agents[(i + 2) % agents.Length]);
            }

            var results = new StringBuilder();
            var algorithm = new TestAlgorithm(15, ProcessesConfiguration.GetProcessesConfiguration(level),
                archetype, agents, a => State(a, 20, 60, TestAlgorithm.Default));
            algorithm.BeforeIteration = iteration =>
            {
                if (iteration == 1) return;
                foreach (var agent in agents)
                {
                    double x = agent["x"];
                    var change = x / 20 + random.NextDouble() * 2 - 1;
                    agent["v"] = isCumulative ? agent["v"] + change : change * 20;
                    agent["w"] = 100 - Math.Abs(x - 50) + random.NextDouble() * 2;
                    results.Append(x.ToString("F2", CultureInfo.InvariantCulture)).Append(';');
                }
            };
            algorithm.Run();
            Assert.Equal(15, algorithm.CompletedIterations);
            return results.ToString();
        }

        #endregion

        #region Anticipatory learning

        [Fact]
        public void ResultIsBlendedWithEarlierExperience()
        {
            var influences = Learn(s => s.InfluenceLearningRate = 0.3, result: 20, previous: new[] { 10.0 });
            Assert.Equal(13, influences[0], 9);
        }

        [Fact]
        public void FirstOwnResultReplacesInfluenceOfNewOption()
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "v") }, 10, Option(1));
            archetype.CognitiveSettings.InfluenceLearningRate = 0.3;
            var option = archetype.DecisionOptions[0];
            var agent = new TestAgent("A1", archetype, new[] { option }, o => 10);
            var states = Enumerable.Range(0, 3).Select(_ => new Dictionary<IAgent, AgentState>
            {
                [agent] = State(agent, 0, 100, TestAlgorithm.Default)
            }).ToArray();
            var node = Iterations(states).Previous;
            node.Previous.Value[agent].DecisionOptionHistories[TestAlgorithm.Default].Activated.Add(option);
            node.Value[agent].DecisionOptionHistories[TestAlgorithm.Default].Activated.Add(option);

            // the agent did not start the run with this option
            agent["v"] = 20.0;
            new AnticipatoryLearning().Execute(agent, node);
            Assert.Equal(20, agent.AnticipationInfluence[option][archetype.Goals[0]], 9);

            agent["v"] = 30.0;
            new AnticipatoryLearning().Execute(agent, node.Next);
            Assert.Equal(23, agent.AnticipationInfluence[option][archetype.Goals[0]], 9);
        }

        [Theory]
        [InlineData(1, 6, 9)] // expected 5 + 8 = 13, so each option gets half of the difference of 2
        [InlineData(0.5, 5.5, 8.5)]
        public void CreditIsSharedBetweenOptions(double rate, double first, double second)
        {
            var influences = Learn(s => { s.ShareCredit = true; s.InfluenceLearningRate = rate; },
                result: 15, previous: new[] { 5.0, 8.0 });
            Assert.Equal(first, influences[0], 9);
            Assert.Equal(second, influences[1], 9);
        }

        [Fact]
        public void EachOptionGetsFullCreditByDefault()
        {
            Assert.Equal(new[] { 15.0, 15.0 }, Learn(s => { }, result: 15, previous: new[] { 5.0, 8.0 }));
        }

        [Fact]
        public void OnlyOptionsAssociatedWithGoalShareCredit()
        {
            var influences = Learn(s => s.ShareCredit = true, result: 15, previous: new[] { 5.0, 8.0 },
                isSecondAssociated: false);
            Assert.Equal(new[] { 15.0, 8.0 }, influences);
        }

        [Fact]
        public void OtherDecisionsCountTowardFocalValue()
        {
            // the first mental model contributes 5, so 6 is enough to reach 10
            var archetype = TwoModels(Goal("g", GoalTendency.EqualToOrAboveFocalValue, "v"), true, 1, 2);
            archetype.CognitiveSettings.ShareCredit = true;
            var options = archetype.DecisionOptions;
            var influences = new Dictionary<DecisionOption, double>
            {
                [options[0]] = 5, [options[1]] = 6, [options[2]] = 11
            };
            var agent = new TestAgent("A1", archetype, options, o => influences[o]);
            var node = Iterations(new Dictionary<IAgent, AgentState> { [agent] = State(agent, 0, 10) });
            var goals = archetype.Goals.ToArray();
            var satisficing = new Satisficing();
            satisficing.ExecutePartI(1, agent, node, goals, new[] { options[0] }, TestAlgorithm.Default);
            satisficing.ExecutePartI(1, agent, node, goals, new[] { options[1], options[2] }, TestAlgorithm.Default);

            Assert.Equal(new[] { options[0], options[1] },
                node.Value[agent].DecisionOptionHistories[TestAlgorithm.Default].Activated);
        }

        /// <summary>
        /// Lets an agent use one option of each mental model for one iteration, and returns their new influences.
        /// </summary>
        private static double[] Learn(Action<CognitiveSettings> configure, double result, double[] previous,
            bool isSecondAssociated = true)
        {
            var goal = Goal("g", GoalTendency.Maximize, "v");
            var archetype = previous.Length == 1
                ? Archetype(new[] { goal }, 10, Option(1))
                : TwoModels(goal, isSecondAssociated, 1, 1);
            configure(archetype.CognitiveSettings);
            var options = archetype.DecisionOptions.ToArray();
            var agent = new TestAgent("A1", archetype, options,
                o => previous[Array.IndexOf(options, o)]);
            agent["v"] = 0.0;
            var configuration = ProcessesConfiguration.GetProcessesConfiguration(CognitiveLevel.CL2);
            var algorithm = new TestAlgorithm(2, configuration, archetype, new[] { agent },
                a => State(a, 0, 100, TestAlgorithm.Default));
            algorithm.BeforeIteration = i => { if (i == 2) agent["v"] = result; };
            algorithm.Run();
            return options.Select(o => agent.AnticipationInfluence[o][goal]).ToArray();
        }

        /// <summary>
        /// Creates an archetype with two mental models that have the given numbers of options.
        /// </summary>
        private static AgentArchetype TwoModels(Goal goal, bool isSecondAssociated, int first, int second)
        {
            var other = Goal("other", GoalTendency.Maximize, "zero");
            var archetype = Archetype(new[] { goal, other }, 10);
            archetype.Goals.Clear();
            archetype.Goals.Add(goal);
            if (!isSecondAssociated) archetype.Goals.Add(other);
            archetype.MentalModels["2"] = new MentalModelConfiguration
            {
                AssociatedWith = new[] { isSecondAssociated ? goal.Name : other.Name },
                Layer = archetype.MentalModels["1"].Layer
            };
            archetype.MentalModels["1"].AssociatedWith = new[] { goal.Name };
            for (int i = 0; i < first + second; i++)
            {
                var option = Numbered(i + 1, i + 1);
                option.ParentMentalModelId = i < first ? 1 : 2;
                archetype.DecisionOptions.Add(option);
            }
            // links decision options to their layer
            var update = typeof(AgentArchetype).GetMethod("TransformDOsToMentalModel",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            update.Invoke(archetype, null);
            return archetype;
        }

        #endregion

        #region Satisficing and counterfactual thinking

        [Fact]
        public void ExplorationTriesOtherIndividualOptions()
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "zero") }, 10,
                Numbered(1, 1), Numbered(2, 2), Numbered(3, 3, 2));
            archetype.CognitiveSettings.ExplorationProbability = 1;
            var options = archetype.DecisionOptions;
            // the best option is number 1, and number 3 is a collective action
            for (int seed = 0; seed < 20; seed++)
            {
                LinearUniformRandom.SetSeed(seed);
                Assert.Equal(options[1], SelectOnce(archetype, o => -o.Id, null, null));
            }
        }

        [Theory]
        [InlineData(2)] // keeps the option it used, although number 3 is better
        [InlineData(1)] // number 1 is no longer good enough
        public void GoodEnoughOptionIsAccepted(int last)
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "zero") }, 10,
                Numbered(1, 1), Numbered(2, 2), Numbered(3, 3));
            archetype.CognitiveSettings.AcceptGoodEnough = true;
            var options = archetype.DecisionOptions;
            var selected = Enumerable.Range(0, 30).Select(seed =>
            {
                LinearUniformRandom.SetSeed(seed);
                return SelectOnce(archetype, o => o.Id, options[last - 1], 2.0).Id;
            }).Distinct().OrderBy(id => id);

            Assert.Equal(last == 2 ? new[] { 2 } : new[] { 2, 3 }, selected);
        }

        [Fact]
        public void BestOptionIsTakenIfNoneIsGoodEnough()
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "zero") }, 10,
                Numbered(1, 1), Numbered(2, 2), Numbered(3, 3));
            archetype.CognitiveSettings.AcceptGoodEnough = true;
            Assert.Equal(3, SelectOnce(archetype, o => o.Id, archetype.DecisionOptions[0], 10.0).Id);
        }

        [Theory]
        [InlineData(false, 1)]
        [InlineData(false, 2)]
        [InlineData(true, 1)]
        [InlineData(true, 2)]
        public void ContentAgentsDoNotInnovate(bool acceptGoodEnough, int numberOfOptions)
        {
            var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "v") }, 10,
                Enumerable.Range(1, numberOfOptions).Select(i => Numbered(i, i * 10)).ToArray());
            archetype.CognitiveSettings.AcceptGoodEnough = acceptGoodEnough;
            var agent = new TestAgent("A1", archetype, archetype.DecisionOptions.ToArray(), o => 2 * o.Id);
            agent["v"] = 5.0; // stays the same, so the agent is not confident, but it does as well as before
            var algorithm = new TestAlgorithm(10, ProcessesConfiguration.GetProcessesConfiguration(CognitiveLevel.CL4),
                archetype, new[] { agent }, a => State(a, 5, 100, TestAlgorithm.Default));
            algorithm.Run();

            Assert.Equal(acceptGoodEnough, archetype.DecisionOptions.Count == numberOfOptions);
        }

        /// <summary>
        /// Runs satisficing for one agent and returns the selected option.
        /// </summary>
        /// <param name="average">The average of earlier results, or null if there are none.</param>
        private static DecisionOption SelectOnce(AgentArchetype archetype, Func<DecisionOption, double> influence,
            DecisionOption last, double? average)
        {
            var options = archetype.DecisionOptions.ToArray();
            var agent = new TestAgent("A1", archetype, options, influence);
            var goal = archetype.Goals[0];
            var prior = State(agent, 0, 100, TestAlgorithm.Default);
            var current = State(agent, 0, 100, TestAlgorithm.Default);
            var node = Iterations(new Dictionary<IAgent, AgentState> { [agent] = prior },
                new Dictionary<IAgent, AgentState> { [agent] = current });
            if (average.HasValue)
            {
                // the first result becomes the average
                archetype.CommonVariables["zero"] = average.Value;
                new AnticipatoryLearning().Execute(agent, node);
            }
            if (last != null) prior.DecisionOptionHistories[TestAlgorithm.Default].Activated.Add(last);

            new Satisficing().ExecutePartI(1, agent, node, new[] { goal }, options, TestAlgorithm.Default);
            return current.DecisionOptionHistories[TestAlgorithm.Default].Activated.Single();
        }

        #endregion

        #region Social learning

        [Fact]
        public void AgentLearnsFromConsultedNumberOfNeighbors()
        {
            Assert.Equal(3, LearnFromNeighbors(s => { }).Length);
            Assert.Single(LearnFromNeighbors(s => s.NeighborsConsulted = 1));
            Assert.Equal(2, LearnFromNeighbors(s => s.NeighborsConsulted = 2).Length);
            Assert.Equal(3, LearnFromNeighbors(s => s.NeighborsConsulted = 9).Length);
        }

        [Fact]
        public void SuccessfulNeighborsArePreferred()
        {
            var learned = Enumerable.Range(0, 20).Select(seed =>
            {
                LinearUniformRandom.SetSeed(seed);
                return LearnFromNeighbors(s => { s.NeighborsConsulted = 1; s.SuccessWeight = 100; }).Single();
            });
            Assert.All(learned, id => Assert.Equal(3, id)); // neighbor 3 has the highest goal value
        }

        [Fact]
        public void OnlySimilarNeighborsAreConsulted()
        {
            Assert.Equal(new[] { 2 }, LearnFromNeighbors(s =>
            {
                s.NeighborsConsulted = 3;
                s.SimilarityVariables = new[] { "kind" };
            }));
        }

        [Fact]
        public void KnownOptionIsNotCopiedUnderAnotherNumber()
        {
            Assert.Equal(new[] { 2, 3 }, LearnFromNeighbors(s => s.NeighborsConsulted = 3, ownValue: 1));
        }

        // host programs and pairing can connect the same agents more than once
        [Fact]
        public void NeighborListedTwiceIsConsultedOnce()
        {
            Assert.Equal(2, LearnFromNeighbors(
                s => { s.NeighborsConsulted = 2; s.SuccessWeight = 0.1; }, listTwice: true).Length);
        }

        /// <summary>
        /// Lets an agent learn from three neighbors, who used options 1, 2 and 3, and returns the learned ones.
        /// </summary>
        private static int[] LearnFromNeighbors(
            Action<CognitiveSettings> configure, double ownValue = 50, bool listTwice = false)
        {
            var goal = Goal("g", GoalTendency.Maximize, "v");
            var archetype = Archetype(new[] { goal }, 10,
                Numbered(1, 1), Numbered(2, 2), Numbered(3, 3), Numbered(4, ownValue));
            configure(archetype.CognitiveSettings);
            var options = archetype.DecisionOptions;
            var agent = new TestAgent("A0", archetype, new[] { options[3] });
            agent["kind"] = "b";
            agent["v"] = 0.0;
            var prior = new Dictionary<IAgent, AgentState> { [agent] = State(agent, 0, 100, TestAlgorithm.Default) };
            var current = new Dictionary<IAgent, AgentState> { [agent] = State(agent, 0, 100, TestAlgorithm.Default) };
            var neighbors = Enumerable.Range(1, 3).Select(i =>
            {
                var neighbor = new TestAgent("A" + i, archetype, new[] { options[i - 1] });
                neighbor["kind"] = i == 2 ? "b" : "a";
                neighbor["v"] = i * 10.0;
                neighbor.ConnectTo(agent);
                if (listTwice) agent.ConnectedAgents.Add(neighbor);
                prior[neighbor] = State(neighbor, 0, 100, TestAlgorithm.Default);
                prior[neighbor].DecisionOptionHistories[TestAlgorithm.Default].Activated.Add(options[i - 1]);
                current[neighbor] = State(neighbor, 0, 100, TestAlgorithm.Default);
                return neighbor;
            }).ToArray();
            var node = Iterations(prior, current);
            foreach (var neighbor in neighbors) new AnticipatoryLearning().Execute(neighbor, node);

            new SocialLearning().Execute(agent, node, options[0].ParentLayer);
            return agent.AssignedDecisionOptions.Select(o => o.Id).Where(id => id != 4).OrderBy(id => id).ToArray();
        }

        #endregion

        #region Collective actions

        [Fact]
        public void AgentsStopTryingWhenNeighborsDoNotJoin()
        {
            var byDefault = CountCooperation(s => { }, periodsOfRefusal: 60).Failed;
            var withExperience = CountCooperation(s => s.ExperienceBasedCooperation = true, 60).Failed;
            Assert.True(withExperience < byDefault / 2, $"{withExperience} failed attempts, {byDefault} by default");
        }

        [Fact]
        public void AgentsForgive()
        {
            var final = CountCooperation(s => s.ExperienceBasedCooperation = true, 20).FinalParticipants;
            var withoutForgiveness = CountCooperation(
                s => { s.ExperienceBasedCooperation = true; s.ForgivenessRate = 0; }, 20).FinalParticipants;
            Assert.True(final > 70, $"{final} of 80 agents take part");
            Assert.True(withoutForgiveness < 40, $"{withoutForgiveness} of 80 agents take part without forgiveness");
        }

        [Fact]
        public void AgentsAlwaysCooperateWithReliableNeighbors()
        {
            var result = CountCooperation(s => s.ExperienceBasedCooperation = true, 0);
            Assert.Equal(0, result.Failed);
            Assert.Equal(80, result.FinalParticipants);
        }

        [Fact]
        public void CollectiveActionNeverGoesAheadWithTooFewParticipants()
        {
            // In a chain, the agent in the middle can be counted before it withdraws
            for (int seed = 0; seed < 50; seed++)
            {
                LinearUniformRandom.SetSeed(seed);
                var archetype = Archetype(new[] { Goal("g", GoalTendency.Maximize, "zero") }, 10,
                    Numbered(1, 1), Numbered(2, 2, 3));
                archetype.CognitiveSettings.ExperienceBasedCooperation = true;
                archetype.CognitiveSettings.MinimumWillingness = 1;
                var agents = Enumerable.Range(0, 3).Select(i => new TestAgent("A" + i, archetype,
                    archetype.DecisionOptions.ToArray(), o => i == 0 && o.Id == 1 ? 5 : o.Id)).ToArray();
                agents[0].ConnectTo(agents[1]);
                agents[1].ConnectTo(agents[2]);
                var algorithm = new TestAlgorithm(2, ProcessesConfiguration.GetProcessesConfiguration(CognitiveLevel.CL1),
                    archetype, agents, a => State(a, 0, 1, TestAlgorithm.Default));
                algorithm.Run();

                Assert.All(agents, a => Assert.Equal(1.0, (double)a["x"]));
            }
        }

        /// <summary>
        /// Runs groups of four, where three have to take part and two refuse at first.
        /// </summary>
        private static (int Failed, int FinalParticipants) CountCooperation(
            Action<CognitiveSettings> configure, int periodsOfRefusal)
        {
            LinearUniformRandom.SetSeed(1);
            var goal = Goal("g", GoalTendency.Maximize, "v");
            var archetype = Archetype(new[] { goal }, 10, Numbered(1, 1), Numbered(2, 2, 3));
            configure(archetype.CognitiveSettings);
            var options = archetype.DecisionOptions.ToArray();
            var agents = Enumerable.Range(0, 80).Select(i =>
            {
                var agent = new TestAgent("A" + i, archetype, options,
                    o => o.Id == 2 ? 10 : i % 4 < 2 && periodsOfRefusal > 0 ? 12 : 8);
                agent["v"] = 0.0;
                return agent;
            }).ToArray();
            for (int i = 0; i < agents.Length; i++)
                for (int j = i + 1; j < agents.Length && j / 4 == i / 4; j++)
                    agents[i].ConnectTo(agents[j]);

            var failed = 0;
            var algorithm = new TestAlgorithm(61, ProcessesConfiguration.GetProcessesConfiguration(CognitiveLevel.CL2),
                archetype, agents, a => State(a, 0, 100, TestAlgorithm.Default));
            algorithm.BeforeIteration = iteration =>
            {
                if (iteration == 1) return;
                for (int i = 0; i < agents.Length; i++)
                {
                    var refuses = i % 4 < 2 && iteration <= periodsOfRefusal;
                    if (!refuses) agents[i].AnticipationInfluence[options[0]][goal] = 8;
                    double x = agents[i]["x"];
                    agents[i]["v"] = x == 2 ? 10.0 : refuses ? 12.0 : 8.0;
                    // the agent only blocks an action that it tried or was not willing to consider
                    if (x == 1 && !refuses) failed += algorithm.CountTried(agents[i], options[1]);
                }
            };
            algorithm.Run();
            return (failed, agents.Count(a => (double)a["x"] == 2));
        }

        #endregion

        private static DecisionOption Numbered(int id, double value, int requiredParticipants = 0)
        {
            var option = Option(value, requiredParticipants);
            option.Id = id;
            return option;
        }
    }
}
