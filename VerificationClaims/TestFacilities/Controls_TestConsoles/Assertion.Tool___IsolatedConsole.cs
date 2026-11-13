//◆ Scope: Calibrates the isolated-console launcher's code page, child console, child file and shared refusal.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Xunit;

namespace Mega.Tests.TestFacilities.Controls_TestConsoles
{
    public sealed class IsolatedConsoleToolTest : IDisposable
    {
        private const int BoundMs = 30000;
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mega-tc-" + Guid.NewGuid().ToString("N"));

        public IsolatedConsoleToolTest()
        {
            Directory.CreateDirectory(_root);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the facility's own report vector be the child.
        //◇   Because:    The child then reads, from the console it was started on, the code pages the launcher set
        //◇               and the launcher as the one other process there.
        [Fact]
        public void Own_SetsTheConsoleItAloneIsOnToTheCodePage_AndStartsTheChildOnThatConsole()
        {
            string outer = Path.Combine(_root, "outer.txt"), probe = Path.Combine(_root, "probe.txt");

            int? exit = IsolatedConsole.RunOnFreshConsole("own 65001 " + Quoted(outer) + " " + Quoted(IsolatedConsole.ExecutablePath) + " report " + Quoted(probe), _root, BoundMs);

            Assert.Equal(0, exit);
            Dictionary<string, string> launcher = IsolatedConsole.ReadReport(outer);
            Dictionary<string, string> child = IsolatedConsole.ReadReport(probe);
            ConsoleStanding start = ConsoleStanding.Parse(launcher["start"]);
            Assert.True(start.Attached && start.Clients.Length == 0, "the launcher's fresh console was not its alone: " + launcher["start"]);
            Assert.Equal("attached 65001 65001 -", launcher["set"]);
            Assert.Equal(launcher["child"], File.ReadAllText(IsolatedConsole.ChildFile(outer)).Trim());
            Assert.Equal(launcher["child"].Split(' ')[0], child["pid"]);
            Assert.Equal("0", launcher["child-exit"]);
            ConsoleStanding probed = ConsoleStanding.Parse(child["standing"]);
            Assert.True(probed.Attached, child["standing"]);
            Assert.Equal(65001, probed.InputCodePage);
            Assert.Equal(65001, probed.OutputCodePage);
            Assert.Equal(new[] { int.Parse(launcher["pid"], CultureInfo.InvariantCulture) }, probed.Clients);
            Assert.Equal("attached 65001 65001 -", launcher["end"]);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Nest a second launcher asking for another code page on the first one's console.
        //◇   Because:    The outer launcher's end reading then shows whether the refused inner one changed the
        //◇               console it did not own.
        [Fact]
        public void Own_OnAConsoleAnotherProcessIsOn_RefusesBeforeAnyChange_AndStartsNothing()
        {
            string outer = Path.Combine(_root, "outer.txt"), inner = Path.Combine(_root, "inner.txt"), probe = Path.Combine(_root, "probe.txt");
            string image = Quoted(IsolatedConsole.ExecutablePath);

            int? exit = IsolatedConsole.RunOnFreshConsole("own 65001 " + Quoted(outer) + " " + image + " own 437 " + Quoted(inner) + " " + image + " report " + Quoted(probe), _root, BoundMs);

            Assert.Equal(IsolatedConsole.Refused, exit);
            Dictionary<string, string> launcher = IsolatedConsole.ReadReport(outer);
            Dictionary<string, string> refused = IsolatedConsole.ReadReport(inner);
            Assert.Equal("the console is not this process's alone", refused["refused"]);
            Assert.Equal("attached 65001 65001 " + launcher["pid"], refused["start"]);
            Assert.False(refused.ContainsKey("set"), "the refusing launcher set a code page");
            Assert.False(File.Exists(IsolatedConsole.ChildFile(inner)), "the refusing launcher named a child");
            Assert.False(File.Exists(probe), "the refusing launcher started its child");
            Assert.Equal(IsolatedConsole.Refused.ToString(CultureInfo.InvariantCulture), launcher["child-exit"]);
            Assert.Equal("attached 65001 65001 -", launcher["end"]);
        }

        public void Dispose()
        {
            Directory.Delete(_root, true);
        }

        private static string Quoted(string path)
        {
            return "\"" + path + "\"";
        }
    }
}
