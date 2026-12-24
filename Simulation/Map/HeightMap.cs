using System;

namespace PraxisHumana.Simulation.Map;

/// <summary>Normalized relief sampled at the centers of the odd-r hexes in Grid.</summary>
public sealed class HeightMap {
	private readonly double[,] heights;

	public int Width => heights.GetLength(1);

	public int Height => heights.GetLength(0);

	public double this[int x, int y] => heights[y, x];

	// Scale - distance between randomly generated cells.
	// Remaining cells are calculated smoothly between them.
	// Amplitude - maximum difference in height.

	private static readonly (double Scale, double Amplitude)[] Layers = [
		(256, 1.00),
		(128, 0.60),
		(64, 0.35),
		(32, 0.25),
		(16, 0.18),
		(8, 0.12),
		(4, 0.08),
		(2, 0.04),
];

	private HeightMap(int width, int height) {
		heights = new double[height, width];
	}

	public static HeightMap Generate(int width, int height, int seed) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		var map = new HeightMap(width, height);
		var random = new Random(seed);

		foreach (var (scale, amplitude) in Layers) {
			map.AddNoise(random, scale, amplitude);
		}

		map.Normalize();
		return map;
	}

	/// <summary>Sea level and the vertical step use the same normalized units as the samples.</summary>

	public Grid ToGrid(double seaLevel, double step = 0.15) {
		if (!(seaLevel >= 0 && seaLevel <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(seaLevel));
		}

		if (!(step > 0 && step <= 1 && 1 / step <= int.MaxValue)) {
			throw new ArgumentOutOfRangeException(nameof(step));
		}

		var grid = new Grid(Width, Height);

		for (int y = 0; y < Height; y++) {
			for (int x = 0; x < Width; x++) {
				double delta = this[x, y] - seaLevel;
				// Round away from sea level so even the lowest dry hex stays dry.
				int level = Math.Sign(delta) * (int) Math.Ceiling(Math.Abs(delta) / step);
				grid[x, y] = new Tile(level);
			}
		}

		return grid;
	}

	private void AddNoise(Random random, double scale, double amplitude) {
		// One unit between all six neighboring centers, including across shifted rows.
		double rowSpacing = Math.Sqrt(3) / 2;
		var samples = new double[(int) ((Height - 1) * rowSpacing / scale) + 2, (int) (Width / scale) + 2];

		for (int j = 0; j < samples.GetLength(0); j++) {
			for (int i = 0; i < samples.GetLength(1); i++) {
				samples[j, i] = random.NextDouble();
			}
		}

		for (int y = 0; y < Height; y++) {
			double v = y * rowSpacing / scale;
			int j = (int) v;
			double ty = Smooth(v - j);

			for (int x = 0; x < Width; x++) {
				double u = (x + (y & 1) * 0.5) / scale;
				int i = (int) u;
				double tx = Smooth(u - i);
				double top = double.Lerp(samples[j, i], samples[j, i + 1], tx);
				double bottom = double.Lerp(samples[j + 1, i], samples[j + 1, i + 1], tx);
				heights[y, x] += amplitude * double.Lerp(top, bottom, ty);
			}
		}
	}

	private static double Smooth(double t) => t * t * (3 - 2 * t);

	private void Normalize() {
		double min = double.MaxValue;
		double max = double.MinValue;

		foreach (double h in heights) {
			min = Math.Min(min, h);
			max = Math.Max(max, h);
		}

		for (int y = 0; y < Height; y++) {
			for (int x = 0; x < Width; x++) {
				heights[y, x] = max == min ? 0.5 : (heights[y, x] - min) / (max - min);
			}
		}
	}
}
