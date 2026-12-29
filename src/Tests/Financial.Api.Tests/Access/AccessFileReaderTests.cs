using Financial.Api.Access;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Financial.Api.Tests.Access;

[Trait("Category", "Integration")]
public sealed class AccessFileReaderTests : IDisposable
{
    private readonly TemporaryAccessFile _accessFile = new();
    private readonly RecordingLogger<AccessFileReader> _logger = new();
    private readonly AccessFileReader _sut;

    public AccessFileReaderTests()
    {
        _sut = new AccessFileReader(Options.Create(new AccessOptions { FilePath = _accessFile.Path }), _logger);
    }

    public void Dispose() => _accessFile.Dispose();

    [Fact]
    public void Current_ReadsAgainOnlyWhenTheFileChanged()
    {
        var first = _sut.Current();
        var unchanged = _sut.Current();
        var writtenUtc = File.GetLastWriteTimeUtc(_accessFile.Path);

        File.SetLastWriteTimeUtc(_accessFile.Path, writtenUtc.AddSeconds(1));
        var newTime = _sut.Current();
        _accessFile.Write(TemporaryAccessFile.AdminOnly);
        File.SetLastWriteTimeUtc(_accessFile.Path, writtenUtc.AddSeconds(1));
        var newLength = _sut.Current();

        first.Should().NotBeNull();
        unchanged.Should().BeSameAs(first);
        newTime.Should().NotBeNull().And.NotBeSameAs(first);
        newLength!.Find(TemporaryAccessFile.ViewerEmail).Should().BeNull();
    }

    [Fact]
    public void Current_ALockedFile_IsUnusable_ThenReadOnceReleased()
    {
        using (new FileStream(_accessFile.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _sut.Current().Should().BeNull();
        }

        _sut.Current().Should().NotBeNull();
        _logger.Entries.First().Message.Should().Contain(nameof(AccessFileProblem.Unreadable));
    }

    [Fact]
    public void Current_LogsAProblemOnce_AndTheRecovery()
    {
        _sut.Current();
        _accessFile.Write(TemporaryAccessFile.NoAdmin);
        _sut.Current();
        _sut.Current();
        _accessFile.Dispose();
        _sut.Current();
        _accessFile.Write(TemporaryAccessFile.AdminAndViewer);
        _sut.Current();
        _sut.Current();

        _logger.Entries.Should().SatisfyRespectively(
            entry => ShouldBe(entry, LogLevel.Error, nameof(AccessFileProblem.NoAdmin)),
            entry => ShouldBe(entry, LogLevel.Error, nameof(AccessFileProblem.Missing)),
            entry => ShouldBe(entry, LogLevel.Information, "can be used again"));
    }

    private static void ShouldBe(RecordedLogEntry entry, LogLevel level, string text)
    {
        entry.Level.Should().Be(level);
        entry.Message.Should().Contain(text);
        entry.Exception.Should().BeNull();
    }
}
