using Ktlo.Engine;

public class ScaffoldTests
{
    [Fact] public void Engine_reports_its_version() => Assert.Equal("0.1.0", EngineInfo.Version);
}
