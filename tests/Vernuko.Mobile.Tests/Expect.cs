namespace Vernuko.Mobile.Tests;

public static class Expect
{
    /// <summary>No binding or property errors since the last check, with the messages in the failure.</summary>
    public static void NoBindingErrors(string where)
    {
        var errors = BindingErrors.Sink.Take();
        Assert.True(errors.Count == 0, where + ":\n" + string.Join("\n", errors.Distinct()));
    }
}
