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
    private readonly List<string> _reads = [];

    [Fact]
    public void Read_SameFileVersionAndCnpj_ReadsOnce()
    {
        var first = _sut.Read(File(FirstVersion), Fund, Reader("first"));
        var second = _sut.Read(File(FirstVersion), Fund, Reader("second"));

        first.Should().Be("first");
        second.Should().Be("first");
        _reads.Should().ContainSingle();
    }

    [Fact]
    public void Read_NewVersion_ReadsAgainAndDropsTheOlderResult()
    {
        _sut.Read(File(FirstVersion), Fund, Reader("old"));
        _sut.Read(File(SecondVersion), Fund, Reader("new"));

        var older = _sut.Read(File(FirstVersion), Fund, Reader("old again"));

        older.Should().Be("old again");
        _reads.Should().HaveCount(3);
    }

    [Fact]
    public void Read_AnotherCnpj_KeepsBothResults()
    {
        _sut.Read(File(FirstVersion), Fund, Reader("fund"));
        _sut.Read(File(FirstVersion), OtherFund, Reader("other"));

        _sut.Read(File(FirstVersion), Fund, Reader("unused")).Should().Be("fund");
        _reads.Should().HaveCount(2);
    }

    [Fact]
    public void Read_ReaderThrows_RemembersNothing()
    {
        var act = () => _sut.Read(File(FirstVersion), Fund, _ => throw new CvmReportException(CvmReportFailure.FormatNotRecognised, "f.zip"));

        act.Should().Throw<CvmReportException>();
        _sut.Read(File(FirstVersion), Fund, Reader("after")).Should().Be("after");
    }

    [Fact]
    public void IsFirstFailureOf_IsTrueOncePerFileVersion()
    {
        var results = new[]
        {
            _sut.IsFirstFailureOf(File(FirstVersion)),
            _sut.IsFirstFailureOf(File(FirstVersion)),
            _sut.IsFirstFailureOf(File(SecondVersion)),
        };

        results.Should().Equal(true, false, true);
    }

    private static CvmCachedFile File(DateTime version) => new("inf_mensal_fii_2025.zip", "cache/inf_mensal_fii_2025.zip", version, version);

    private Func<string, string> Reader(string value) => path =>
    {
        _reads.Add(path);
        return value;
    };
}
