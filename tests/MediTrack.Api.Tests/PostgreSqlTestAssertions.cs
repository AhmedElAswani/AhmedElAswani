using Xunit;

namespace MediTrack.Api.Tests;

internal static class PostgreSqlTestAssertions
{
    private static readonly TimeSpan TimestampPrecision = TimeSpan.FromTicks(10);

    public static void EqualTimestamp(DateTime expected, DateTime actual)
    {
        Assert.InRange(
            actual,
            expected - TimestampPrecision,
            expected + TimestampPrecision);
    }
}
