using Blog.Core.Interfaces;
using Blog.Infrastructure.Data;
using Blog.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;


var builder = WebApplication.CreateBuilder(args);

// Register controllers, ignore cycles to avoid Post <-> Comment loops
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });

// Register DbContext with SQLite.
// ExpandEnvironmentVariables turns %HOME% into the real folder. On Azure App Service
// (Windows), HOME is the app's permanent storage, which survives redeploys.
// Locally the setting is just "blog.sqlite", so nothing changes there.
var connectionString = Environment.ExpandEnvironmentVariables(
    builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=blog.sqlite");
builder.Services.AddDbContext<BlogDbContext>(options =>
    options.UseSqlite(connectionString));

// Register repositories
builder.Services.AddScoped<IPostRepository, PostRepository>();
builder.Services.AddScoped<ICommentRepository, CommentRepository>();

var app = builder.Build();

// Make sure the database exists and has every table before the API takes requests.
// Without this, a fresh server (or a new deploy) would start with no tables and every
// request would fail with "no such table".
using (var scope = app.Services.CreateScope())
{
    // SQLite won't create missing folders, so create the database's folder first.
    // On Azure that's the data folder inside %HOME%; locally it's the project folder.
    var databaseFile = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DataSource;
    var databaseFolder = Path.GetDirectoryName(Path.GetFullPath(databaseFile));
    if (!string.IsNullOrEmpty(databaseFolder))
    {
        Directory.CreateDirectory(databaseFolder);   // does nothing if it already exists
    }

    // Migrate() applies any EF Core migrations that haven't run yet.
    // It's safe to run on every start: already-applied migrations are skipped,
    // so existing posts and comments are kept.
    var db = scope.ServiceProvider.GetRequiredService<BlogDbContext>();
    db.Database.Migrate();
}

// Map controller routes (very important)
app.MapControllers();

app.Run();
