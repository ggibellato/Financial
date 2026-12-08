using Financial.Shared.Abstractions.Observability;
using FluentAssertions;

namespace Financial.TestUtilities;

public static class TelemetryAssertions
{
    public static void ShouldHaveFailedSpan<TException>(this RecordingTelemetryTracer tracer, string spanName)
        where TException : Exception
    {
        var span = tracer.Spans.Should().ContainSingle(s => s.Name == spanName).Which;

        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Failed);
        span.RecordedException.Should().BeOfType<TException>();
        span.Disposed.Should().BeTrue();
    }

    public static RecordingTelemetryTracer.RecordedSpan ShouldHaveSucceededSpan(this RecordingTelemetryTracer tracer, string spanName) =>
        tracer.ShouldHaveSpanWithResult(spanName, TelemetryOperationResults.Success);

    public static RecordingTelemetryTracer.RecordedSpan ShouldHaveRejectedSpan(this RecordingTelemetryTracer tracer, string spanName) =>
        tracer.ShouldHaveSpanWithResult(spanName, TelemetryOperationResults.Rejected);

    private static RecordingTelemetryTracer.RecordedSpan ShouldHaveSpanWithResult(
        this RecordingTelemetryTracer tracer, string spanName, string expectedResult)
    {
        var span = tracer.Spans.Should().ContainSingle(s => s.Name == spanName).Which;

        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(expectedResult);
        span.RecordedException.Should().BeNull();
        span.Disposed.Should().BeTrue();
        return span;
    }
}
