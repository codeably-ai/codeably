using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Startup;

// 2026-12-08-6bf4: the one refusal — no config file means an empty SQLite database with sign-in off, which is worse than
// no server. Checked before anything is built, for the server and for migrate alike; the line says where it looked.
if (ConfigFileRequirement.Refusal(args) is { } refusal)
{
    Console.Error.WriteLine(refusal);
    return ConfigFileRequirement.ExitCode;
}

// 2026-11-22-747db: the init container's mode — migrate and exit, before anything of the server is built.
if (DatabaseMigrateMode.Matches(args)) return await new DatabaseMigrateMode().RunAsync(args);

DispatcherBanner.Print();

// p0391a: past the config file, aborting the startup is never justifiable. A dead process reports nothing; a
// degraded one reports exactly what is broken, and the operator needs the second. Every dependency is composed behind
// a probe inside the factory, so this file has no failure path left of its own — the host either binds its port or
// there was never a channel to report through.
var app = await ServerHostFactory.CreateAsync(args);
app.Run();
return 0;

public partial class Program;
