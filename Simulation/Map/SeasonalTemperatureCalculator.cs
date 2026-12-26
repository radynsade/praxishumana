using System;

namespace PraxisHumana.Simulation.Map;

public sealed class SeasonalTemperatureCalculator {
	private const double EquatorMeanCelsius = 28;

	private const double PoleMeanCelsius = -20;

	private const double PoleAmplitudeCelsius = 24;

	private readonly int _mapHeight;

	public SeasonalTemperatureCalculator(int mapHeight) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(mapHeight);
		this._mapHeight = mapHeight;
	}

	/// <summary>Returns whole degrees Celsius. Row zero is north, tick zero is northern midwinter.</summary>
	public int GetTemperature(int y, long tick) {
		ArgumentOutOfRangeException.ThrowIfNegative(y);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, _mapHeight);
		// Signed latitude runs from +1 to -1. A single row lies on the equator.
		double latitude = _mapHeight == 1 ? 0 : (_mapHeight - 1 - 2.0 * y) / (_mapHeight - 1);
		double mean = EquatorMeanCelsius + (PoleMeanCelsius - EquatorMeanCelsius) * Math.Abs(latitude);
		long tickInYear = tick % GameCalendar.TicksPerYear;

		if (tickInYear < 0) {
			tickInYear += GameCalendar.TicksPerYear;
		}

		double season = double.CosPi(2.0 * tickInYear / GameCalendar.TicksPerYear);
		return (int) Math.Round(mean - PoleAmplitudeCelsius * latitude * season, MidpointRounding.AwayFromZero);
	}
}
