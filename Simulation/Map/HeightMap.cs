using System;

namespace PraxisHumana.Simulation.Map;

/// <summary>Normalized relief sampled at the centers of the odd-r hexes in Grid.</summary>
public sealed class HeightMap {
	private readonly double[,] _heights;

	private readonly double[,] _uplift;

	public int Width => _heights.GetLength(1);

	public int Height => _heights.GetLength(0);

	/// <summary>Base height before adding land relief. This determines the shoreline.</summary>
	public double this[int x, int y] => _heights[y, x];

	// Scale - distance between randomly generated cells.
	// Remaining cells are calculated smoothly between them.
	// Amplitude - maximum contribution before normalization.
	private static readonly (double Scale, double Amplitude)[] s_baseLayers = [
		(256, 1.00),
		(128, 0.60),
		(64, 0.35),
		(32, 0.25),
		(16, 0.18),
		(8, 0.12),
		(4, 0.08),
		(2, 0.04),
	];

	private static readonly (double Scale, double Amplitude)[] s_hillLayers = [
		(16, 1.00),
		(8, 0.60),
		(4, 0.35),
		(2, 0.25),
	];

	private static readonly (double Scale, double Amplitude)[] s_ridgeLayers = [
		(48, 1.00),
		(24, 0.45),
		(12, 0.20),
		(6, 0.08),
	];

	private HeightMap(double[,] heights, double[,] uplift) {
		_heights = heights;
		_uplift = uplift;
	}

	/// <summary>Strengths are maximum additions in normalized height units. Zero disables a layer.</summary>
	public static HeightMap Generate(
		int width,
		int height,
		int seed,
		double hillStrength = 0.16,
		double ridgeStrength = 0.34
	) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

		if (!(hillStrength >= 0 && hillStrength <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(hillStrength));
		}

		if (!(ridgeStrength >= 0 && ridgeStrength <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(ridgeStrength));
		}

		// Separate random streams keep the base map stable when tuning either overlay.
		var heights = GenerateNoise(width, height, seed, s_baseLayers);
		// Reuse the hill field to store the combined uplift.
		var uplift = GenerateNoise(width, height, seed ^ 0x31B795ED, s_hillLayers);
		var ridges = GenerateNoise(width, height, seed ^ 0x654AB219, s_ridgeLayers);

		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				// Leave low patches flat. Narrow the 0.5 contour into a mountain crest.
				double hill = Smooth(Math.Clamp((uplift[y, x] - 0.35) / 0.50, 0, 1));
				double ridge = 1 - Math.Abs(2 * ridges[y, x] - 1);
				uplift[y, x] = hillStrength * hill + ridgeStrength * Math.Pow(ridge, 10);
			}
		}

		return new HeightMap(heights, uplift);
	}

	/// <summary>Continuous height after adding relief, fading to zero uplift at the coast.</summary>
	public double GetHeight(int x, int y, double seaLevel) {
		if (!(seaLevel >= 0 && seaLevel <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(seaLevel));
		}

		double height = this[x, y];

		if (height <= seaLevel) {
			return height;
		}

		double inland = Smooth(Math.Min(1, (height - seaLevel) / 0.025));
		return Math.Min(1, height + inland * _uplift[y, x]);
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
				double delta = GetHeight(x, y, seaLevel) - seaLevel;
				// Round away from sea level so even the lowest dry hex stays dry.
				int level = Math.Sign(delta) * (int) Math.Ceiling(Math.Abs(delta) / step);
				grid[x, y] = new Tile(level);
			}
		}

		return grid;
	}

	private static double[,] GenerateNoise(
		int width,
		int height,
		int seed,
		(double Scale, double Amplitude)[] layers
	) {
		var values = new double[height, width];
		var random = new Random(seed);
		double totalAmplitude = 0;

		foreach (var (scale, amplitude) in layers) {
			AddNoise(values, random, scale, amplitude);
			totalAmplitude += amplitude;
		}

		// Normalize each field by its theoretical maximum.
		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				values[y, x] /= totalAmplitude;
			}
		}

		return values;
	}

	private static void AddNoise(double[,] values, Random random, double scale, double amplitude) {
		int height = values.GetLength(0);
		int width = values.GetLength(1);
		// One unit between all six neighboring centers, including across shifted rows.
		double rowSpacing = Math.Sqrt(3) / 2;
		var samples = new double[(int) ((height - 1) * rowSpacing / scale) + 2, (int) (width / scale) + 2];

		for (int j = 0; j < samples.GetLength(0); j++) {
			for (int i = 0; i < samples.GetLength(1); i++) {
				samples[j, i] = random.NextDouble();
			}
		}

		for (int y = 0; y < height; y++) {
			double v = y * rowSpacing / scale;
			int j = (int) v;
			double ty = Smooth(v - j);

			for (int x = 0; x < width; x++) {
				double u = (x + (y & 1) * 0.5) / scale;
				int i = (int) u;
				double tx = Smooth(u - i);
				double top = double.Lerp(samples[j, i], samples[j, i + 1], tx);
				double bottom = double.Lerp(samples[j + 1, i], samples[j + 1, i + 1], tx);
				values[y, x] += amplitude * double.Lerp(top, bottom, ty);
			}
		}
	}

	private static double Smooth(double t) => t * t * (3 - 2 * t);
}
