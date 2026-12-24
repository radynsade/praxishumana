using System;
using System.Collections.Generic;
using Arch.Core;
using PraxisHumana.Simulation.Command;

namespace PraxisHumana.Simulation;

public sealed class Simulation : IDisposable {
	private readonly World world = World.Create();

	public long Tick {
		get;
		private set;
	}

	public void Step(IReadOnlyList<PlayerCommand> commands) {
		Tick++;
	}

	public void Dispose() {
		world.Dispose();
	}
}
