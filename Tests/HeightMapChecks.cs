using System;
using PraxisHumana.Simulation.Map;

static void Check(bool condition, string message) {
	if (!condition)
		throw new Exception(message);
}

foreach (var (width, height) in new[] { (1, 1), (1, 37), (32, 1), (96, 64), (73, 99) }) {
	var map = HeightMap.Generate(width, height, 42);
	var repeat = HeightMap.Generate(width, height, 42);
	var low = map.ToGrid(0.4);
	var high = map.ToGrid(0.6);
	double min = 1, max = 0;
	for (int y = 0; y < height; y++) {
		for (int x = 0; x < width; x++) {
			double h = map[x, y];
			Check(map.GetHeight(x, y, 0.4) == repeat.GetHeight(x, y, 0.4), "Relief changed for the same seed");
			Check(h == repeat[x, y], "Seed or original samples changed");
			Check(h >= 0 && h <= 1, "Out of range");
			min = Math.Min(min, h);
			max = Math.Max(max, h);
			Check((low[x, y].Landscape == Landscape.Sea) == (h <= 0.4), "Low sea mismatch");
			Check((high[x, y].Landscape == Landscape.Sea) == (h <= 0.6), "High sea mismatch");
			Check(low[x, y].Elevation >= high[x, y].Elevation, "Elevation increased");
		}
	}
	Check(min > 0 && max < 1, "Seed 42 should not stretch to the full range");
}

var terrain = HeightMap.Generate(512, 512, 42);
var hills = HeightMap.Generate(512, 512, 42, ridgeStrength: 0);
var ridges = HeightMap.Generate(512, 512, 42, hillStrength: 0);
var grid = terrain.ToGrid(0.5);
bool hasHills = false, hasMountains = false;
for (int y = 0; y < terrain.Height; y++) {
	for (int x = 0; x < terrain.Width; x++) {
		double h = terrain[x, y];
		double withHills = hills.GetHeight(x, y, 0.5);
		double withRidges = ridges.GetHeight(x, y, 0.5);
		double combined = terrain.GetHeight(x, y, 0.5);
		Check(h == hills[x, y] && h == ridges[x, y], "Base noise changed");
		Check(h <= combined && combined <= 1, "Invalid final height");
		Check(Math.Abs(combined - Math.Min(1, withHills + withRidges - h)) < 1e-12, "Layer interaction");
		if (h <= 0.5)
			Check(combined == h, "Seabed changed");
		hasHills |= withHills > h && grid[x, y].Landscape == Landscape.Hill;
		hasMountains |= withRidges > h && grid[x, y].Landscape == Landscape.Mountain;
	}
}
Check(hasHills && hasMountains, "Expected both hills and mountain ranges");

var single = HeightMap.Generate(1, 1, 42, hillStrength: 0, ridgeStrength: 0);
// On a 1x1 map each layer draws four samples. The origin uses only the first.
var random = new Random(42);
double weightedSum = 0;
foreach (double weight in new[] { 1.00, 0.60, 0.35, 0.25, 0.18, 0.12, 0.08, 0.04 }) {
	weightedSum += weight * random.NextDouble();
	for (int i = 0; i < 3; i++)
		random.NextDouble();
}
double origin = single[0, 0];
Check(Math.Abs(origin - weightedSum / 2.62) < 1e-12, "Expected amplitude-weighted mean");

foreach (var (delta, level, landscape) in new[] {
	(-0.125, -2, Landscape.Sea), (0.0, 0, Landscape.Sea), (0.001, 1, Landscape.Plain),
	(0.0625, 1, Landscape.Plain), (0.125, 2, Landscape.Hill), (0.25, 4, Landscape.Mountain)
}) {
	var tile = single.ToGrid(origin - delta, 0.0625)[0, 0];
	Check(tile.ElevationMeters == level * 250L, "Elevation in meters mismatch");
	Check(tile.Elevation == level && tile.Landscape == landscape, "Step boundary mismatch");
}
Console.WriteLine("Height map checks passed.");
