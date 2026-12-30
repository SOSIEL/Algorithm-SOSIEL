// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2021 SOSIEL Inc. All rights reserved.

using System.Collections.Generic;

namespace SOSIEL.Entities
{
    public class DecisionOptionHistory
    {
        public List<DecisionOption> Matched { get; private set; }
        public List<DecisionOption> Activated { get; private set; }
        public List<DecisionOption> Blocked { get; private set; }

        /// <summary>
        /// Collective actions that the agent selected, even if they were blocked later.
        /// </summary>
        internal List<DecisionOption> Attempted { get; private set; }

        /// <summary>
        /// Collective actions that the agent already decided to consider or not to consider.
        /// </summary>
        internal List<DecisionOption> Considered { get; private set; }

        public DecisionOptionHistory()
        {
            Matched = new List<DecisionOption>();
            Activated = new List<DecisionOption>();
            Blocked = new List<DecisionOption>();
            Attempted = new List<DecisionOption>();
            Considered = new List<DecisionOption>();
        }

        public DecisionOptionHistory(
            IEnumerable<DecisionOption> matched,
            IEnumerable<DecisionOption> activated,
            IEnumerable<DecisionOption> blocked = null
        ) : this()
        {
            Matched.AddRange(matched);
            Activated.AddRange(activated);
            if (blocked != null) Blocked.AddRange(blocked);
        }

        public DecisionOptionHistory CreateCopy()
        {
            var copy = new DecisionOptionHistory(Matched, Activated, Blocked);
            copy.Attempted.AddRange(Attempted);
            copy.Considered.AddRange(Considered);
            return copy;
        }
    }
}
