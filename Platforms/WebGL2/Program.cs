using System;
using System.Runtime.Versioning;
using GameProject;
using MonoGame.Runtime.Browser.WebGL2;

[assembly: SupportedOSPlatform("browser")]

await BrowserGame.RunAsync(new GameRoot(DevOptions.FromArgs(BrowserHost.Option("args").Split(' ', StringSplitOptions.RemoveEmptyEntries))));
