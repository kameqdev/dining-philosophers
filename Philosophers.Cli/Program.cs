using Philosophers.Core;
using Philosophers.Core.Strategies;

var cfg = new SimulationConfig(5, TimeSpan.FromSeconds(10), WorkloadProfile.HighContention);

using var strategy = new NaiveStrategy();

var result = SimulationRunner.Run(cfg, strategy);
Console.WriteLine(result);
