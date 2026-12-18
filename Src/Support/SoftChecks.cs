using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Checks that must not stop a scenario: a failed step skips all later steps, so checks are recorded here and the last
/// step of the scenario reports them all. Reqnroll injects one instance per scenario into the step classes.
/// </summary>
public sealed class SoftChecks
{
    private readonly List<string> _failures = new();

    public void Check(bool passed, string failure)
    {
        if (!passed)
        {
            Console.WriteLine("CHECK FAILED: " + failure);
            _failures.Add(failure);
        }
    }

    /// <summary>Builds the failure message (e.g. one that saves evidence) only when the check failed.</summary>
    public void Check(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Check(false, failure());
        }
    }

    public void Fail(string failure) => Check(false, failure);

    public bool HasFailures => _failures.Count > 0;

    public void AssertAll() =>
        Assert.That(_failures, Is.Empty, "Checks failed:" + Environment.NewLine + string.Join(Environment.NewLine, _failures));
}
