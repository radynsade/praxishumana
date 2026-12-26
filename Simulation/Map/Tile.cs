namespace PraxisHumana.Simulation.Map;

public readonly struct Tile(int elevation) {
	public const int MetersPerStep = 250;

	/// <summary>Signed steps from sea level. Zero belongs to the sea.</summary>
	public int Elevation { get; } = elevation;

	/// <summary>Height relative to sea level in meters, negative below sea level.</summary>
	public long ElevationMeters => (long) Elevation * MetersPerStep;

	public Landscape Landscape => Elevation switch {
		<= 0 => Landscape.Sea,
		1 => Landscape.Plain,
		2 => Landscape.Hill,
		_ => Landscape.Mountain,
	};
}
