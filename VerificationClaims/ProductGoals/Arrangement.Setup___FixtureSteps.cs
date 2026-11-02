//◆ Runs authored fixture steps in one fresh process and records their actual answers.
//◆ Best-known arts: consumer-driven testing; isolated process state.
//◇ Minimal sufficiency: One literal step grammar needs no test execution framework.
using System;
using System.Collections.Generic;
using System.IO;
using Fixture = global::Mega.Automation.RunnerIntegration.Mega;

namespace Mega.Tests.ProductGoals
{
    //◆ Steps: one per line, the action then its arguments in ChildText form. Report, written whole (beside,
    //◆  then renamed) after the last step: per step "ok <value>" or "threw <exception kind> <ParamName> <message>".
    //◆  Actions: new (a fixture becomes current), begin (8 arguments), begin-duration (9), row (5), end, dispose,
    //◆  acknowledged, text, execution, finalization, and set-env (name, value; null removes), which changes only this
    //◆  child process's own environment between steps.
    internal static class FixtureSteps
    {
        internal static int Run(string stepsPath, string reportPath)
        {
            var report = new List<string>();
            Fixture fixture = null;
            foreach (string step in File.ReadAllLines(stepsPath))
            {
                string[] parts = step.Split(' ');
                var arguments = new string[parts.Length - 1];
                for (int i = 1; i < parts.Length; i++) arguments[i - 1] = ChildText.Decode(parts[i]);
                try
                {
                    report.Add("ok " + ChildText.Encode(Perform(ref fixture, parts[0], arguments)));
                }
                catch (Exception failure)
                {
                    var argument = failure as ArgumentException;
                    report.Add("threw " + Kind(failure) + " " + ChildText.Encode(argument == null ? null : argument.ParamName) + " " + ChildText.Encode(failure.Message));
                }
            }
            string beside = reportPath + ".partial";
            File.WriteAllLines(beside, report);
            File.Move(beside, reportPath);
            return FixtureEntryChild.Completed;
        }

        private static string Perform(ref Fixture fixture, string action, string[] a)
        {
            switch (action)
            {
                case "new": fixture = new Fixture(); return null;
                case "begin": return ReferenceEquals(fixture.BeginExecution(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7]), fixture) ? "this" : "other";
                case "begin-duration": return ReferenceEquals(fixture.BeginExecutionWithDuration(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8]), fixture) ? "this" : "other";
                case "row": return fixture.ExecuteAuthoredRow(a[0], a[1], a[2], a[3], a[4]);
                case "end": return fixture.EndExecution();
                case "dispose": fixture.Dispose(); return null;
                case "acknowledged": return fixture.Acknowledged ? "true" : "false";
                case "text": return fixture.ToString();
                case "execution": return fixture.ExecutionIdentity();
                case "finalization": return fixture.FinalizationIdentity();
                case "set-env": Environment.SetEnvironmentVariable(a[0], a[1]); return null;
                default: throw new InvalidOperationException("unknown step " + action);
            }
        }

        //◆ The exception's exact type when it is one the fixture is expected to throw, otherwise "other";
        //◆  a derived type is never reported as its base.
        private static string Kind(Exception failure)
        {
            if (failure is ArgumentNullException || failure is ArgumentOutOfRangeException) return "other";
            if (failure is ArgumentException) return "System.ArgumentException";
            if (failure is NotImplementedException) return "System.NotImplementedException";
            return "other";
        }
    }
}
