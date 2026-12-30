// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (C) 2021 SOSIEL Inc. All rights reserved.

using System;

namespace SOSIEL.Randoms
{
    /// <summary>
    /// Source of all random numbers used by the algorithm. It is shared by all algorithm instances in the process.
    /// </summary>
    public sealed class LinearUniformRandom
    {
        private static Random _random = new Random();

        public static Random Instance { get => _random; }

        private LinearUniformRandom() { }

        /// <summary>
        /// Restarts the random number sequence from the given seed. Runs of the same model that start with the same
        /// seed produce the same results. Call it once per run, before agents are initialized.
        /// Without it, every run uses a different sequence.
        /// </summary>
        /// <param name="seed">The seed.</param>
        public static void SetSeed(int seed)
        {
            _random = new Random(seed);
        }
    }
}
