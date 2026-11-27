namespace Renaissance.Api.Data;

public static class DatabaseReadinessResult
{
    public static IResult Create(bool isAvailable) => isAvailable
        ? Results.Ok(new { status = "ready", database = "available" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
}
