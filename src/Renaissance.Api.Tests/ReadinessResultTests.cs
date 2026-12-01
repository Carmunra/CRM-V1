using Microsoft.AspNetCore.Http;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class ReadinessResultTests
{
    [Fact]
    public void Database_unavailable_returns_service_unavailable()
    {
        var result = Assert.IsAssignableFrom<IStatusCodeHttpResult>(DatabaseReadinessResult.Create(false));

        Assert.Equal<int?>(StatusCodes.Status503ServiceUnavailable, result.StatusCode);
    }

    [Fact]
    public void Database_available_returns_success()
    {
        var result = Assert.IsAssignableFrom<IStatusCodeHttpResult>(DatabaseReadinessResult.Create(true));

        Assert.Equal<int?>(StatusCodes.Status200OK, result.StatusCode);
    }
}
