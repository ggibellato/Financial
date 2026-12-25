namespace Financial.Architecture.Tests.Fixtures;

internal static class PlantedWallClockReader
{
    public static Func<int> CurrentYear() => () => DateTime.Now.Year; // hygiene-allow: planted violation the clock rule must find
}

internal static class PlantedSystemClockReader
{
    public static TimeProvider Clock() => TimeProvider.System;
}
