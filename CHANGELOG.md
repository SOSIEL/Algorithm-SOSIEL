# Changelog

All notable changes to the SOSIEL Algorithm project will be documented in this file.
This project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## Unreleased

### Bug fixes

- (changes results) Goals with the tendencies EqualToOrAboveFocalValue and MaintainAtValue now prefer the decision
  option which is expected to bring the goal value closest to the focal value. Previously the option with the lowest
  anticipated influence was preferred.
- Fixed crash in counterfactual thinking after an agent learned a decision option from a neighbour.
- Fixed crash in social learning when a neighbour no longer has the decision option it activated.
- Fixed crash in signaling when a collective action has no scope.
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
