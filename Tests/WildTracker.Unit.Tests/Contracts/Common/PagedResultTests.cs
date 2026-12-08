using NUnit.Framework;
using WildTracker.Contracts.Common;

namespace WildTracker.Unit.Tests.Contracts.Common;

[TestFixture]
public class PagedResultTests
{
    [TestCase(0,  20, 0)]
    [TestCase(1,  20, 1)]
    [TestCase(20, 20, 1)]
    [TestCase(21, 20, 2)]
    [TestCase(5,  0,  0)]
    public void TotalPages_RoundsUpAndHandlesZeroPageSize(int totalCount, int pageSize, int expected)
    {
        var result = new PagedResult<int> { TotalCount = totalCount, PageSize = pageSize };

        Assert.That(result.TotalPages, Is.EqualTo(expected));
    }
}
