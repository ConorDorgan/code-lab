// Makes a folder for the game's benchmark (unity/Assets/Scripts/Bench.cs): the course bot's own run of every course, and the plan.
// dotnet run --project tools/bench -- <folder>        then        RiggerRun.exe -bench <folder>
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FootRace;
using FootRace.Tests;

string plan = Path.Combine(AppContext.BaseDirectory, "plan.txt"), folder = Path.GetFullPath(args[0]);
Directory.CreateDirectory(folder);
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
foreach (var course in CourseBot.Library)
{
    var setup = MatchSetup.Usual(CourseBot.Library);
    var bot = new CourseBot(course.Id, setup.Stats(), null, setup.Rules());
    var lines = new List<string>();
    bool finished = bot.Run(200, o => lines.Add(string.Format(CultureInfo.InvariantCulture, "{0:R} {1:R} {2} {3}", o.Move.X, o.Move.Y, o.Jump ? 1 : 0, o.JumpHeld ? 1 : 0)));
    File.WriteAllLines(Path.Combine(folder, course.Id + ".txt"), lines);
    Console.WriteLine($"{course.Id,-16} {lines.Count / 60.0:0.0} s{(finished ? "" : ", didn't finish")}");
}
File.Copy(plan, Path.Combine(folder, "plan.txt"), true);
