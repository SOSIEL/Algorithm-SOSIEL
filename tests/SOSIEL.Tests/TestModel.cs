// SPDX-License-Identifier: LGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;

using SOSIEL.Algorithm;
using SOSIEL.Configuration;
using SOSIEL.Entities;
using SOSIEL.Enums;
using SOSIEL.Helpers;

namespace SOSIEL.Tests
{
    class TestAgent : Agent
    {
        public TestAgent(string id, AgentArchetype archetype, IEnumerable<DecisionOption> options,
            Func<DecisionOption, double> influence = null)
        {
            Id = id;
            Archetype = archetype;
            this[SosielVariables.IsActive] = true;
            AssignedGoals.AddRange(archetype.Goals);
            foreach (var option in options)
                AssignNewDecisionOption(option, archetype.Goals.ToDictionary(g => g, g => influence?.Invoke(option) ?? 0));
        }

        public void ConnectTo(TestAgent other)
        {
            if (other == this || ConnectedAgents.Contains(other)) return;
            ConnectedAgents.Add(other);
            other.ConnectedAgents.Add(this);
        }
    }

    class TestDataSet : IDataSet
    {
        public string Name { get; set; }
    }

    /// <summary>
    /// Minimal model: one mental model with one layer, whose decision options set the variable "x".
    /// </summary>
    class TestAlgorithm : SosielAlgorithm
    {
        public static readonly IDataSet Default = new TestDataSet { Name = "default" };

        private readonly Func<Dictionary<IAgent, AgentState>> _createState;

        public Action<int> BeforeIteration { get; set; }

        public ICollection<IDataSet> DataSets { get; set; } = new List<IDataSet>();

        public int CompletedIterations { get; private set; }

        public TestAlgorithm(int iterations, ProcessesConfiguration configuration, AgentArchetype archetype,
            TestAgent[] agents, Func<TestAgent, AgentState> createState)
            : base(iterations, configuration, Default, null)
        {
            agentList = new AgentList(agents.Cast<IAgent>().ToList(), new List<AgentArchetype> { archetype });
            _createState = () => agents.ToDictionary(a => (IAgent)a, createState);
            probabilities.AddProbabilityTable(SosielProbabilityTables.GeneralProbabilityTable,
                new ProbabilityTable<int>(Enumerable.Range(1, 10).ToDictionary(i => i, i => 1.0 / i)));
        }

        public void Run() => RunSosiel(DataSets);

        protected override void InitializeAgents() { }

        protected override Dictionary<IAgent, AgentState> InitializeFirstIterationState() => _createState();

        /// <summary>
        /// Counts how often the agent selected the collective action in the last iteration but had to give it up.
        /// </summary>
        public int CountTried(IAgent agent, DecisionOption option) =>
            iterations.Last.Value[agent].DecisionOptionHistories.Values.Count(
                h => h.Attempted.Contains(option) && !h.Activated.Contains(option));

        protected override void PreIterationCalculations(int iteration) => BeforeIteration?.Invoke(iteration);

        protected override void PostIterationStatistic(int iteration) => CompletedIterations = iteration;
    }

    static class TestModel
    {
        public static Goal Goal(string name, GoalTendency tendency, string variable, bool isCumulative = false) =>
            new Goal { Name = name, Tendency = tendency, ReferenceVariable = variable, IsCumulative = isCumulative };

        public static DecisionOption Option(double value, int requiredParticipants = 0, string scope = null) =>
            new DecisionOption
            {
                ParentMentalModelId = 1,
                ParentDecisionOptionLayerId = 1,
                RequiredParticipants = requiredParticipants,
                Scope = scope,
                Antecedent = new[] { new DecisionOptionAntecedentPart("one", "==", 1) },
                Consequent = new DecisionOptionConsequent("x", value)
            };

        public static AgentArchetype Archetype(Goal[] goals, int maxOptions, params DecisionOption[] options)
        {
            var archetype = new AgentArchetype("A") { NamePrefix = "A" };
            archetype.CommonVariables["one"] = 1;
            archetype.CommonVariables["zero"] = 0.0;
            archetype.Goals.AddRange(goals);
            archetype.MentalModels["1"] = new MentalModelConfiguration
            {
                AssociatedWith = goals.Select(g => g.Name).ToArray(),
                Layer = new Dictionary<string, DecisionOptionLayerConfiguration>
                {
                    ["1"] = new DecisionOptionLayerConfiguration
                    {
                        Modifiable = true,
                        MaxNumberOfDecisionOptions = maxOptions,
                        ConsequentValueInterval = new[] { 0.0, 100.0 },
                        ConsequentPrecisionDigitsAfterDecimalPoint = 2,
                        ConsequentRelationshipSign = goals.ToDictionary(g => g.Name, g => "+")
                    }
                }
            };
            archetype.DecisionOptions.AddRange(options);
            _ = archetype.MentalProto; // links decision options to their layer
            return archetype;
        }

        public static AgentState State(TestAgent agent, double value, double focalValue, params IDataSet[] dataSets)
        {
            var state = AgentState.Create(agent.Archetype.IsDataSetOriented);
            foreach (var goal in agent.AssignedGoals)
            {
                state.GoalStates.Add(goal, new GoalState(
                    goal, agent, value, focalValue, 1.0 / agent.AssignedGoals.Count, 0, 100, null, null));
            }
            foreach (var dataSet in dataSets)
                state.DecisionOptionHistories.Add(dataSet, new DecisionOptionHistory());
            return state;
        }

        public static LinkedListNode<Dictionary<IAgent, AgentState>> Iterations(
            params Dictionary<IAgent, AgentState>[] states) =>
            new LinkedList<Dictionary<IAgent, AgentState>>(states).Last;
    }
}
