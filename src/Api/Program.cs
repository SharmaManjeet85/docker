using Api.Extensions;
using Api.Services;
using Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient<MovieService>();
builder.Services.AddCaching(builder.Configuration);

var app = builder.Build();

app.MapMovieEndpoints();

app.MapGet("/", () => "Hello World!");

app.Run();
