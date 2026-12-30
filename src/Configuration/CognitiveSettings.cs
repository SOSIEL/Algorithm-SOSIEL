// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2026 SOSIEL Inc. All rights reserved.

using System.Collections.Generic;

using SOSIEL.Exceptions;

namespace SOSIEL.Configuration
{
    /// <summary>
    /// Optional changes to how agents of an archetype learn, decide and cooperate.
    /// With the default values, agents behave as they did in version 3.1.0.
    /// </summary>
    public class CognitiveSettings
    {
        private double _influenceLearningRate = 1;
        private int _neighborsConsulted;
        private double _successWeight;
        private IReadOnlyList<string> _similarityVariables = new string[0];
        private double _aspirationRate = 0.3;
        private double _explorationProbability;
        private double _reliabilityRate = 0.3;
        private double _forgivenessRate = 0.1;
        private double _minimumWillingness = 0.05;

        #region Anticipatory learning

        /// <summary>
        /// How much the latest result counts when an anticipated influence is updated, above 0 and up to 1.
        /// 1 replaces the influence with the latest result. The first own result of a decision option that was
        /// invented or learned during the run always replaces its influence. Used from cognitive level 2.
        /// </summary>
        public double InfluenceLearningRate
        {
            get => _influenceLearningRate;
            set => _influenceLearningRate = Rate(nameof(InfluenceLearningRate), value);
        }

        /// <summary>
        /// Divides the difference between the actual and the anticipated result among all decision options that were used
        /// for the goal, instead of crediting each of them with the full result. An anticipated influence is then what
        /// the option adds to the result. Used from cognitive level 2.
        /// </summary>
        public bool ShareCredit { get; set; }

        #endregion

        #region Social learning

        /// <summary>
        /// Number of neighbors to learn from in each iteration and decision option layer. 0 means all neighbors.
        /// The three settings below, which decide who is chosen, have an effect only if it is above 0.
        /// Used from cognitive level 3.
        /// </summary>
        public int NeighborsConsulted
        {
            get => _neighborsConsulted;
            set => _neighborsConsulted = value >= 0
                ? value : throw new InputParameterException(nameof(NeighborsConsulted), "it can't be negative");
        }

        /// <summary>
        /// How strongly agents prefer neighbors with better results, 0 or more. 0 ignores results.
        /// </summary>
        public double SuccessWeight
        {
            get => _successWeight;
            set => _successWeight = value >= 0 && !double.IsInfinity(value)
                ? value : throw new InputParameterException(nameof(SuccessWeight), "it has to be 0 or more");
        }

        /// <summary>
        /// Names of the agent variables that make neighbors similar. A neighbor is chosen in proportion to the share of
        /// them that have equal values, and never if none do. An empty list ignores similarity.
        /// </summary>
        public IReadOnlyList<string> SimilarityVariables
        {
            get => _similarityVariables;
            set => _similarityVariables = value ?? new string[0];
        }

        /// <summary>
        /// Prefers neighbors who took part in collective actions before. Needs <see cref="ExperienceBasedCooperation"/>.
        /// </summary>
        public bool UseReliabilityInLearning { get; set; }

        #endregion

        #region Satisficing

        /// <summary>
        /// Makes agents take the first decision option that is good enough, starting with the one used in the prior
        /// iteration, instead of the best one. Agents whose last option is still good enough stay confident in
        /// counterfactual thinking and don't innovate. Used from cognitive level 2.
        /// </summary>
        public bool AcceptGoodEnough { get; set; }

        /// <summary>
        /// How fast the running average of results that defines "good enough" follows the latest result,
        /// above 0 and up to 1.
        /// </summary>
        public double AspirationRate
        {
            get => _aspirationRate;
            set => _aspirationRate = Rate(nameof(AspirationRate), value);
        }

        /// <summary>
        /// Probability of using another matching decision option instead of the selected one, from 0 to 1.
        /// Collective actions are never explored. Useful from cognitive level 2.
        /// </summary>
        public double ExplorationProbability
        {
            get => _explorationProbability;
            set => _explorationProbability = Share(nameof(ExplorationProbability), value);
        }

        #endregion

        #region Collective actions

        /// <summary>
        /// Makes the willingness to consider a collective action depend on how often neighbors took part before.
        /// </summary>
        public bool ExperienceBasedCooperation { get; set; }

        /// <summary>
        /// How fast the reliability of a neighbor follows the latest experience, above 0 and up to 1.
        /// </summary>
        public double ReliabilityRate
        {
            get => _reliabilityRate;
            set => _reliabilityRate = Rate(nameof(ReliabilityRate), value);
        }

        /// <summary>
        /// How fast the reliability of a neighbor returns to full in iterations without new experience, from 0 to 1.
        /// </summary>
        public double ForgivenessRate
        {
            get => _forgivenessRate;
            set => _forgivenessRate = Share(nameof(ForgivenessRate), value);
        }

        /// <summary>
        /// Lowest probability of considering a collective action, from 0 to 1.
        /// </summary>
        public double MinimumWillingness
        {
            get => _minimumWillingness;
            set => _minimumWillingness = Share(nameof(MinimumWillingness), value);
        }

        #endregion

        /// <summary>
        /// Indicates if any setting changes how a decision option is selected from the matching ones.
        /// </summary>
        internal bool ChangesSelection => ShareCredit || AcceptGoodEnough || ExplorationProbability > 0;

        private static double Rate(string name, double value)
        {
            if (value > 0 && value <= 1) return value;
            throw new InputParameterException(name, "it has to be above 0 and up to 1");
        }

        private static double Share(string name, double value)
        {
            if (value >= 0 && value <= 1) return value;
            throw new InputParameterException(name, "it has to be from 0 to 1");
        }
    }
}
