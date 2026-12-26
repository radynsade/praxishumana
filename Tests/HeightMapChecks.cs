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
	for (int y = 0; y < height; y++) {
		for (int x = 0; x < width; x++) {
			double h = map[x, y];
			Check(h == repeat[x, y], "Seed or original samples changed");
			Check(h >= 0 && h <= 1, "Out of range");
			Check((low[x, y].Landscape == Landscape.Sea) == (h <= 0.4), "Low sea mismatch");
			Check((high[x, y].Landscape == Landscape.Sea) == (h <= 0.6), "High sea mismatch");
			Check(low[x, y].Elevation >= high[x, y].Elevation, "Elevation increased");
		}
	}
}

var baseMap = HeightMap.Generate(512, 512, 42, hillStrength: 0, ridgeStrength: 0);
var terrain = HeightMap.Generate(512, 512, 42);
var hills = HeightMap.Generate(512, 512, 42, ridgeStrength: 0);
var ridges = HeightMap.Generate(512, 512, 42, hillStrength: 0);
var grid = terrain.ToGrid(0.5);
bool hasHills = false, hasMountains = false, hasNewLand = false, hasUnderwaterRelief = false;
for (int y = 0; y < terrain.Height; y++) {
	for (int x = 0; x < terrain.Width; x++) {
		double h = baseMap[x, y];
		double withHills = hills[x, y];
		double withRidges = ridges[x, y];
		double combined = terrain[x, y];
		Check(h <= combined && combined <= 1, "Invalid final height");
		Check(Math.Abs(combined - Math.Min(1, withHills + withRidges - h)) < 1e-12, "Layer interaction");
		hasNewLand |= h <= 0.5 && grid[x, y].Elevation > 0;
		hasUnderwaterRelief |= h < combined && combined < 0.5 && grid[x, y].Elevation < 0;
		hasHills |= withHills > h && grid[x, y].Landscape == Landscape.Hill;
		hasMountains |= withRidges > h && grid[x, y].Landscape == Landscape.Mountain;
	}
}
Check(hasNewLand && hasUnderwaterRelief, "Expected relief above and below the original shoreline");
Check(hasHills && hasMountains, "Expected both hills and mountain ranges");

var uniform = HeightMap.Generate(512, 512, 42, regionalVariation: 0);
var partial = HeightMap.Generate(512, 512, 42, regionalVariation: 0.5);
bool flatRegion = false, ruggedRegion = false;
for (int y = 0; y < terrain.Height; y++) {
	for (int x = 0; x < terrain.Width; x++) {
		double h = terrain[x, y];
		double original = uniform[x, y];
		Check(h <= original, "Regional variation exceeded uniform relief");
		if (original < 1)
			Check(Math.Abs(partial[x, y] - (h + original) / 2) < 1e-12, "Incorrect regional blend");
		if (original - baseMap[x, y] > 0.01) {
			flatRegion |= h == baseMap[x, y];
			ruggedRegion |= h == original;
		}
	}
}
Check(flatRegion && ruggedRegion, "Expected both suppressed and full relief");
foreach (double variation in new[] { -0.1, 1.1, double.NaN }) {
	try {
		HeightMap.Generate(1, 1, 42, regionalVariation: variation);
		throw new Exception("Invalid regional variation accepted");
	} catch (ArgumentOutOfRangeException e) when (e.ParamName == "regionalVariation") {
	}
}

var unwarped = HeightMap.Generate(32, 32, 17, warpStrength: 0);
var warped = HeightMap.Generate(32, 32, 17);
Check(warped[16, 16] != unwarped[16, 16], "Warp did not affect terrain");
foreach (double strength in new[] { -1, double.NaN, double.PositiveInfinity }) {
	try {
		HeightMap.Generate(1, 1, 42, warpStrength: strength);
		throw new Exception("Invalid warp strength accepted");
	} catch (ArgumentOutOfRangeException e) when (e.ParamName == "warpStrength") {
	}
}

var single = HeightMap.Generate(1, 1, 42, hillStrength: 0, ridgeStrength: 0, warpStrength: 0);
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
