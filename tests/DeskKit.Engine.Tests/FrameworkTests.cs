namespace DeskKit.Engine.Tests;

public class FrameworkTests
{
    [Xunit.Fact]
    public void RunsOnNet11() => Xunit.Assert.Equal(11, Environment.Version.Major);
}
