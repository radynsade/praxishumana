namespace PraxisHumana.Simulation.Command;

public sealed record PlayerCommand(
	byte PlayerId,
	IGameCommand Command
);
