using Api.Services;

namespace Api.Endpoints;

public static class MovieEndpoints
{
    public static void MapMovieEndpoints(this WebApplication app)
    {
        app.MapGet("/movies", async (MovieService service) =>
        {
            var data = await service.GetMoviesAsync();
            return Results.Ok(data);
        });
    }
}