using System.Text.Json;
using SysAid.Mcp.Contracts.Common;

namespace SysAid.Mcp.Application.UnitTests.Common;

public sealed class PageDtoTests
{
    [Theory]
    [InlineData(3, 0, 3, 10, true, 3)]
    [InlineData(2, 8, 3, 10, false, null)]
    [InlineData(0, 0, 20, 0, false, null)]
    [InlineData(0, 4, 20, 10, false, null)]
    public void Create_WithTotal_ExpectNextOffsetUntilTotalReached(int count, int offset, int limit, int total, bool hasMore, int? nextOffset)
    {
        PageDto page = PageDto.Create(Items(count), offset, limit, total);

        Assert.Equal(hasMore, page.HasMore);
        Assert.Equal(nextOffset, page.NextOffset);
        Assert.Equal(total, page.Total);
    }

    [Theory]
    [InlineData(5, 5, true, 15)]
    [InlineData(4, 5, false, null)]
    [InlineData(0, 5, false, null)]
    public void Create_WithoutTotal_ExpectMoreOnlyAfterFullPage(int count, int limit, bool hasMore, int? nextOffset)
    {
        PageDto page = PageDto.Create(Items(count), 10, limit, total: null);

        Assert.Equal(hasMore, page.HasMore);
        Assert.Equal(nextOffset, page.NextOffset);
        Assert.Null(page.Total);
    }

    private static JsonElement Items(int count)
        => JsonSerializer.SerializeToElement(Enumerable.Range(1, count).Select(id => new { id }));
}
