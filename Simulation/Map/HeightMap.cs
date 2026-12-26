using System;

namespace PraxisHumana.Simulation.Map;

/// <summary>Normalized relief sampled at the centers of the odd-r hexes in Grid.</summary>
public sealed class HeightMap {
	private readonly double[,] _heights;

	public int Width => _heights.GetLength(1);

	public int Height => _heights.GetLength(0);

	/// <summary>Combined terrain height before sea level and discretization.</summary>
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

	// Regional noise modulates local relief without scaling the underlying continents.
	private const int RoughnessSeedMask = 0x5245474E; // "REGN"
	private static readonly (double Scale, double Amplitude)[] s_roughnessLayers = [
		(128, 1.00),
		(64, 0.50),
		(32, 0.25),
	];

	// The same displacement field bends terrain and regional boundaries together.
	private static readonly (double Scale, double Amplitude)[] s_warpLayers = [
		(64, 1.00),
		(32, 0.45),
		(16, 0.18),
	];

	private sealed record Warp(double[,] X, double[,] Y, double Strength);

	private static readonly double s_rowSpacing = Math.Sqrt(3) / 2;

	private HeightMap(double[,] heights) {
		_heights = heights;
	}

	/// <summary>Hill and ridge strengths are maximum additions in normalized height units.
	/// Warp strength bounds displacement per axis in hex center spacings. Zero disables warping.
	/// Regional variation blends uniform strengths (0) with full regional modulation (1).</summary>
	public static HeightMap Generate(
		int width,
		int height,
		int seed,
		double hillStrength = 0.04,
		double ridgeStrength = 0.10,
		double warpStrength = 24,
		double regionalVariation = 1
	) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

		if (!(hillStrength >= 0 && hillStrength <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(hillStrength));
		}

		if (!(ridgeStrength >= 0 && ridgeStrength <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(ridgeStrength));
		}

		if (!double.IsFinite(warpStrength) || warpStrength < 0) {
			throw new ArgumentOutOfRangeException(nameof(warpStrength));
		}

		if (!(regionalVariation >= 0 && regionalVariation <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(regionalVariation));
		}

		var warp = warpStrength > 0 ? GenerateWarp(width, height, seed, warpStrength) : null;

		// Separate random streams keep the base map stable when tuning either overlay.
		var heights = GenerateNoise(width, height, seed, s_baseLayers, warp);
		var hills = GenerateNoise(width, height, seed ^ 0x31B795ED, s_hillLayers, warp);
		var ridges = GenerateNoise(width, height, seed ^ 0x654AB219, s_ridgeLayers, warp);
		var roughness = regionalVariation > 0
			? GenerateNoise(width, height, seed ^ RoughnessSeedMask, s_roughnessLayers, warp)
			: null;

		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				// Leave low patches flat. Narrow the 0.5 contour into a mountain crest.
				double hill = Smooth(Math.Clamp((hills[y, x] - 0.35) / 0.50, 0, 1));
				double ridge = 1 - Math.Abs(2 * ridges[y, x] - 1);
				double factor = 1;
				if (roughness != null) {
					// Smoothly transition from flat regions below 0.3 to full relief above 0.7.
					double local = Smooth(Math.Clamp((roughness[y, x] - 0.3) / 0.4, 0, 1));
					factor = double.Lerp(1, local, regionalVariation);
				}

				double hillHeight = hillStrength * hill;
				double ridgeHeight = ridgeStrength * Math.Pow(ridge, 10);
				heights[y, x] = Math.Min(1, heights[y, x] + factor * hillHeight + factor * ridgeHeight);
			}
		}

		return new HeightMap(heights);
	}

	/// <summary>Sea level and the vertical step use the same normalized units as the samples.</summary>
	public Grid ToGrid(double seaLevel, double step = 0.06) {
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

	private static Warp GenerateWarp(int width, int height, int seed, double strength) {
		var seeds = new Random(seed);
		var dx = GenerateNoise(width, height, seeds.Next(), s_warpLayers);
		var dy = GenerateNoise(width, height, seeds.Next(), s_warpLayers);

		// Center both fields on zero before applying the same offsets at every octave.
		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				dx[y, x] = (2 * dx[y, x] - 1) * strength;
				dy[y, x] = (2 * dy[y, x] - 1) * strength;
			}
		}

		return new Warp(dx, dy, strength);
	}

	private static double[,] GenerateNoise(
		int width,
		int height,
		int seed,
		(double Scale, double Amplitude)[] layers,
		Warp? warp = null
	) {
		var values = new double[height, width];
		var random = new Random(seed);
		var border = new Random(seed ^ int.MinValue);
		double totalAmplitude = 0;

		foreach (var (scale, amplitude) in layers) {
			AddNoise(values, random, border, scale, amplitude, warp);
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

	private static void AddNoise(double[,] values, Random random, Random border, double scale, double amplitude, Warp? warp) {
		int height = values.GetLength(0);
		int width = values.GetLength(1);
		// One unit between all six neighboring centers, including across shifted rows.
		int rows = (int) ((height - 1) * s_rowSpacing / scale) + 2;
		int columns = (int) (width / scale) + 2;
		int pad = checked((int) Math.Ceiling((warp?.Strength ?? 0) / scale));
		var samples = new double[checked(rows + 2 * pad), checked(columns + 2 * pad)];

		// Draw padding separately so extending the lattice preserves the original seed sequence.
		for (int j = 0; j < samples.GetLength(0); j++) {
			for (int i = 0; i < samples.GetLength(1); i++) {
				bool inside = j >= pad && j < pad + rows && i >= pad && i < pad + columns;
				samples[j, i] = (inside ? random : border).NextDouble();
			}
		}

		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				double u = x + (y & 1) * 0.5;
				double v = y * s_rowSpacing;
				if (warp != null) {
					u += warp.X[y, x];
					v += warp.Y[y, x];
				}

				u = u / scale + pad;
				v = v / scale + pad;
				int i = (int) u;
				int j = (int) v;
				double tx = Smooth(u - i);
				double ty = Smooth(v - j);
				double top = double.Lerp(samples[j, i], samples[j, i + 1], tx);
				double bottom = double.Lerp(samples[j + 1, i], samples[j + 1, i + 1], tx);
				values[y, x] += amplitude * double.Lerp(top, bottom, ty);
			}
		}
	}

	private static double Smooth(double t) => t * t * (3 - 2 * t);
}
