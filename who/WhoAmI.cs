#:sdk Microsoft.NET.Sdk.Web
#:property PublishAot=false
#:property SatelliteResourceLanguages=en

// The smallest app that is worth a server. It says who it is.
//   dotnet run WhoAmI.cs                         at home: Kestrel, and you
//   dotnet publish WhoAmI.cs -o C:\who-am-i      then a site in IIS
WebApplication app = WebApplication.CreateBuilder(args).Build();

app.MapGet("/", (HttpContext http, IWebHostEnvironment server) => string.Join(
    Environment.NewLine,
    $"account      {Environment.UserDomainName}\\{Environment.UserName}",
    $"process      {Path.GetFileName(Environment.ProcessPath)}",
    $"environment  {server.EnvironmentName}",
    $"folder       {server.ContentRootPath}",
    $"may write?   {MayWrite(server.ContentRootPath)}",
    $"address      {http.Request.Scheme}://{http.Request.Host}"));

// Something is wrong at the start: what does the visitor see? What is logged?
if (File.Exists(Path.Combine(app.Environment.ContentRootPath, "break.txt")))
{
    throw new InvalidOperationException("Somebody put break.txt here");
}
app.Run();

static string MayWrite(string folder)
{
    string file = Path.Combine(folder, $"{Guid.NewGuid()}.tmp");
    try
    {
        File.WriteAllText(file, "x");
        File.Delete(file);
        return "yes";
    }
    catch (UnauthorizedAccessException)
    {
        return "no";
    }
}
