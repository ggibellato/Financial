using Financial.Integrations.WebPageParser;
using Financial.Investment.Infrastructure.Services;
using FluentAssertions;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Unit")]
public class CvmParsedFilesTests
{
    private const string Fund = "11222333000181";
    private const string OtherFund = "11444777000161";
    private static readonly DateTime FirstVersion = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SecondVersion = new(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc);

    private readonly CvmParsedFiles<string> _sut = new();
    private int _readCount;

    [Fact]
    public void Read_SameFileVersionAndCnpj_ReadsOnce()
    {
        var first = _sut.Read(CopyAt(FirstVersion), Fund, Reader("first"));
        var second = _sut.Read(CopyAt(FirstVersion), Fund, Reader("second"));

        first.Should().Be("first");
        second.Should().Be("first");
        _readCount.Should().Be(1);
    }

    [Fact]
    public void Read_NewVersion_ReadsAgainAndDropsTheOlderResult()
    {
        _sut.Read(CopyAt(FirstVersion), Fund, Reader("old"));
        _sut.Read(CopyAt(SecondVersion), Fund, Reader("new"));

        var older = _sut.Read(CopyAt(FirstVersion), Fund, Reader("old again"));

        older.Should().Be("old again");
        _readCount.Should().Be(3);
    }

    [Fact]
    public void Read_AnotherCnpj_KeepsBothResults()
    {
        _sut.Read(CopyAt(FirstVersion), Fund, Reader("fund"));
        _sut.Read(CopyAt(FirstVersion), OtherFund, Reader("other"));

        _sut.Read(CopyAt(FirstVersion), Fund, Reader("unused")).Should().Be("fund");
        _readCount.Should().Be(2);
    }

    [Fact]
    public void Read_ReaderThrows_RemembersNothing()
    {
        var act = () => _sut.Read(CopyAt(FirstVersion), Fund, _ => throw new CvmReportException(CvmReportFailure.FormatNotRecognised, "f.zip"));

        act.Should().Throw<CvmReportException>();
        _sut.Read(CopyAt(FirstVersion), Fund, Reader("after")).Should().Be("after");
    }

    [Fact]
    public void TryMarkUnreadable_IsTrueOncePerFileVersion()
    {
        var results = new[]
        {
            _sut.TryMarkUnreadable(CopyAt(FirstVersion)),
            _sut.TryMarkUnreadable(CopyAt(FirstVersion)),
            _sut.TryMarkUnreadable(CopyAt(SecondVersion)),
        };

        results.Should().Equal(true, false, true);
    }

    private static CvmCachedFile CopyAt(DateTime version) => new("inf_mensal_fii_2025.zip", "cache/inf_mensal_fii_2025.zip", version, version);

    private Func<string, string> Reader(string value) => _ =>
    {
        _readCount++;
        return value;
    };
}
