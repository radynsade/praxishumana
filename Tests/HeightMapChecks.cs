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
			Check(h == repeat[x, y], "Seed or original samples changed");
			Check(h >= 0 && h <= 1, "Out of range");
			min = Math.Min(min, h);
			max = Math.Max(max, h);
			Check((low[x, y].Landscape == Landscape.Sea) == (h <= 0.4), "Low sea mismatch");
			Check((high[x, y].Landscape == Landscape.Sea) == (h <= 0.6), "High sea mismatch");
			Check(low[x, y].Elevation >= high[x, y].Elevation, "Elevation increased");
		}
	}
	Check(width * height == 1 ? min == 0.5 : min == 0 && max == 1, "Normalization failed");
}

var single = HeightMap.Generate(1, 1, 42);
foreach (var (sea, level, landscape) in new[] {
	(0.75, -2, Landscape.Sea), (0.5, 0, Landscape.Sea), (0.499, 1, Landscape.Plain),
	(0.375, 1, Landscape.Plain), (0.25, 2, Landscape.Hill), (0.0, 4, Landscape.Mountain)
}) {
	var tile = single.ToGrid(sea, 0.125)[0, 0];
	Check(tile.ElevationMeters == level * 250L, "Elevation in meters mismatch");
	Check(tile.Elevation == level && tile.Landscape == landscape, "Step boundary mismatch");
}
Console.WriteLine("Height map checks passed.");
