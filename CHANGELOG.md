# Changelog

All notable changes to the SOSIEL Algorithm project will be documented in this file.
This project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## 3.2.0 - Dec 30 2026

### New features

All of these are optional settings of an agent archetype (AgentArchetype.CognitiveSettings) and are off by default.
Results of existing models don't change unless a setting is turned on. Programs that use the library have to set them,
for example from their input files.

- Gradual learning: InfluenceLearningRate blends the latest result of a decision option with earlier experience.
- Shared credit: ShareCredit divides a result among all decision options that were used for the goal.
- Exploration: ExplorationProbability makes agents sometimes try another matching decision option.
- Selective social learning: NeighborsConsulted limits how many neighbors an agent learns from in an iteration.
  SuccessWeight, SimilarityVariables and UseReliabilityInLearning decide who is preferred. Decision options that the
  agent already has under another number are not copied.
- Experience-based cooperation: ExperienceBasedCooperation makes agents less willing to consider a collective action
  if neighbors did not take part before. ReliabilityRate, ForgivenessRate and MinimumWillingness adjust it.
  Agents with this setting also recheck the number of participants until nobody withdraws, and decide by their own goals
  after a neighbor signals a collective action.
- Accepting good enough: AcceptGoodEnough makes agents take the first good enough decision option instead of the best
  one. Agents whose last option is still good enough stay confident and don't innovate. AspirationRate adjusts how fast
  their standard follows results.

## 3.1.0 - Dec 30 2026

### New features

- Runs can be repeated: LinearUniformRandom.SetSeed sets the seed of all random numbers used by the algorithm.
  Call it before agents are initialized.

### Bug fixes

- (changes results) Goal prioritizing now makes the importance levels of an agent's goals add up to 1. Previously the
  raised importance of goals the agent is not confident about was not normalized, so the total could keep growing.
- (changes results) Goal prioritizing now starts from the initial importance levels in every iteration. Previously it
  started from the adjusted levels of the prior iteration, so adjustments built up and were never undone.
- (changes results) Goals with the tendencies EqualToOrAboveFocalValue and MaintainAtValue now compare the goal values
  decision options are expected to lead to. EqualToOrAboveFocalValue prefers the closest value at or above the focal
  value, or the highest value if none reaches it. MaintainAtValue prefers the closest value. Previously the option with
  the lowest anticipated influence was preferred.
- (changes results) Agents now keep choosing decision options for these goals after the focal value is reached, unless
  the goal is cumulative.
- Fixed crash in counterfactual thinking after an agent learned a decision option from a neighbour.
- Fixed crash in social learning when a neighbour no longer has the decision option it activated.
- Fixed crash in signaling when a collective action has no scope.
- Fixed crash in satisficing when a signaled collective action replaces a decision option of an agent that is
  reconsidering its choice.
- Fixed crash when debug logging is enabled and innovation does not produce a decision option.
- Fixed crashes when a data set is added after the first iteration, and when a decision option in use on another
  data set is replaced by a signaled collective action.

### Other changes

- Added regression tests, see the "tests" directory.
- The post-build script now runs on Windows only.

## 3.0.0 - May XX 2021

### New features

- Logging with NLog. To enable, put configuration file NLog.config into the working directory.
  Sample NLog.config file is availble in the "src" directory.

### Bug fixes

- (breaking) Fixed counterfactual thinking process implementation.

### Other changes

- Code fomatting.
- Upgraded Newtonsoft.Json to the version 13.0.1.

## 2.4.6 - Mar 09 2021

### Bug fixes

- Fixed CSV parsing

### Other changes

- Upgraded CsvHelper to the version 12.2.3.
