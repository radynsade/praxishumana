namespace PraxisHumana.Simulation;

public static class GameCalendar {
	public const int TicksPerDay = 1;

	public const int DaysPerMonth = 30;

	public const int MonthsPerYear = 12;

	public const int DaysPerYear = DaysPerMonth * MonthsPerYear;

	public const int TicksPerMonth = TicksPerDay * DaysPerMonth;

	public const int TicksPerYear = TicksPerDay * DaysPerYear;
}
