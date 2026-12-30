namespace XboxApi.Tests;

/// <summary>
/// Tests in this collection run one at a time, because the app reads tokens.json from the process-wide current directory.
/// </summary>
[CollectionDefinition(Name)]
public sealed class AppCollection
{
    public const string Name = "App";
}
