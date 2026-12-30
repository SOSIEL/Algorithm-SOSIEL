// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2021 SOSIEL Inc. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

using SOSIEL.Entities;
using SOSIEL.Enums;

namespace SOSIEL.Processes
{
    public abstract class VolatileProcess
    {
        protected object SpecificLogic(GoalState goalState, object customData = null)
        {
            switch (goalState.Goal.Tendency)
            {
                case GoalTendency.EqualToOrAboveFocalValue: return EqualToOrAboveFocalValue(goalState, customData);
                case GoalTendency.Maximize: return Maximize(goalState, customData);
                case GoalTendency.Minimize: return Minimize (goalState, customData);
                case GoalTendency.MaintainAtValue: return MaintainAtValue (goalState, customData);
                default: throw new Exception("Unsupported goal tendency");
            }
        }

        /// <summary>
        /// Checks if the agent has to choose a decision option for a goal with a focal value.
        /// Cumulative goals keep their value once it is reached, so nothing has to be done.
        /// All other goals start over in every iteration and need a decision even if they were attained.
        /// </summary>
        protected static bool IsDecisionRequired(Goal goal, double currentValue, double focalValue)
        {
            if (!goal.IsCumulative) return true;
            return goal.Tendency == GoalTendency.EqualToOrAboveFocalValue
                ? currentValue < focalValue
                : currentValue != focalValue;
        }

        /// <summary>
        /// Selects decision options that best meet a goal with a focal value, comparing the values
        /// they are expected to lead to. EqualToOrAboveFocalValue goals prefer the closest value at or above
        /// the focal value, and if there is none, the highest one. MaintainAtValue goals prefer the closest value.
        /// </summary>
        protected static DecisionOption[] SelectBestForFocalValue(
            DecisionOption[] decisionOptions,
            Dictionary<DecisionOption, Dictionary<Goal, double>> anticipatedInfluences,
            Goal goal, double currentValue, double focalValue)
        {
            // Rounding errors must not make an option that reaches the focal value look like one that misses it
            var tolerance = 1e-9 * Math.Max(1, Math.Abs(focalValue));

            return decisionOptions
                .GroupBy(r =>
                {
                    // Anticipated influence is a change of the goal value for cumulative goals,
                    // and the goal value itself for all other goals
                    var influence = anticipatedInfluences[r][goal];
                    var difference = (goal.IsCumulative ? currentValue + influence : influence) - focalValue;
                    return new
                    {
                        IsMissed = goal.Tendency == GoalTendency.EqualToOrAboveFocalValue && difference < -tolerance,
                        Distance = Math.Abs(difference)
                    };
                })
                .OrderBy(g => g.Key.IsMissed).ThenBy(g => g.Key.Distance)
                .First()
                .ToArray();
        }

        protected abstract object EqualToOrAboveFocalValue(GoalState goalState, object customData);
        protected abstract object Maximize(GoalState goalState, object customData);
        protected abstract object Minimize(GoalState goalState, object customData);
        protected abstract object MaintainAtValue(GoalState goalState, object customData);
    }
}
